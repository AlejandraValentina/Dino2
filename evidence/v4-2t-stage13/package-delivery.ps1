$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$target = 'E:\V4-2T-viabilidad\ensayo-13-investigacion-integral'
$campaign = Join-Path $target 'evidence-v4-2t-stage13'
$portable = Join-Path $target 'portable-win-x64'
New-Item -ItemType Directory -Force $campaign | Out-Null
Get-ChildItem $PSScriptRoot -Force | Where-Object { $_.Name -ne 'package-delivery.ps1' } |
    Copy-Item -Destination $campaign -Recurse -Force

$sourceRegister = @'
# Registro de fuentes de la campaña V4

- **Luján et al. (2014), Applied Thermal Engineering**, DOI: https://doi.org/10.1016/j.applthermaleng.2014.04.045. Repositorio UPV: https://riunet.upv.es/server/api/core/bitstreams/68e49167-542a-4570-b567-a356cfddc481/content. Contrasta presiones de escape y transferencia térmica en un motor 125 cc; no son datos del V4. PDF de consulta guardado en `sources/Lujan-2014-2T-exhaust-heat-transfer.pdf`.
- **Cahoon, tesis doctoral (1971), Queen’s University Belfast**, “Unsteady gas flow through a naturally aspirated two-stroke internal combustion engine”: https://pure.qub.ac.uk/en/studentTheses/unsteady-gas-flow-through-a-naturally-aspirated-two-stroke-intern/. La ficha de la biblioteca lista 41 puntos en Greeves 380 Mk I/II/III; cambios múltiples entre versiones, no es una intervención geométrica de un solo factor ni geometría del V4.
- Repositorio de validación provisto por el usuario: `E:\V4-2T-viabilidad\biblioteca-validacion`. Fichas y resúmenes se trataron como índices de fuentes, no como medidas crudas si no tenían fichero experimental primario.
'@
Set-Content (Join-Path $campaign 'sources\SOURCE-REGISTER.md') $sourceRegister -Encoding utf8

$readme = @'
Dino2 — campaña de investigación V4, etapa 13

Ejecute Dino2.Desktop.exe para abrir la aplicación de Windows x64.
La CLI autocontenida está en Cli\Dino2.Cli.exe.
Los CSV de campaña, configuraciones originales y el informe están en ensayo-13\.

Esta campaña no valida experimentalmente el motor V4. Consulte INFORME-CIENTIFICO.md y VERIFICACION.md para límites y resultados.
La CLI incluye diagnóstico de estados radiales fuera del dominio; no modifica ni clampa el estado ni relaja la convergencia.
'@
Set-Content (Join-Path $portable 'README-PORTABLE.txt') $readme -Encoding utf8

$bundle = Join-Path $portable 'ensayo-13'
New-Item -ItemType Directory -Force $bundle | Out-Null
Get-ChildItem $PSScriptRoot -Recurse -File | Where-Object {
    $_.Extension -notin @('.pdf', '.png') -and $_.Name -ne 'DELIVERABLES.md'
} |
    ForEach-Object {
        $relative = [IO.Path]::GetRelativePath($PSScriptRoot, $_.FullName)
        $destination = Join-Path $bundle $relative
        New-Item -ItemType Directory -Force (Split-Path $destination) | Out-Null
        Copy-Item $_.FullName $destination -Force
    }
$plotBundle = Join-Path $bundle 'plots'
New-Item -ItemType Directory -Force $plotBundle | Out-Null
Get-ChildItem (Join-Path $PSScriptRoot 'plots') -Filter '*.png' | Copy-Item -Destination $plotBundle -Force

$cli = Join-Path $portable 'Cli\Dino2.Cli.exe'
$input = Join-Path $campaign 'original\V4-mono-5T-jet-original.dino2'
$smokeCsv = Join-Path $target 'portable-cli-smoke.csv'
$smokeTrace = Join-Path $target 'portable-cli-smoke-trace.csv'
$smokePressure = Join-Path $target 'portable-cli-smoke-pressure.csv'
$smokeLog = Join-Path $target 'portable-cli-smoke.log'
& $cli --2t $input $smokeCsv $smokeTrace $smokePressure *> $smokeLog
if ($LASTEXITCODE -ne 0) { throw 'Portable CLI smoke failed' }
Remove-Item $smokeCsv, (Join-Path $target 'portable-cli-smoke-trace.14000.csv'), $smokePressure -Force

$manifest = Join-Path $portable 'SHA256SUMS.txt'
Get-ChildItem $portable -Recurse -File | Where-Object { $_.FullName -ne $manifest } |
    Sort-Object FullName | ForEach-Object {
        $relative = [IO.Path]::GetRelativePath($portable, $_.FullName).Replace('\', '/')
        $hash = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash
        "$hash  $relative"
    } | Set-Content $manifest -Encoding utf8

$archive = Join-Path $target 'Dino2-V4-stage13-win-x64.zip'
Compress-Archive -Path (Join-Path $portable '*') -DestinationPath $archive -Force
Get-FileHash -LiteralPath $archive -Algorithm SHA256 | Format-List
Get-Content $smokeLog -Tail 8
