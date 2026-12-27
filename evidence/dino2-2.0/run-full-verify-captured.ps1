$ErrorActionPreference = 'Stop'
function global:dotnet {
    $stdoutPath = Join-Path (Get-Location) 'evidence/dino2-2.0/proxy.stdout.tmp'
    $stderrPath = Join-Path (Get-Location) 'evidence/dino2-2.0/proxy.stderr.tmp'
    $realDotnet = (Get-Command dotnet.exe -CommandType Application | Select-Object -First 1 -ExpandProperty Source)
    $start = [Diagnostics.ProcessStartInfo]::new($realDotnet)
    $start.WorkingDirectory = (Get-Location).Path
    $start.UseShellExecute = $false
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    $start.Arguments = (@($args | ForEach-Object { [string]$_ }) -join ' ')
    $process = [Diagnostics.Process]::new()
    $process.StartInfo = $start
    if (!$process.Start()) { throw 'No se pudo iniciar dotnet.' }
    $stdoutTask = $process.StandardOutput.ReadToEndAsync()
    $stderrTask = $process.StandardError.ReadToEndAsync()
    $process.WaitForExit()
    $output = $stdoutTask.GetAwaiter().GetResult()
    $diagnostic = $stderrTask.GetAwaiter().GetResult()
    if ($output) { Write-Output $output }
    if ($diagnostic) {
        [IO.File]::AppendAllText((Join-Path (Get-Location) 'evidence/dino2-2.0/REGRESION-proxy.native-stderr.log'),
            $diagnostic, [Text.UTF8Encoding]::new($false))
    }
    $global:LASTEXITCODE = $process.ExitCode
}

$stdoutPath = 'evidence/dino2-2.0/REGRESION-proxy.stdout.log'
$stderrPath = 'evidence/dino2-2.0/REGRESION-proxy.stderr.log'
[IO.File]::WriteAllText((Join-Path (Get-Location) 'evidence/dino2-2.0/REGRESION-proxy.native-stderr.log'), '',
    [Text.UTF8Encoding]::new($false))
& .\scripts\verify.ps1 1> $stdoutPath 2> $stderrPath
$exitCode = $LASTEXITCODE
Set-Content evidence/dino2-2.0/REGRESION-proxy.exitcode.txt $exitCode
exit $exitCode
