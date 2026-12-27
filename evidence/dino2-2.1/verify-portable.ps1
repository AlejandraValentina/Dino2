param(
    [string]$Archive = 'artifacts/dino2-2.1.0-final/distribucion/Dino2-2.1.0-win-x64.zip',
    [string]$ExtractTo = 'artifacts/dino2-2.1.0-final/portable-verify'
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
Push-Location $root
try {
    $archivePath = (Resolve-Path -LiteralPath $Archive).Path
    $extractPath = [IO.Path]::GetFullPath((Join-Path $root $ExtractTo))
    $expectedHash = (Get-Content -LiteralPath "$archivePath.sha256" -Raw).Split(' ', [StringSplitOptions]::RemoveEmptyEntries)[0]
    $actualHash = (Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash
    if ($actualHash -ne $expectedHash) { throw "Archive SHA-256 mismatch: $actualHash != $expectedHash" }
    if (Test-Path -LiteralPath $extractPath) { throw "Extraction target already exists: $extractPath" }

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [IO.Compression.ZipFile]::OpenRead($archivePath)
    try {
        $names = @($zip.Entries | ForEach-Object FullName)
        if ($names.Count -ne ($names | Sort-Object -Unique).Count) { throw 'ZIP contains duplicate entry names.' }
        foreach ($name in $names) {
            if ($name.StartsWith('/') -or $name -match '(^|/)\.\.(/|$)' -or $name.Contains('\')) { throw "Unsafe ZIP entry: $name" }
        }
        if ($names -notcontains 'Dino2.Desktop.exe' -or $names -notcontains 'Cli/Dino2.Cli.exe' -or
            $names -notcontains 'SHA256SUMS.txt' -or $names -notcontains 'RELEASE.json') { throw 'Portable package missing required files.' }
    } finally { $zip.Dispose() }

    Expand-Archive -LiteralPath $archivePath -DestinationPath $extractPath
    $manifestPath = Join-Path $extractPath 'SHA256SUMS.txt'
    $manifestRows = @(Get-Content -LiteralPath $manifestPath | Where-Object { $_ -match '^[A-Fa-f0-9]{64}  .+$' })
    foreach ($row in $manifestRows) {
        $match = [regex]::Match($row, '^([A-Fa-f0-9]{64})  (.+)$')
        $file = Join-Path $extractPath $match.Groups[2].Value.Replace('/', [IO.Path]::DirectorySeparatorChar)
        if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Manifest file missing: $($match.Groups[2].Value)" }
        $hash = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
        if ($hash -ne $match.Groups[1].Value) { throw "Manifest hash mismatch: $($match.Groups[2].Value)" }
    }
    if ($manifestRows.Count -ne ($names.Count - 1)) { throw "Manifest count $($manifestRows.Count) != ZIP file count $($names.Count - 1)." }
    $release = Get-Content -LiteralPath (Join-Path $extractPath 'RELEASE.json') -Raw | ConvertFrom-Json
    if ($release.version -ne '2.1.0.0' -or $release.runtime -ne '10.0.16' -or !$release.selfContained) {
        throw 'Release metadata version/runtime/selfContained mismatch.'
    }
    foreach ($required in @('coreclr.dll', 'PresentationFramework.dll', 'Cli/coreclr.dll', 'examples/2t-125cc.json', 'examples/pareto-2t-stinger.json')) {
        if (!(Test-Path -LiteralPath (Join-Path $extractPath $required) -PathType Leaf)) { throw "Required portable file missing: $required" }
    }

    $results = Join-Path $extractPath 'portable-smoke'
    New-Item -ItemType Directory -Path $results | Out-Null
    $cli = Join-Path $extractPath 'Cli/Dino2.Cli.exe'
    $savedProject = Join-Path $results 'saved-project.json'
    $save = Start-Process -FilePath $cli -ArgumentList @('--example-2t', $savedProject) -Wait -PassThru `
        -RedirectStandardOutput (Join-Path $results 'save.stdout.log') -RedirectStandardError (Join-Path $results 'save.stderr.log')
    $save.ExitCode | Set-Content -LiteralPath (Join-Path $results 'save.exitcode.txt')
    if ($save.ExitCode -ne 0 -or !(Test-Path -LiteralPath $savedProject)) { throw 'Portable project save failed.' }

    $curve = Join-Path $results 'curve.csv'
    $trace = Join-Path $results 'trace.csv'
    $pressure = Join-Path $results 'exhaust-pressure.csv'
    $sim = Start-Process -FilePath $cli -ArgumentList @('--2t', $savedProject, $curve, $trace, $pressure) -Wait -PassThru `
        -RedirectStandardOutput (Join-Path $results '2t.stdout.log') -RedirectStandardError (Join-Path $results '2t.stderr.log')
    $sim.ExitCode | Set-Content -LiteralPath (Join-Path $results '2t.exitcode.txt')
    $traceFiles = @()
    foreach ($rpm in @('4000', '5000', '6000')) { $traceFiles += [IO.Path]::ChangeExtension($trace, "$rpm.csv") }
    if ($sim.ExitCode -ne 0 -or !(Test-Path -LiteralPath $curve) -or
        $traceFiles.Where({ !(Test-Path -LiteralPath $_) }).Count -ne 0 -or !(Test-Path -LiteralPath $pressure)) {
        throw 'Portable 2T reopen/simulation/export failed.'
    }

    $paretoOutput = Join-Path $results 'pareto.json'
    $request = Join-Path $extractPath 'examples/pareto-2t-stinger.json'
    $opt = Start-Process -FilePath $cli -ArgumentList @('--design-2t-pareto', $request, $paretoOutput) -Wait -PassThru `
        -RedirectStandardOutput (Join-Path $results 'pareto.stdout.log') -RedirectStandardError (Join-Path $results 'pareto.stderr.log')
    $opt.ExitCode | Set-Content -LiteralPath (Join-Path $results 'pareto.exitcode.txt')
    if ($opt.ExitCode -ne 0 -or !(Test-Path -LiteralPath $paretoOutput)) { throw 'Portable Pareto CLI failed.' }
    $pareto = Get-Content -LiteralPath $paretoOutput -Raw | ConvertFrom-Json
    if ($pareto.candidates.Count -ne 3 -or $pareto.candidates.Where({ !$_.eligible }).Count -ne 0 -or $pareto.paretoFront.Count -lt 1) {
        throw 'Portable Pareto result incomplete or contains ineligible candidate.'
    }

    Write-Output "Portable SHA-256=$actualHash; manifest_entries=$($manifestRows.Count); version=$($release.version); runtime=$($release.runtime); commit=$($release.commit)"
    Write-Output "Portable save/reopen/2T/pressure export=PASS; Pareto candidates=$($pareto.candidates.Count), front=$($pareto.paretoFront -join ',')=PASS; results=$results"
}
finally { Pop-Location }
