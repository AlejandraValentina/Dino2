param(
    [Parameter(Mandatory = $true)][string]$Archive,
    [Parameter(Mandatory = $true)][string]$ExtractionDirectory,
    [Parameter(Mandatory = $true)][string]$ReportPath
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$archivePath = (Resolve-Path -LiteralPath $Archive).Path
$sidecarPath = "$archivePath.sha256"
if (!(Test-Path -LiteralPath $sidecarPath -PathType Leaf)) { throw "Missing external SHA-256 sidecar: $sidecarPath" }
$sidecar = (Get-Content -Raw -LiteralPath $sidecarPath).Trim()
if ($sidecar -notmatch '^([A-Fa-f0-9]{64})\s+(.+)$' -or [IO.Path]::GetFileName($Matches[2]) -ne [IO.Path]::GetFileName($archivePath)) {
    throw 'Malformed SHA-256 sidecar or archive name mismatch.'
}
$expectedArchiveHash = $Matches[1].ToUpperInvariant()
$actualArchiveHash = (Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash
if ($actualArchiveHash -ne $expectedArchiveHash) { throw 'External archive SHA-256 mismatch.' }

$destination = [IO.Path]::GetFullPath($ExtractionDirectory)
if (Test-Path -LiteralPath $destination) {
    if (@(Get-ChildItem -LiteralPath $destination -Force).Count -ne 0) { throw "Extraction directory is not empty: $destination" }
} else { New-Item -ItemType Directory -Force -Path $destination | Out-Null }
$prefix = $destination.TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
$zip = [IO.Compression.ZipFile]::OpenRead($archivePath)
try {
    $names = @($zip.Entries | ForEach-Object FullName)
    if ($names.Count -ne (@($names | Sort-Object -Unique).Count)) { throw 'ZIP contains duplicate entries.' }
    foreach ($name in $names) {
        if ([string]::IsNullOrWhiteSpace($name) -or $name.Contains('\') -or $name.StartsWith('/') -or
            $name -match '^[A-Za-z]:' -or @($name.Split('/') | Where-Object { $_ -eq '..' -or $_ -eq '.' }).Count -gt 0) {
            throw "Unsafe ZIP entry path: $name"
        }
        $target = [IO.Path]::GetFullPath((Join-Path $destination ($name.Replace('/', [IO.Path]::DirectorySeparatorChar))))
        if (!$target.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) { throw "ZIP path escapes extraction root: $name" }
        $entry = $zip.GetEntry($name)
        if ($name.EndsWith('/')) { New-Item -ItemType Directory -Force -Path $target | Out-Null; continue }
        $parent = [IO.Path]::GetDirectoryName($target)
        New-Item -ItemType Directory -Force -Path $parent | Out-Null
        $input = $entry.Open()
        $output = [IO.File]::Open($target, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None)
        try { $input.CopyTo($output) } finally { $output.Dispose(); $input.Dispose() }
    }
} finally { $zip.Dispose() }

$manifestPath = Join-Path $destination 'SHA256SUMS.txt'
$releasePath = Join-Path $destination 'RELEASE.json'
$exePath = Join-Path $destination 'Dino2.Desktop.exe'
if (!(Test-Path -LiteralPath $manifestPath) -or !(Test-Path -LiteralPath $releasePath) -or
    !(Test-Path -LiteralPath $exePath) -or !(Test-Path -LiteralPath (Join-Path $destination 'coreclr.dll'))) {
    throw 'Portable is missing its manifest, release metadata, executable or bundled runtime.'
}
$manifest = @{}
foreach ($line in Get-Content -LiteralPath $manifestPath) {
    if ($line -notmatch '^([A-Fa-f0-9]{64})  (.+)$') { throw "Malformed manifest row: $line" }
    $hash, $relative = $Matches[1].ToUpperInvariant(), $Matches[2]
    if ($relative -eq 'SHA256SUMS.txt' -or $manifest.ContainsKey($relative)) { throw "Invalid or duplicate manifest entry: $relative" }
    $file = [IO.Path]::GetFullPath((Join-Path $destination ($relative.Replace('/', [IO.Path]::DirectorySeparatorChar))))
    if (!$file.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase) -or !(Test-Path -LiteralPath $file -PathType Leaf)) {
        throw "Manifest entry missing or unsafe: $relative"
    }
    if ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $hash) { throw "Manifest hash mismatch: $relative" }
    $manifest[$relative] = $hash
}
$extracted = @(Get-ChildItem -LiteralPath $destination -Recurse -File | ForEach-Object {
    $_.FullName.Substring($prefix.Length).Replace('\', '/')
} | Sort-Object)
$manifestFiles = @($manifest.Keys | Sort-Object)
$expectedExtracted = @($manifestFiles + 'SHA256SUMS.txt' | Sort-Object)
if (($extracted -join "`n") -cne ($expectedExtracted -join "`n")) { throw 'Extracted file set does not exactly match the internal manifest plus its manifest file.' }

$release = Get-Content -Raw -LiteralPath $releasePath | ConvertFrom-Json
$exeVersion = [Diagnostics.FileVersionInfo]::GetVersionInfo($exePath)
if ([version]$exeVersion.FileVersion -ne [version]$release.version -or !$exeVersion.ProductVersion.Contains($release.commit)) {
    throw 'Portable executable version or source commit disagrees with RELEASE.json.'
}
$report = [ordered]@{
    archive = $archivePath
    archiveSha256 = $actualArchiveHash
    version = $release.version
    commit = $release.commit
    internalManifestFiles = $manifest.Count
    extractedFiles = $extracted.Count
    cleanExtraction = $true
    integrity = 'PASS'
}
$reportDirectory = Split-Path -Parent ([IO.Path]::GetFullPath($ReportPath))
New-Item -ItemType Directory -Force -Path $reportDirectory | Out-Null
$report | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $ReportPath -Encoding UTF8
Write-Output "PASS portable integrity: version=$($release.version) files=$($extracted.Count) manifest=$($manifest.Count) sha256=$actualArchiveHash"
