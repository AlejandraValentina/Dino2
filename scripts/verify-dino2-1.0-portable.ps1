param([string]$Archive = 'artifacts/final-stage-04/distribucion/Dino2-1.0-win-x64.zip')
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$archivePath = (Resolve-Path -LiteralPath $Archive).Path
$expected = (Get-Content -LiteralPath "$archivePath.sha256" -Raw).Trim().Split(' ')[0]
if ((Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash -ne $expected) { throw 'SHA-256 inválido.' }
$temp = (Resolve-Path -LiteralPath ([IO.Path]::GetTempPath())).Path.TrimEnd('\')
$target = (New-Item -ItemType Directory (Join-Path $temp ("dino2-1.0-verify-" + [guid]::NewGuid().ToString('N')))).FullName
try {
    Expand-Archive -LiteralPath $archivePath -DestinationPath $target
    $files = @(Get-Content -LiteralPath (Join-Path $target 'SHA256SUMS.txt'))
    foreach ($line in $files) {
        $parts = $line -split '  ', 2
        if ($parts.Count -ne 2 -or $parts[0] -notmatch '^[a-fA-F0-9]{64}$') { throw 'Manifiesto inválido.' }
        $path = [IO.Path]::GetFullPath((Join-Path $target $parts[1]))
        if (!$path.StartsWith("$target\", [StringComparison]::OrdinalIgnoreCase) -or
            (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $parts[0]) { throw "Archivo inválido: $($parts[1])" }
    }
    if (@(Get-ChildItem -LiteralPath $target -Recurse -File).Count -ne $files.Count + 1) {
        throw 'La extracción contiene archivos sin manifiesto.'
    }
    $release = Get-Content -LiteralPath (Join-Path $target 'RELEASE.json') -Raw | ConvertFrom-Json
    if (!$release.selfContained -or $release.rid -ne 'win-x64') { throw 'Metadatos de distribución incompatibles.' }
    Write-Output "PASS manifiesto ZIP y $($files.Count) archivos internos · commit $($release.commit)"
    $smoke = Join-Path $PSScriptRoot 'smoke-publish.ps1'
    $previousRecovery = $env:DINO2_RECOVERY_DIRECTORY
    Push-Location $target
    try {
        $env:DINO2_RECOVERY_DIRECTORY = Join-Path $target 'recovery'
        & $smoke -Application (Join-Path $target 'Dino2.Desktop.exe') -ProjectOutput (Join-Path $target 'prueba') -KeepDefaultModel
    }
    finally { $env:DINO2_RECOVERY_DIRECTORY = $previousRecovery; Pop-Location }
}
finally {
    $resolved = (Resolve-Path -LiteralPath $target).Path
    if ([IO.Path]::GetDirectoryName($resolved) -eq $temp -and [IO.Path]::GetFileName($resolved) -like 'dino2-1.0-verify-*') {
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
