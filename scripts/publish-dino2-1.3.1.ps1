param([string]$Output = 'artifacts/dino2-1.3.1-ux/distribucion')
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$repository = Split-Path -Parent $PSScriptRoot
Push-Location $repository
try {
    $dotnet = if (Test-Path '.tools/dotnet/dotnet.exe') {
        Join-Path $repository '.tools/dotnet/dotnet.exe'
    } else { 'dotnet' }
    $commit = git rev-parse HEAD
    if ($LASTEXITCODE) { throw 'No se pudo identificar el commit de 1.3.1.' }
    $tree = git status --porcelain
    if ($LASTEXITCODE -or $tree) { throw 'La distribución definitiva requiere un árbol limpio.' }
    $destination = (New-Item -ItemType Directory -Force -Path $Output).FullName
    $development = (Get-Item -LiteralPath 'artifacts/dino2-1.3.1-ux/desarrollo' -ErrorAction SilentlyContinue)
    if ($development -and $destination -eq $development.FullName) { throw 'El portable de desarrollo se preserva en su directorio original.' }
    $staging = (New-Item -ItemType Directory -Path (Join-Path $destination ("staging-" + [guid]::NewGuid().ToString('N')))).FullName
    $archiveName = 'Dino2-1.3.1-win-x64.zip'
    $archive = Join-Path $destination $archiveName
    $temporaryArchive = $archive + '.' + [guid]::NewGuid().ToString('N') + '.tmp'
    try {
        $publishOptions = @('publish','src/Dino2.Desktop','-c','Release','-r','win-x64','--self-contained','true',
            '--ignore-failed-sources','-o',$staging,'-p:RuntimeFrameworkVersion=10.0.15',
            '-p:Version=1.3.1','-p:DebugType=None','-p:DebugSymbols=false')
        & $dotnet @publishOptions
        if ($LASTEXITCODE) { throw 'Falló la publicación Release de Desktop.' }
        foreach ($name in 'Dino2.Desktop.exe', 'coreclr.dll', 'PresentationFramework.dll') {
            if (!(Test-Path -LiteralPath (Join-Path $staging $name) -PathType Leaf)) { throw "Falta $name." }
        }
        $docs = (New-Item -ItemType Directory (Join-Path $staging 'docs')).FullName
        $examples = (New-Item -ItemType Directory (Join-Path $staging 'examples')).FullName
        foreach ($name in 'dino2-1.0-inicio.md', 'dino2-1.0-manual.md') {
            Copy-Item -LiteralPath (Join-Path 'docs' $name) -Destination $docs
        }
        foreach ($name in 'LIMITACIONES-CIENTIFICAS.md', 'NOTAS-VERSION.md') {
            Copy-Item -LiteralPath (Join-Path 'evidence/final-stage-04-product-release' $name) -Destination $docs
        }
        Copy-Item -LiteralPath (Join-Path 'evidence/dino2-1.1-design-tools' 'MANUAL-HERRAMIENTAS.md') -Destination $docs
        Copy-Item -LiteralPath (Join-Path 'evidence/dino2-1.3-final-corrections' 'DICTAMEN-FINAL.md') -Destination (Join-Path $docs 'dino2-1.3-dictamen.md')
        Copy-Item -LiteralPath (Join-Path 'evidence/dino2-1.3-final-corrections' 'INVESTIGACION-Y-REFERENCIAS.md') -Destination (Join-Path $docs 'dino2-1.3-investigacion.md')
        foreach ($name in '2t-125cc-dino2-1.0.json', '2t-125cc-escape-ab.json', '2t-transfer-faces.json', '2t-perfil-sintetico.json',
                'multi-2t-physical-stage12.json', '4t-physical-stage12.json', 'multi-4t-physical-stage12.json', 'study-ducts-muscl.dino-study.json') {
            Copy-Item -LiteralPath (Join-Path 'examples' $name) -Destination $examples
        }
        foreach ($name in '2t-125cc.json', '4t-400cc.json', '4t-ducts-muscl-ab.json', 'multi-4t-inline3.json', 'multi-2t-inline2.json', 'otto-400cc.json') {
            Copy-Item -LiteralPath (Join-Path 'examples' $name) -Destination $examples
        }
        Copy-Item -LiteralPath 'docs/manual-desktop.md' -Destination $docs
        foreach ($name in 'powervalve-law.json', 'advanced-aux-rama1d.json', 'advanced-aux-directo.json', 'boost.json', 'knock-on95.json') {
            Copy-Item -LiteralPath (Join-Path 'evidence/dino2-1.3-priority-limitations' $name) -Destination $examples
        }
        Copy-Item -LiteralPath 'evidence/dino2-1.3-final-corrections/raw/blair-aux-directo.json' -Destination $examples
        Set-Content -LiteralPath (Join-Path $staging 'LEEME.md') -Encoding utf8 -Value @(
            '# Dino2 1.3.1', '', 'Revisión de interfaz de Dino2 1.3 (mismo solver). Extraé el ZIP completo y ejecutá Dino2.Desktop.exe.',
            '', 'Novedades 1.3: escapes auxiliares y colector común, boost ports, powervalves,',
            'arquitecturas V/bóxer/en línea con equilibrado cinemático, biblioteca Cd con dominios,',
            'barrido Blair compatible con las nuevas caras e indicador experimental de detonación.',
            'La combustión por entrainment está disponible en el banco de investigación.',
            '', '[Inicio rápido](docs/dino2-1.0-inicio.md) · [Manual](docs/dino2-1.0-manual.md) · [Dictamen 1.3](docs/dino2-1.3-dictamen.md)'
        )
        $endCommit = git rev-parse HEAD
        if ($LASTEXITCODE -or $endCommit -ne $commit) { throw 'La revisión cambió durante la publicación.' }
        $tree = git status --porcelain
        if ($LASTEXITCODE -or $tree) { throw 'El árbol cambió durante la publicación.' }
        @{ product = 'Dino2'; version = '1.3.1'; commit = $commit; configuration = 'Release';
            rid = 'win-x64'; runtime = '10.0.15'; selfContained = $true; cleanTree = $true } |
            ConvertTo-Json | Set-Content -LiteralPath (Join-Path $staging 'RELEASE.json') -Encoding utf8
        $files = Get-ChildItem -LiteralPath $staging -Recurse -File | Sort-Object FullName
        $files | ForEach-Object {
            $relative = [IO.Path]::GetRelativePath($staging, $_.FullName).Replace('\', '/')
            $digest = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash
            "$digest  $relative"
        } | Set-Content -LiteralPath (Join-Path $staging 'SHA256SUMS.txt') -Encoding utf8
        [IO.Compression.ZipFile]::CreateFromDirectory($staging, $temporaryArchive, [IO.Compression.CompressionLevel]::Optimal, $false)
        Move-Item -LiteralPath $temporaryArchive -Destination $archive -Force
        $hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash
        Set-Content -LiteralPath "$archive.sha256" -Encoding ascii -Value "$hash  $archiveName"
        Write-Output ("{0} · {1} bytes · {2} archivos incluidos · SHA-256 {3}" -f $archive,
            (Get-Item -LiteralPath $archive).Length, ($files.Count + 1), $hash)
    }
    finally {
        if (Test-Path -LiteralPath $temporaryArchive) { Remove-Item -LiteralPath $temporaryArchive }
        $resolvedStaging = (Resolve-Path -LiteralPath $staging).Path
        if ([IO.Path]::GetDirectoryName($resolvedStaging) -eq $destination -and
            [IO.Path]::GetFileName($resolvedStaging) -like 'staging-*') {
            Remove-Item -LiteralPath $resolvedStaging -Recurse -Force
        }
    }
}
finally { Pop-Location }
