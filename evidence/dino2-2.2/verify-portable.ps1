param([string]$Archive = 'artifacts/dino2-2.2.0-final/distribucion/Dino2-2.2.0-win-x64.zip')
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$archivePath = (Resolve-Path -LiteralPath (Join-Path $root $Archive)).Path
$shaPath = "$archivePath.sha256"
if (!(Test-Path -LiteralPath $shaPath -PathType Leaf)) { throw 'Falta el sidecar SHA-256 del portable.' }
$hash = (Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash
$sidecar = (Get-Content -LiteralPath $shaPath -Raw).Trim()
if ($sidecar -notmatch '^([A-Fa-f0-9]{64})\s+') { throw 'Sidecar SHA-256 invalido.' }
if ($Matches[1] -ne $hash) { throw 'El SHA-256 del ZIP no coincide con su sidecar.' }

$verificationRoot = Join-Path $root ('artifacts/dino2-2.2-final/portable-verify-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $verificationRoot | Out-Null
$desktopProcess = $null
try {
    Expand-Archive -LiteralPath $archivePath -DestinationPath $verificationRoot -Force
    $releasePath = Join-Path $verificationRoot 'RELEASE.json'
    $release = Get-Content -LiteralPath $releasePath -Raw | ConvertFrom-Json
    if ($release.product -ne 'Dino2' -or $release.version -ne '2.2.0.0' -or $release.configuration -ne 'Release' -or
        $release.rid -ne 'win-x64' -or $release.runtime -ne '10.0.16' -or $release.selfContained -ne $true -or $release.cleanTree -ne $true) {
        throw 'RELEASE.json no coincide con el portable 2.2 self-contained esperado.'
    }
    $manifestPath = Join-Path $verificationRoot 'SHA256SUMS.txt'
    $manifestLines = @(Get-Content -LiteralPath $manifestPath)
    if (!$manifestLines.Count) { throw 'Manifiesto SHA-256 vacio.' }
    foreach ($line in $manifestLines) {
        if ($line -notmatch '^([A-Fa-f0-9]{64})  (.+)$') { throw "Linea de manifiesto invalida: $line" }
        $relative = $Matches[2].Replace('/', '\')
        $file = [IO.Path]::GetFullPath((Join-Path $verificationRoot $relative))
        $prefix = [IO.Path]::GetFullPath($verificationRoot).TrimEnd('\') + '\'
        if (!$file.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase) -or !(Test-Path -LiteralPath $file -PathType Leaf)) {
            throw "Ruta de manifiesto ausente o fuera de extraccion: $relative"
        }
        if ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $Matches[1]) { throw "Hash distinto: $relative" }
    }
    $manifestedCount = (Get-ChildItem -LiteralPath $verificationRoot -Recurse -File | Where-Object FullName -ne $manifestPath).Count
    if ($manifestedCount -ne $manifestLines.Count) { throw "Manifiesto parcial: files=$manifestedCount entries=$($manifestLines.Count)" }
    foreach ($required in 'Dino2.Desktop.exe', 'coreclr.dll', 'Cli/Dino2.Cli.exe', 'Cli/coreclr.dll', 'examples/2t-125cc.json') {
        if (!(Test-Path -LiteralPath (Join-Path $verificationRoot $required) -PathType Leaf)) { throw "Falta $required" }
    }
    $productVersion = (Get-Item -LiteralPath (Join-Path $verificationRoot 'Dino2.Desktop.exe')).VersionInfo.ProductVersion
    if (!$productVersion.StartsWith('2.2.0')) { throw "Version del ejecutable inesperada: $productVersion" }

    $desktopProcess = Start-Process -FilePath (Join-Path $verificationRoot 'Dino2.Desktop.exe') -WorkingDirectory $verificationRoot -WindowStyle Hidden -PassThru
    Start-Sleep -Seconds 5
    if ($desktopProcess.HasExited) { throw "Desktop termino al iniciar con codigo $($desktopProcess.ExitCode)." }
    Stop-Process -Id $desktopProcess.Id -Force
    $desktopProcess = $null

    $requestPath = Join-Path $verificationRoot 'portable-request.json'
    $resultPath = Join-Path $verificationRoot 'portable-result.json'
    $request = @{
        project = 'examples/2t-125cc.json'; workers = 2; checkpoint = 'portable-checkpoint.json'
        axes = @(@{ parameter = 'StingerLength'; minimum = 130; maximum = 150; step = 20 })
        objectives = @(@{ kind = 'PeakPower' }, @{ kind = 'MinimumBsfc' })
        constraints = @(@{ kind = 'MaximumPeakPressurePa'; limit = 9000000 })
    } | ConvertTo-Json -Depth 8
    [IO.File]::WriteAllText($requestPath, $request, [Text.UTF8Encoding]::new($false))
    $start = [Diagnostics.ProcessStartInfo]::new((Join-Path $verificationRoot 'Cli/Dino2.Cli.exe'))
    $start.WorkingDirectory = $verificationRoot
    $start.UseShellExecute = $false
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    $start.Arguments = "--design-2t-pareto `"$requestPath`" `"$resultPath`""
    $process = [Diagnostics.Process]::new(); $process.StartInfo = $start
    if (!$process.Start()) { throw 'No se pudo iniciar la CLI extraida.' }
    $stdoutTask = $process.StandardOutput.ReadToEndAsync(); $stderrTask = $process.StandardError.ReadToEndAsync()
    $process.WaitForExit()
    $stdout = $stdoutTask.GetAwaiter().GetResult(); $stderr = $stderrTask.GetAwaiter().GetResult()
    if ($stdout) { Write-Output $stdout }
    if ($stderr) { Write-Output "CLI stderr: $stderr" }
    if ($process.ExitCode -ne 0) { throw "La CLI extraida termino con codigo $($process.ExitCode)." }
    $result = Get-Content -LiteralPath $resultPath -Raw | ConvertFrom-Json
    if ($result.candidates.Count -ne 3 -or !$result.paretoFront.Count) { throw 'La CLI extraida no produjo el frente esperado.' }
    Write-Output "PORTABLE_VERIFY=PASS sha256=$hash files=$manifestedCount version=$($release.version) cli_candidates=$($result.candidates.Count) front=$($result.paretoFront -join ',') commit=$($release.commit)"
}
finally {
    if ($desktopProcess -and !$desktopProcess.HasExited) { Stop-Process -Id $desktopProcess.Id -Force }
    if (Test-Path -LiteralPath $verificationRoot) {
        $resolved = (Resolve-Path -LiteralPath $verificationRoot).Path
        $allowedPrefix = (Join-Path $root 'artifacts/dino2-2.2-final').TrimEnd('\') + '\'
        if ($resolved.StartsWith($allowedPrefix, [StringComparison]::OrdinalIgnoreCase)) { Remove-Item -LiteralPath $resolved -Recurse -Force }
    }
}
