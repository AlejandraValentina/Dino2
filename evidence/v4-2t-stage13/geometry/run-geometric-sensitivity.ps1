$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$basePath = Join-Path $PSScriptRoot '..\original\V4-mono-5T-jet-original.dino2'
$cli = Join-Path $repo 'src\Dino2.Cli\bin\Release\net10.0\Dino2.Cli.dll'
$dotnet = 'E:\dino2\.tools\dotnet\dotnet.exe'
$cases = @(
    @{ Name='transfer-diameter-19mm'; Kind='duct-diameter'; Value=.019 },
    @{ Name='transfer-diameter-23mm'; Kind='duct-diameter'; Value=.023 },
    @{ Name='three-paths-normalized'; Kind='three-paths'; Value=0 },
    @{ Name='header-minus-20pct'; Kind='header'; Value=.8 },
    @{ Name='header-plus-20pct'; Kind='header'; Value=1.2 },
    @{ Name='belly-minus-10pct'; Kind='belly'; Value=.9 },
    @{ Name='belly-plus-10pct'; Kind='belly'; Value=1.1 },
    @{ Name='stinger-minus-10pct'; Kind='stinger'; Value=.9 },
    @{ Name='stinger-plus-10pct'; Kind='stinger'; Value=1.1 }
)
$records = @()
foreach ($case in $cases) {
    $project = Get-Content -LiteralPath $basePath -Raw | ConvertFrom-Json
    $current = $project.project.current
    switch ($case.Kind) {
        'duct-diameter' { foreach ($path in $current.independentTransfers.paths) { $path.geometry.reservoirDiameterM = $case.Value } }
        'three-paths' {
            $paths = @($current.independentTransfers.paths | Select-Object -First 3)
            $sum = ($paths | Measure-Object -Property areaFraction -Sum).Sum
            foreach ($path in $paths) { $path.areaFraction /= $sum }
            $current.independentTransfers.paths = $paths
        }
        'header' { $current.expansion.headerM *= $case.Value }
        'belly' { $current.expansion.bellyDiameterM *= $case.Value }
        'stinger' { $current.expansion.stingerDiameterM *= $case.Value }
    }
    $input = Join-Path $PSScriptRoot ($case.Name + '.dino2')
    $csv = Join-Path $PSScriptRoot ($case.Name + '.csv')
    $trace = Join-Path $PSScriptRoot ($case.Name + '-trace.csv')
    $pressure = Join-Path $PSScriptRoot ($case.Name + '-pressure.csv')
    $log = Join-Path $PSScriptRoot ($case.Name + '.log')
    $project | ConvertTo-Json -Depth 80 | Set-Content -LiteralPath $input -Encoding utf8
    & $dotnet $cli --2t $input $csv $trace $pressure *> $log
    $records += [pscustomobject]@{ case=$case.Name; factor=$case.Kind; value=$case.Value; exit_code=$LASTEXITCODE; csv=(Test-Path $csv) }
    Write-Output "$($case.Name) exit=$LASTEXITCODE"
}
$records | Export-Csv (Join-Path $PSScriptRoot 'geometric-sensitivity-status.csv') -NoTypeInformation -Encoding utf8
