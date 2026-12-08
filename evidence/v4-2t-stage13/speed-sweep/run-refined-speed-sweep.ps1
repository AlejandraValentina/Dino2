$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$basePath = Join-Path $PSScriptRoot '..\original\V4-mono-5T-jet-original.dino2'
$cli = Join-Path $repo 'src\Dino2.Cli\bin\Release\net10.0\Dino2.Cli.dll'
$dotnet = 'E:\dino2\.tools\dotnet\dotnet.exe'
$cases = @()
foreach ($length in @(40, 100)) {
    foreach ($rpm in @(10500, 11500, 12500, 13500)) { $cases += [pscustomobject]@{ Length=$length; Rpm=$rpm } }
}
foreach ($rpm in @(10000, 10500, 11000, 11500, 12000, 12500, 13000, 13500, 14000, 14500, 15000)) {
    $cases += [pscustomobject]@{ Length=45; Rpm=$rpm }
}
$records = @()
foreach ($case in $cases) {
    $project = Get-Content -LiteralPath $basePath -Raw | ConvertFrom-Json
    foreach ($path in $project.project.current.independentTransfers.paths) { $path.geometry.lengthM = $case.Length / 1000.0 }
    $project.project.current.speeds.start = $case.Rpm
    $project.project.current.speeds.end = $case.Rpm
    $project.project.current.speeds.step = 500
    $tag = "L$($case.Length)mm-$($case.Rpm)rpm"
    $input = Join-Path $PSScriptRoot ($tag + '.dino2')
    $csv = Join-Path $PSScriptRoot ($tag + '.csv')
    $trace = Join-Path $PSScriptRoot ($tag + '-trace.csv')
    $pressure = Join-Path $PSScriptRoot ($tag + '-pressure.csv')
    $log = Join-Path $PSScriptRoot ($tag + '.log')
    $project | ConvertTo-Json -Depth 80 | Set-Content -LiteralPath $input -Encoding utf8
    & $dotnet $cli --2t $input $csv $trace $pressure *> $log
    $records += [pscustomobject]@{ case=$tag; length_mm=$case.Length; rpm=$case.Rpm; exit_code=$LASTEXITCODE; csv=(Test-Path $csv) }
    Write-Output "$tag exit=$LASTEXITCODE"
}
$records | Export-Csv (Join-Path $PSScriptRoot 'refined-speed-sweep-status.csv') -NoTypeInformation -Encoding utf8
