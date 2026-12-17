param([switch]$SkipDesktop)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$repoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $repoRoot
try {
    $dotnetExe = if (Test-Path -LiteralPath '.tools/dotnet/dotnet.exe') { Join-Path $repoRoot '.tools/dotnet/dotnet.exe' } else { 'dotnet' }
    function Invoke-VerifyStage([string]$Name, [scriptblock]$Action) {
        $watch = [System.Diagnostics.Stopwatch]::StartNew()
        try { & $Action }
        finally {
            $watch.Stop()
            Write-Output ("VERIFY_STAGE_SECONDS name={0} seconds={1:F2}" -f $Name, $watch.Elapsed.TotalSeconds)
        }
    }
    Invoke-VerifyStage 'build-release' {
        & $dotnetExe build Dino2.slnx -c Release
        if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
    }
    Invoke-VerifyStage 'version-consistency' {
        & (Join-Path $PSScriptRoot 'verify-version-consistency.ps1')
        if ($LASTEXITCODE -ne 0) { throw 'Product version consistency failed' }
    }
    if (!$SkipDesktop) {
        Invoke-VerifyStage 'Dino2.Desktop.Tests.turbo' {
            & $dotnetExe run --project tests/Dino2.Desktop.Tests -c Release --no-build -- --turbo-desktop artifacts/verification/turbo-desktop
            if ($LASTEXITCODE -ne 0) { throw 'Turbo Desktop acceptance checks failed' }
        }
    }
    Invoke-VerifyStage 'Dino2.Tests' {
        & $dotnetExe run --project tests/Dino2.Tests -c Release --no-build
        if ($LASTEXITCODE -ne 0) { throw 'Physics/storage checks failed' }
    }
    Invoke-VerifyStage 'Dino2.FourStroke.Tests.supercharging' {
        & $dotnetExe run --project tests/Dino2.FourStroke.Tests -c Release --no-build -- --supercharging-4t
        if ($LASTEXITCODE -ne 0) { throw 'Single-cylinder 4T supercharging checks failed' }
    }
    Invoke-VerifyStage 'Dino2.FourStroke.Tests' {
        & $dotnetExe run --project tests/Dino2.FourStroke.Tests -c Release --no-build
        if ($LASTEXITCODE -ne 0) { throw '4T physical/numerical checks failed' }
    }
    Invoke-VerifyStage 'Dino2.Reactive.Tests' {
        & $dotnetExe run --project tests/Dino2.Reactive.Tests -c Release --no-build
        if ($LASTEXITCODE -ne 0) { throw 'Reactive species/energy/convergence checks failed' }
    }
    Invoke-VerifyStage 'Dino2.Studies.Tests' {
        & $dotnetExe run --project tests/Dino2.Studies.Tests -c Release --no-build
        if ($LASTEXITCODE -ne 0) { throw 'Parametric study checks failed' }
    }
    Invoke-VerifyStage 'Dino2.TwoStroke.Tests' {
        & $dotnetExe run --project tests/Dino2.TwoStroke.Tests -c Release --no-build
        if ($LASTEXITCODE -ne 0) { throw '2T physical/numerical checks failed' }
    }
    Invoke-VerifyStage 'Dino2.TwoStroke.Tests.supercharging-2t' {
        & $dotnetExe run --project tests/Dino2.TwoStroke.Tests -c Release --no-build -- --supercharging-2t
        if ($LASTEXITCODE -ne 0) { throw '2T supercharging checks failed' }
    }
    Invoke-VerifyStage 'Dino2.TwoStroke.Tests.turbo-2t' {
        & $dotnetExe run --project tests/Dino2.TwoStroke.Tests -c Release --no-build -- --turbo-2t
        if ($LASTEXITCODE -ne 0) { throw 'Cycle-mean 2T turbo checks failed' }
    }
    Invoke-VerifyStage 'Dino2.TwoStroke.Tests.stage10' {
        & $dotnetExe run --project tests/Dino2.TwoStroke.Tests -c Release --no-build -- --stage10
        if ($LASTEXITCODE -ne 0) { throw 'Multicylinder 2T physical/numerical checks failed' }
    }
    Invoke-VerifyStage 'Dino2.Multicylinder.Tests' {
        & $dotnetExe run --project tests/Dino2.Multicylinder.Tests -c Release --no-build
        if ($LASTEXITCODE -ne 0) { throw 'Multicylinder physical/numerical checks failed' }
    }
    Invoke-VerifyStage 'Dino2.Multicylinder.Tests.turbo-network' {
        & $dotnetExe run --project tests/Dino2.Multicylinder.Tests -c Release --no-build -- --turbo-network
        if ($LASTEXITCODE -ne 0) { throw 'Turbo shaft/network checks failed' }
    }
    Invoke-VerifyStage 'Dino2.Multicylinder.Tests.mapped-turbo' {
        & $dotnetExe run --project tests/Dino2.Multicylinder.Tests -c Release --no-build -- --mapped-turbo
        if ($LASTEXITCODE -ne 0) { throw 'Mapped centrifugal turbo checks failed' }
    }
    Invoke-VerifyStage 'Dino2.Multicylinder.Tests.grouped-turbo' {
        & $dotnetExe run --project tests/Dino2.Multicylinder.Tests -c Release --no-build -- --grouped-turbo
        if ($LASTEXITCODE -ne 0) { throw 'Grouped turbo checks failed' }
    }
    foreach ($engine in 'L4', 'V8') {
        Invoke-VerifyStage "Dino2.Multicylinder.Tests.turbo-sensitivity.$engine" {
            & $dotnetExe run --project tests/Dino2.Multicylinder.Tests -c Release --no-build -- --turbo-sensitivity $engine
            if ($LASTEXITCODE -ne 0) { throw "Turbo sensitivity checks failed for $engine" }
        }
    }
    Invoke-VerifyStage 'Dino2.Multicylinder.Tests.physical-network' {
        & $dotnetExe run --project tests/Dino2.Multicylinder.Tests -c Release --no-build -- --physical-network
        if ($LASTEXITCODE -ne 0) { throw 'Physical network checks failed' }
    }
    Invoke-VerifyStage 'Dino2.Multicylinder.Tests.physical-matrix' {
        & $dotnetExe run --project tests/Dino2.Multicylinder.Tests -c Release --no-build -- --physical-network-matrix
        if ($LASTEXITCODE -ne 0) { throw 'Physical network matrix checks failed' }
    }
    Invoke-VerifyStage 'Dino2.Multicylinder.Tests.shared-case' {
        & $dotnetExe run --project tests/Dino2.Multicylinder.Tests -c Release --no-build -- --shared-case-final
        if ($LASTEXITCODE -ne 0) { throw 'Shared crankcase checks failed' }
    }
    Invoke-VerifyStage 'Dino2.Multicylinder.Tests.supercharging' {
        & $dotnetExe run --project tests/Dino2.Multicylinder.Tests -c Release --no-build -- --supercharging
        if ($LASTEXITCODE -ne 0) { throw 'Supercharging component checks failed' }
    }
    Invoke-VerifyStage 'Dino2.Multicylinder.Tests.supercharging-engines' {
        & $dotnetExe run --project tests/Dino2.Multicylinder.Tests -c Release --no-build -- --supercharging-engines-full
        if ($LASTEXITCODE -ne 0) { throw 'Supercharged engine checks failed' }
    }
    if (!$SkipDesktop) {
        Invoke-VerifyStage 'Dino2.Desktop.Tests' {
            & $dotnetExe run --project tests/Dino2.Desktop.Tests -c Release --no-build
            if ($LASTEXITCODE -ne 0) { throw 'Desktop checks failed' }
        }
        Invoke-VerifyStage 'Dino2.Desktop.Tests.generalized' {
            & $dotnetExe run --project tests/Dino2.Desktop.Tests -c Release --no-build -- --generalized-multicylinder artifacts/verification/generalized
            if ($LASTEXITCODE -ne 0) { throw 'Generalized multicylinder Desktop checks failed' }
        }
        Invoke-VerifyStage 'Dino2.Desktop.Tests.supercharging' {
            & $dotnetExe run --project tests/Dino2.Desktop.Tests -c Release --no-build -- --supercharging-desktop artifacts/verification/supercharging-desktop
            if ($LASTEXITCODE -ne 0) { throw 'Supercharging Desktop checks failed' }
        }
    }
    New-Item -ItemType Directory -Force artifacts/verification | Out-Null
    Invoke-VerifyStage 'CLI.otto' {
        & $dotnetExe run --project src/Dino2.Cli -c Release --no-build -- examples/otto-400cc.json artifacts/verification/otto-400cc.csv
        if ($LASTEXITCODE -ne 0) { throw 'Reference reproduction failed' }
    }
    Invoke-VerifyStage 'CLI.4T' {
        & $dotnetExe run --project src/Dino2.Cli -c Release --no-build -- --4t examples/4t-400cc.json artifacts/verification/4t-baseline.csv
        if ($LASTEXITCODE -ne 0) { throw '4T CLI reproduction failed' }
    }
    Invoke-VerifyStage 'CLI.2T' {
        & $dotnetExe run --project src/Dino2.Cli -c Release --no-build -- --2t examples/2t-125cc.json artifacts/verification/2t-125cc.csv artifacts/verification/2t-angle.csv
        if ($LASTEXITCODE -ne 0) { throw '2T CLI reproduction failed' }
    }
}
finally { Pop-Location }
