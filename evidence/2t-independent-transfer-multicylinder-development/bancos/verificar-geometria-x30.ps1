$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$configRoot = Join-Path $root 'evidence\real-engines\configurations'
foreach ($engine in @('Senior', 'Junior')) {
    $path = Join-Path $configRoot "X30-$engine-trazado-fig9-sweep.json"
    $project = Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
    $cylinder = $project.project.current
    $hasIndependentTransfers = $null -ne $cylinder.independentTransfers
    $hasRunnerGeometry = $false
    if ($hasIndependentTransfers -and $cylinder.independentTransfers.paths.Count -gt 0) {
        $hasRunnerGeometry = @($cylinder.independentTransfers.paths | Where-Object {
            $null -ne $_.geometry -and $null -ne $_.geometry.lengthM -and $null -ne $_.geometry.throatM2
        }).Count -eq $cylinder.independentTransfers.paths.Count
    }
    [pscustomobject]@{
        Engine = "X30 $engine"
        Config = [IO.Path]::GetFileName($path)
        TransferPortThroatAreaM2 = [string]::Format([Globalization.CultureInfo]::InvariantCulture,
            '{0:R}', [double]$cylinder.transfer.throatM2)
        HasIndependentTransfers = $hasIndependentTransfers
        HasRunnerLengthOrCrossSection = $hasRunnerGeometry
    }
}
