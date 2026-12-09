$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\\..')).Path
$stage = Join-Path $root 'evidence/x30-friction-scavenging'
$input = Join-Path $stage 'source/X30-Senior-zones.dino2'
$configPath = Join-Path $stage 'configs/X30-Senior-zones-Blair-11500.dino2'
$json = Get-Content -LiteralPath $input -Raw | ConvertFrom-Json
$json.project.current.speeds.start = 11500
$json.project.current.speeds.end = 11500
$json.project.current.speeds.step = 1
$json.project.current | Add-Member -NotePropertyName frictionModel -NotePropertyValue 'Blair1996' -Force
$json | ConvertTo-Json -Depth 80 | Set-Content -LiteralPath $configPath -Encoding utf8
$dotnet = if (Test-Path -LiteralPath 'E:/dino2/.tools/dotnet/dotnet.exe') { 'E:/dino2/.tools/dotnet/dotnet.exe' } else { 'dotnet' }
$dll = Join-Path $root 'src/Dino2.Cli/bin/Release/net10.0/Dino2.Cli.dll'
& $dotnet $dll --2t $configPath `
    (Join-Path $stage 'results/Senior-zones-Blair-11500.csv') `
    (Join-Path $stage 'results/Senior-zones-Blair-11500-trace.csv') *> (Join-Path $stage 'results/Senior-zones-Blair-11500.log')
if ($LASTEXITCODE -ne 0) { throw "Blair X30 11,500 rpm run failed: $LASTEXITCODE" }
