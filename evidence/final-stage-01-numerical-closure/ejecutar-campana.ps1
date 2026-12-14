$ErrorActionPreference = 'Stop'
[System.Threading.Thread]::CurrentThread.CurrentCulture = [Globalization.CultureInfo]::InvariantCulture
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$dotnet = Join-Path $env:USERPROFILE '.dotnet\dotnet.exe'
$project = Join-Path $repo 'tests\Dino2.TwoStroke.Tests\Dino2.TwoStroke.Tests.csproj'
$runs = Join-Path $PSScriptRoot 'runs'
New-Item -ItemType Directory -Force -Path $runs | Out-Null

Push-Location $repo
try {
    & $dotnet build Dino2.slnx --no-restore
    if ($LASTEXITCODE -ne 0) { throw "La compilación terminó con código $LASTEXITCODE." }

    $cases = @(
        @{ Kind = 'all-cfl'; Cells = 12; Courant = 0.44 },
        @{ Kind = 'all-cfl'; Cells = 24; Courant = 0.44 },
        @{ Kind = 'all-cfl'; Cells = 48; Courant = 0.44 },
        @{ Kind = 'common-dt'; Cells = 12; Courant = 0.11 },
        @{ Kind = 'common-dt'; Cells = 24; Courant = 0.22 }
    )
    $results = [System.Collections.Generic.List[object]]::new()
    foreach ($case in $cases) {
        $caseOutput = & $dotnet run --project $project --no-build -- --final-stage-01-case `
            $case.Kind $case.Cells $case.Courant $runs
        if ($LASTEXITCODE -ne 0) { throw "Falló $($case.Kind), $($case.Cells), CFL $($case.Courant)." }
        $jsonLine = $caseOutput | Where-Object { $_ -like '{*' } | Select-Object -Last 1
        if (-not $jsonLine) { throw "No se recibió resultado JSON para $($case.Kind)/$($case.Cells)." }
        $results.Add(($jsonLine | ConvertFrom-Json))
        $results | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'runs.json') -Encoding utf8
        $results | ForEach-Object {
            [pscustomobject]@{
                variant = $_.variant
                transfer_cells_A = $_.cells.transfers[0].Cells
                transfer_cells_B = $_.cells.transfers[1].Cells
                intake_cells = $_.cells.intake
                exhaust_cells = $_.cells.exhaust
                courant_input = $_.Courant
                rpm = $_.rpm
                cycles = $_.Cycles
                accepted_steps_last_cycle = $_.acceptedStepsLastCycle
                solver_evaluations_last_cycle = $_.NumericalAudit.SolverEvaluations
                total_accepted_steps = $_.TotalAcceptedSteps
                total_rejected_steps = $_.TotalRejectedSteps
                periodic_error = $_.PeriodicError
                min_step_us = 1e6 * $_.NumericalAudit.MinimumStepS
                mean_step_us = 1e6 * $_.NumericalAudit.MeanStepS
                max_step_us = 1e6 * $_.NumericalAudit.MaximumStepS
                max_advective_cfl = $_.NumericalAudit.MaximumAdvectiveCourant
                max_acoustic_cfl = $_.NumericalAudit.MaximumAcousticCourant
                indicated_power_w = $_.IndicatedPowerW
                shaft_power_w = $_.ShaftPowerW
                torque_nm = $_.ShaftTorqueNm
                peak_pressure_pa = $_.PeakPressurePa
                trapped_fresh_kg = $_.FreshTrappedKg
                trapping_efficiency = $_.TrappingEfficiency
                scavenging_efficiency = $_.ScavengingEfficiency
                wall_time_s = $_.durationS
                cpu_time_s = $_.cpuSeconds
                peak_working_set_bytes = $_.peakWorkingSetBytes
                zone_negative_read_count = $_.NumericalAudit.ZoneNegativeReadCount
                zone_negative_read_sum_kg = $_.NumericalAudit.ZoneNegativeMassReadSumKg
                zone_negative_max_kg = $_.NumericalAudit.ZoneMaximumNegativeReadKg
                accepted_zone_projection_count = $_.NumericalAudit.AcceptedZoneProjectionCount
                accepted_zone_projected_mass_kg = $_.NumericalAudit.AcceptedZoneProjectedMassKg
                projection_energy_delta_j = $_.NumericalAudit.ZoneProjectionEnergyChangeJ
            }
        } | Export-Csv -LiteralPath (Join-Path $PSScriptRoot 'RENDIMIENTO.csv') -NoTypeInformation -Encoding utf8
    }
}
finally { Pop-Location }
