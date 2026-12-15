param(
    [string]$Archive = 'artifacts/dino2-1.3-final/distribucion/Dino2-1.3-win-x64.zip',
    [string]$Output = 'artifacts/1.3-final-validation/portable'
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
Push-Location $root
try {
    $archivePath = (Resolve-Path -LiteralPath $Archive).Path
    $sha = (Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash
    if ($sha -ne ((Get-Content -LiteralPath "$archivePath.sha256" -Raw).Trim() -split '\s+')[0]) {
        throw 'El SHA-256 del ZIP difiere de su fichero externo.'
    }
    $outside = Join-Path ([IO.Path]::GetTempPath()) ('Dino2-1.3-portable-' + [guid]::NewGuid().ToString('N'))
    Expand-Archive -LiteralPath $archivePath -DestinationPath $outside
    $manifest = Get-Content -LiteralPath (Join-Path $outside 'RELEASE.json') -Raw | ConvertFrom-Json
    if ($manifest.commit -ne (git rev-parse HEAD) -or !$manifest.cleanTree -or $manifest.configuration -ne 'Release' -or $manifest.rid -ne 'win-x64') {
        throw 'RELEASE.json no corresponde a la revisión Release limpia.'
    }
    $checksums = Get-Content -LiteralPath (Join-Path $outside 'SHA256SUMS.txt')
    foreach ($entry in $checksums) {
        $expected, $relative = $entry -split '  ', 2
        $file = [IO.Path]::GetFullPath((Join-Path $outside $relative))
        if (!$file.StartsWith("$outside\", [StringComparison]::OrdinalIgnoreCase)) { throw 'Ruta inválida en SHA256SUMS.txt.' }
        if ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $expected) { throw "SHA-256 inválido para $relative." }
    }
    if ((Get-ChildItem -LiteralPath $outside -Recurse -File).Count -ne $checksums.Count + 1) {
        throw 'Hay archivos sin verificar en el ZIP.'
    }
    $portable = Start-Process -FilePath (Join-Path $outside 'Dino2.Desktop.exe') -WorkingDirectory $outside -WindowStyle Hidden -PassThru
    try {
        if (!$portable.WaitForInputIdle(20000) -or $portable.HasExited) { throw 'El ejecutable extraído no inició.' }
    }
    finally {
        if (!$portable.HasExited) {
            $null = $portable.CloseMainWindow()
            if (!$portable.WaitForExit(5000)) { Stop-Process -Id $portable.Id }
        }
    }
    $destination = (New-Item -ItemType Directory -Path $Output -Force).FullName
    $sdk = if (Test-Path '.tools/dotnet/dotnet.exe') { Join-Path $root '.tools/dotnet/dotnet.exe' } else { 'dotnet' }
    & $sdk build tests/Dino2.Desktop.Tests -c Release
    if ($LASTEXITCODE) { throw 'Falló la compilación del ejecutor de pruebas Desktop.' }
    $runner = 'tests/Dino2.Desktop.Tests/bin/Release/net10.0-windows'
    foreach ($suffix in 'dll', 'deps.json', 'runtimeconfig.json') {
        Copy-Item -LiteralPath (Join-Path $runner "Dino2.Desktop.Tests.$suffix") -Destination $outside
    }
    Push-Location $outside
    try {
        & $sdk (Join-Path $outside 'Dino2.Desktop.Tests.dll') --portable-1.3 $destination
        if ($LASTEXITCODE) { throw 'Fallaron los editores o la simulación con las DLL del ZIP extraído.' }
    }
    finally { Pop-Location }
    "Commit $($manifest.commit) · SHA-256 $sha · $($checksums.Count) archivos comprobados · extraído en $outside"
}
finally { Pop-Location }
