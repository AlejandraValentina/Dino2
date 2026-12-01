param([switch]$SkipDesktop)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$repoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $repoRoot
try {
    $dotnetExe = if (Test-Path -LiteralPath '.tools/dotnet/dotnet.exe') { Join-Path $repoRoot '.tools/dotnet/dotnet.exe' } else { 'dotnet' }
    $env:PATH = 'E:\dino2\.tools\dotnet;' + $env:PATH
    if ($SkipDesktop) { & .\scripts\verify.ps1 -SkipDesktop } else { & .\scripts\verify.ps1 }
    if ($LASTEXITCODE -ne 0) { throw 'Stage 15 regression failed' }
    & $dotnetExe run --project src/Dino2.Cli -c Release --no-build -- --calibrate-synthetic evidence/stage16-synthetic-results.json
    if ($LASTEXITCODE -ne 0) { throw 'Synthetic calibration banks failed' }
    & $dotnetExe run --project src/Dino2.Cli -c Release --no-build -- --calibrate-csv examples/calibration-design-synthetic.json examples/calibration-observations-synthetic.csv evidence/stage16-csv-result.json
    if ($LASTEXITCODE -ne 0) { throw 'CSV calibration import failed' }
    & $dotnetExe run --project src/Dino2.Cli -c Release --no-build -- --calibrate examples/calibration-problem-synthetic.json evidence/stage16-json-result.json
    if ($LASTEXITCODE -ne 0) { throw 'JSON calibration campaign failed' }
    Write-Output 'STAGE16_REGRESSION=PASS'
}
finally { Pop-Location }
