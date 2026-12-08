$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$dotnet = 'E:\dino2\.tools\dotnet\dotnet.exe'
$dll = Join-Path $repo 'src\Dino2.Cli\bin\Release\net10.0\Dino2.Cli.dll'
$baseInput = Join-Path $PSScriptRoot '..\original\V4-mono-radial-original.dino2'
$out = $PSScriptRoot
$records = @()
$cases = @(
    @{Name='cells08-dt0325'; Cells=8; Step=.325; SecondOrder=$true; Far=8; End=.6133},
    @{Name='cells12-dt0325'; Cells=12; Step=.325; SecondOrder=$true; Far=8; End=.6133},
    @{Name='cells16-dt0325'; Cells=16; Step=.325; SecondOrder=$true; Far=8; End=.6133},
    @{Name='cells24-dt0325'; Cells=24; Step=.325; SecondOrder=$true; Far=8; End=.6133},
    @{Name='cells32-dt0325'; Cells=32; Step=.325; SecondOrder=$true; Far=8; End=.6133},
    @{Name='cells08-dt01625'; Cells=8; Step=.1625; SecondOrder=$true; Far=8; End=.6133},
    @{Name='cells08-dt008125'; Cells=8; Step=.08125; SecondOrder=$true; Far=8; End=.6133},
    @{Name='cells08-first-order'; Cells=8; Step=.325; SecondOrder=$false; Far=8; End=.6133},
    @{Name='cells16-first-order'; Cells=16; Step=.325; SecondOrder=$false; Far=8; End=.6133},
    @{Name='cells08-far4'; Cells=8; Step=.325; SecondOrder=$true; Far=4; End=.6133},
    @{Name='cells08-far16'; Cells=8; Step=.325; SecondOrder=$true; Far=16; End=.6133},
    @{Name='cells08-end05'; Cells=8; Step=.325; SecondOrder=$true; Far=8; End=.5},
    @{Name='cells08-end10'; Cells=8; Step=.325; SecondOrder=$true; Far=8; End=1.0}
)
foreach ($case in $cases) {
    $name = 'radial-' + $case.Name
    $input = Join-Path $out "$name.dino2"
    $csv = Join-Path $out "$name.csv"
    $trace = Join-Path $out "$name-trace.csv"
    $pressure = Join-Path $out "$name-pressure.csv"
    $log = Join-Path $out "$name.log"
    $project = Get-Content -LiteralPath $baseInput -Raw | ConvertFrom-Json
    $project.project.current.numerics.exhaustRadialMouth.cells = $case.Cells
    $project.project.current.numerics.exhaustRadialMouth.secondOrder = $case.SecondOrder
    $project.project.current.numerics.exhaustRadialMouth.farRadiusRatio = $case.Far
    $project.project.current.numerics.exhaustRadialMouth.endCorrectionRatio = $case.End
    $project.project.current.numerics.maximumStepDeg = $case.Step
    $project | ConvertTo-Json -Depth 80 | Set-Content -LiteralPath $input -Encoding UTF8
    & $dotnet $dll --2t $input $csv $trace $pressure *> $log
    $code = $LASTEXITCODE
    $records += [pscustomobject]@{case=$name; radial_cells=$case.Cells; maximum_step_deg=$case.Step;
        second_order=$case.SecondOrder; far_radius_ratio=$case.Far; end_correction_ratio=$case.End;
        exit_code=$code; result_csv=(Test-Path $csv); log="$name.log"}
    Write-Output "$name exit=$code"
}
$records | Export-Csv (Join-Path $out 'matrix-status.csv') -NoTypeInformation -Encoding UTF8
