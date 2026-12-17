param(
    [string]$Archive = 'artifacts/dino2-1.5-final/distribucion/Dino2-1.5-win-x64.zip',
    [string]$ExpectedCommit = 'HEAD'
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$archivePath = (Resolve-Path -LiteralPath $Archive).Path
$expected = (Get-Content -LiteralPath "$archivePath.sha256" -Raw).Trim().Split(' ')[0]
if ((Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash -ne $expected) { throw 'SHA-256 del ZIP inválido.' }
$temp = (Resolve-Path -LiteralPath ([IO.Path]::GetTempPath())).Path.TrimEnd('\')
$target = (New-Item -ItemType Directory (Join-Path $temp ("dino2-1.5-verify-" + [guid]::NewGuid().ToString('N')))).FullName
Expand-Archive -LiteralPath $archivePath -DestinationPath $target
$manifest = @(Get-Content -LiteralPath (Join-Path $target 'SHA256SUMS.txt'))
$paths = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
foreach ($line in $manifest) {
    $hash, $relative = $line -split '  ', 2
    if ($hash -notmatch '^[a-fA-F0-9]{64}$' -or !$relative) { throw "Entrada del manifiesto inválida: $line" }
    $path = [IO.Path]::GetFullPath((Join-Path $target $relative))
    if (!$path.StartsWith("$target\", [StringComparison]::OrdinalIgnoreCase) -or !$paths.Add($path) -or
        (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $hash) { throw "Archivo inválido: $relative" }
}
if (@(Get-ChildItem -LiteralPath $target -Recurse -File).Count -ne $paths.Count + 1) {
    throw 'La extracción contiene archivos fuera del manifiesto.'
}
$release = Get-Content -LiteralPath (Join-Path $target 'RELEASE.json') -Raw | ConvertFrom-Json
$repository = Split-Path -Parent $PSScriptRoot
$actual = git -C $repository rev-parse --verify "$ExpectedCommit^{commit}"
if ($LASTEXITCODE -or $release.commit -ne $actual -or !$release.cleanTree -or !$release.selfContained -or
    $release.configuration -ne 'Release' -or $release.rid -ne 'win-x64' -or $release.version -ne '1.5.0') {
    throw 'RELEASE.json no coincide con la distribución Release esperada.'
}
$exe = Join-Path $target 'Dino2.Desktop.exe'
$version = [Diagnostics.FileVersionInfo]::GetVersionInfo($exe)
if ($version.FileVersion -ne '1.5.0.0' -or !$version.ProductVersion.Contains($release.commit)) {
    throw "Versión o revisión inesperada en el ejecutable: $($version.ProductVersion)."
}
Write-Output "PASS SHA-256 $expected, $($paths.Count) archivos internos, commit $actual, versión $($version.FileVersion)"
$observations = & (Join-Path $PSScriptRoot 'smoke-dino2-1.5.ps1') -Application $exe -ProjectOutput (Join-Path $target 'prueba') -BoostedProject (Join-Path $target 'examples/supercharging-v8-roots.d4m')
$observations
if ($observations -notcontains "RUNTIME=$(Join-Path $target 'coreclr.dll')") {
    throw 'No se cargó el runtime del portable extraído.'
}
Write-Output "PASS portable extraído fuera del repositorio | $target"

