$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$repoPath = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$dotnetPath = Join-Path $repoPath '.tools\dotnet\dotnet.exe'
$projectPath = Join-Path $repoPath 'tests\Dino2.Multicylinder.Tests'
$runPath = Join-Path $PSScriptRoot 'runs'
New-Item -ItemType Directory -Force -Path $runPath | Out-Null
$cases = @(
    @{ Name = 'generalized-mechanics'; Arguments = @('--generalized-mechanics'); ExpectSuccess = $true },
    @{ Name = 'L4'; Arguments = @('--generalized-gas', 'L4'); ExpectSuccess = $true },
    @{ Name = 'L6'; Arguments = @('--generalized-gas', 'L6'); ExpectSuccess = $true },
    @{ Name = 'V8'; Arguments = @('--generalized-gas', 'V8'); ExpectSuccess = $true },
    @{ Name = 'B4'; Arguments = @('--generalized-gas', 'B4'); ExpectSuccess = $true },
    @{ Name = 'diffgeom'; Arguments = @('--generalized-gas', 'diffgeom'); ExpectSuccess = $true },
    @{ Name = 'simultaneous'; Arguments = @('--generalized-gas', 'simultaneous'); ExpectSuccess = $true },
    @{ Name = 'V12'; Arguments = @('--generalized-gas', 'V12'); ExpectSuccess = $true },
    @{ Name = 'W12'; Arguments = @('--generalized-gas', 'W12'); ExpectSuccess = $true },
    @{ Name = 'V16'; Arguments = @('--generalized-gas', 'V16'); ExpectSuccess = $true },
    @{ Name = 'W16'; Arguments = @('--generalized-gas', 'W16'); ExpectSuccess = $true },
    @{ Name = 'V4sim'; Arguments = @('--generalized-2t', 'V4sim'); ExpectSuccess = $true },
    @{ Name = 'V4aux'; Arguments = @('--generalized-2t', 'V4aux'); ExpectSuccess = $true },
    @{ Name = 'V4groups'; Arguments = @('--generalized-2t', 'V4groups'); ExpectSuccess = $true },
    @{ Name = 'order'; Arguments = @('--generalized-gas', 'order'); ExpectSuccess = $true },
    @{ Name = 'sharedcase'; Arguments = @('--generalized-2t', 'sharedcase'); ExpectSuccess = $true }
)
$summary = foreach ($case in $cases) {
    $logPath = Join-Path $runPath ($case.Name + '.log')
    & $dotnetPath run --project $projectPath -c Release --no-build -- @($case.Arguments) *> $logPath
    $exitCode = $LASTEXITCODE
    $passed = ($exitCode -eq 0) -eq $case.ExpectSuccess
    [pscustomobject]@{
        Case = $case.Name
        ExpectedSuccess = $case.ExpectSuccess
        ExitCode = $exitCode
        EvidenceStatus = if (!$case.ExpectSuccess -and $exitCode -ne 0) { 'expected-rejection' } elseif ($passed) { 'passed' } else { 'unexpected' }
        Log = Join-Path 'runs' (Split-Path -Leaf $logPath)
    }
    if (!$passed) { throw "Unexpected exit status $exitCode for $($case.Name). See $logPath" }
}
$summary | Export-Csv (Join-Path $PSScriptRoot 'ACCEPTANCE-SMOKE.csv') -NoTypeInformation -Encoding UTF8
$summary | Format-Table -AutoSize
