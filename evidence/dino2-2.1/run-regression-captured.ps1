$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
Push-Location $root
try {
    function global:dotnet {
        $nativeStderr = Join-Path (Get-Location) 'evidence/dino2-2.1/REGRESION.native-stderr.log'
        $realDotnet = (Get-Command dotnet.exe -CommandType Application | Select-Object -First 1 -ExpandProperty Source)
        $start = [Diagnostics.ProcessStartInfo]::new($realDotnet)
        $start.WorkingDirectory = (Get-Location).Path
        $start.UseShellExecute = $false
        $start.RedirectStandardOutput = $true
        $start.RedirectStandardError = $true
        foreach ($argument in $args) { $start.ArgumentList.Add([string]$argument) }
        $process = [Diagnostics.Process]::new()
        $process.StartInfo = $start
        if (!$process.Start()) { throw 'No se pudo iniciar dotnet.' }
        $stdoutTask = $process.StandardOutput.ReadToEndAsync()
        $stderrTask = $process.StandardError.ReadToEndAsync()
        $process.WaitForExit()
        $output = $stdoutTask.GetAwaiter().GetResult()
        $diagnostic = $stderrTask.GetAwaiter().GetResult()
        if ($output) { Write-Output $output }
        if ($diagnostic) { [IO.File]::AppendAllText($nativeStderr, $diagnostic, [Text.UTF8Encoding]::new($false)) }
        $global:LASTEXITCODE = $process.ExitCode
    }

    $nativeStderr = Join-Path $root 'evidence/dino2-2.1/REGRESION.native-stderr.log'
    [IO.File]::WriteAllText($nativeStderr, '', [Text.UTF8Encoding]::new($false))
    & (Join-Path $root 'scripts/verify.ps1') 1> 'evidence/dino2-2.1/REGRESION.stdout.log' 2> 'evidence/dino2-2.1/REGRESION.stderr.log'
    $exitCode = $LASTEXITCODE
    [IO.File]::WriteAllText((Join-Path $root 'evidence/dino2-2.1/REGRESION.exitcode.txt'), [string]$exitCode, [Text.UTF8Encoding]::new($false))
    exit $exitCode
}
finally { Pop-Location }
