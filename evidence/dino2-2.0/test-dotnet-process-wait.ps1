$ErrorActionPreference = 'Stop'
function global:dotnet {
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
    Write-Output $stdoutTask.GetAwaiter().GetResult()
    [Console]::Error.Write($stderrTask.GetAwaiter().GetResult())
    $global:LASTEXITCODE = $process.ExitCode
}
dotnet build Dino2.slnx -c Release --no-restore
exit $LASTEXITCODE
