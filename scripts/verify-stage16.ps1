param([switch]$SkipDesktop)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$repoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $repoRoot
try {
    $dotnetExe = if (Test-Path -LiteralPath '.tools/dotnet/dotnet.exe') { Join-Path $repoRoot '.tools/dotnet/dotnet.exe' }
        elseif (Test-Path -LiteralPath 'E:\dino2-research\stage16-integral\_sdk\dotnet.exe') { 'E:\dino2-research\stage16-integral\_sdk\dotnet.exe' }
        else { 'dotnet' }
    $env:PATH = (Split-Path -Parent $dotnetExe) + ';' + $env:PATH
    if ($SkipDesktop) { & .\scripts\verify.ps1 -SkipDesktop } else { & .\scripts\verify.ps1 }
    if ($LASTEXITCODE -ne 0) { throw 'Stage 15 regression failed' }
    & $dotnetExe run --project src/Dino2.Cli -c Release --no-build -- --calibrate-synthetic evidence/stage16-synthetic-results.json
    if ($LASTEXITCODE -ne 0) { throw 'Synthetic calibration banks failed' }
    & $dotnetExe run --project src/Dino2.Cli -c Release --no-build -- --calibrate-csv examples/calibration-design-synthetic.json examples/calibration-observations-synthetic.csv evidence/stage16-csv-result.json
    if ($LASTEXITCODE -ne 0) { throw 'CSV calibration import failed' }
    & $dotnetExe run --project src/Dino2.Cli -c Release --no-build -- --calibrate examples/calibration-problem-synthetic.json evidence/stage16-json-result.json
    if ($LASTEXITCODE -ne 0) { throw 'JSON calibration campaign failed' }
    $campaignRoot = Join-Path $repoRoot 'artifacts/stage16-campaigns'
    New-Item -ItemType Directory -Force $campaignRoot | Out-Null
    foreach ($fixture in @('physical-2t-adapter', 'physical-4t-friction', 'physical-multi-2t-adapter', 'physical-multi-4t-adapter')) {
        $design = "examples/${fixture}-design.json"
        $campaign = Join-Path $campaignRoot "$fixture-campaign.json"
        $truth = Join-Path $campaignRoot "$fixture-truth.json"
        $result = Join-Path $campaignRoot "$fixture-result.json"
        & $dotnetExe src/Dino2.Cli/bin/Release/net10.0/Dino2.Cli.dll --generate-physical-synthetic $design $campaign $truth
        if ($LASTEXITCODE -ne 0) { throw "Physical synthetic generation failed: $fixture" }
        & $dotnetExe src/Dino2.Cli/bin/Release/net10.0/Dino2.Cli.dll --calibrate-physical $campaign $result
        if ($LASTEXITCODE -ne 0 -and $LASTEXITCODE -ne 3) { throw "Physical synthetic calibration failed: $fixture" }
    }
    Write-Output 'STAGE16_REGRESSION=PASS'
}
finally { Pop-Location }
