param(
    [string]$Archive = 'artifacts/dino2-2.0.0-final/distribucion/Dino2-2.0.0-win-x64.zip',
    [string]$ExtractionDirectory = 'artifacts/dino2-2.0.0-final/verify-extracted',
    [switch]$UseExistingExtraction
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archivePath = (Resolve-Path -LiteralPath $Archive).Path
$archiveHash = (Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash
$sidecar = Get-Content -LiteralPath "$archivePath.sha256" -Raw
if ($sidecar -notmatch '^([0-9A-Fa-f]{64})  (.+)$' -or $Matches[1] -ne $archiveHash) {
    throw 'Archive SHA-256 does not match its sidecar.'
}
if ($UseExistingExtraction) {
    if (!(Test-Path -LiteralPath $ExtractionDirectory -PathType Container)) { throw "Extraction does not exist: $ExtractionDirectory" }
} else {
    if (Test-Path -LiteralPath $ExtractionDirectory) { throw "Extraction already exists: $ExtractionDirectory" }
    New-Item -ItemType Directory -Path $ExtractionDirectory | Out-Null
    Expand-Archive -LiteralPath $archivePath -DestinationPath $ExtractionDirectory
}
$root = (Resolve-Path -LiteralPath $ExtractionDirectory).Path.TrimEnd('\') + '\'
$manifest = Get-Content -LiteralPath (Join-Path $root 'SHA256SUMS.txt')
foreach ($line in $manifest) {
    $expected, $relative = $line -split '  ', 2
    $path = [IO.Path]::GetFullPath((Join-Path $root $relative.Replace('/', '\')))
    if (!$path.StartsWith($root, [StringComparison]::OrdinalIgnoreCase)) { throw "Invalid manifest path: $relative" }
    if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $expected) { throw "Manifest mismatch: $relative" }
}
$fileCount = (Get-ChildItem -LiteralPath $root -Recurse -File | Measure-Object).Count
if ($fileCount -ne $manifest.Count + 1) { throw "File count mismatch: files=$fileCount manifest=$($manifest.Count)" }
$release = Get-Content -LiteralPath (Join-Path $root 'RELEASE.json') -Raw | ConvertFrom-Json
if ($release.version -ne '2.0.0.0' -or $release.rid -ne 'win-x64' -or !$release.selfContained) {
    throw 'Unexpected release metadata.'
}
$desktop = Join-Path $root 'Dino2.Desktop.exe'
$version = [Diagnostics.FileVersionInfo]::GetVersionInfo($desktop)
if ($version.FileVersion -ne '2.0.0.0' -or !$version.ProductVersion.StartsWith('2.0.0.0', [StringComparison]::Ordinal) -or
    !$version.ProductVersion.Contains($release.commit)) { throw 'Portable executable metadata mismatch.' }
"PASS ZIP SHA256=$archiveHash; files=$fileCount; manifest=$($manifest.Count); version=$($release.version); runtime=$($release.runtime); commit=$($release.commit)"
