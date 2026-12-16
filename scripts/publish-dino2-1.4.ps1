param([string]$Output = 'artifacts/dino2-1.4-final/distribucion')
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$repository = Split-Path -Parent $PSScriptRoot
Push-Location $repository
try {
    $dotnet = if (Test-Path '.tools/dotnet/dotnet.exe') { Join-Path $repository '.tools/dotnet/dotnet.exe' } else { 'dotnet' }
    $commit = git rev-parse HEAD
    if ($LASTEXITCODE) { throw 'No se pudo identificar la revisión.' }
    $tree = git status --porcelain
    if ($LASTEXITCODE -or $tree) { throw 'La distribución requiere un árbol limpio.' }
    $destination = (New-Item -ItemType Directory -Force -Path $Output).FullName
    $archiveName = 'Dino2-1.4-win-x64.zip'
    $archive = Join-Path $destination $archiveName
    if ((Test-Path -LiteralPath $archive) -or (Test-Path -LiteralPath "$archive.sha256")) {
        throw "Ya existe una distribución en $destination."
    }
    $staging = (New-Item -ItemType Directory -Path (Join-Path $destination ("staging-" + [guid]::NewGuid().ToString('N')))).FullName
    $temporaryArchive = "$archive.$([guid]::NewGuid().ToString('N')).tmp"
    try {
        $runtime = '10.0.15'
        & $dotnet publish src/Dino2.Desktop -c Release -r win-x64 --self-contained true --ignore-failed-sources `
            -o $staging "-p:RuntimeFrameworkVersion=$runtime" "-p:SourceRevisionId=$commit" '-p:DebugType=None' '-p:DebugSymbols=false'
        if ($LASTEXITCODE) { throw 'Falló la publicación de Desktop.' }
        foreach ($name in 'Dino2.Desktop.exe', 'coreclr.dll', 'PresentationFramework.dll') {
            if (!(Test-Path -LiteralPath (Join-Path $staging $name) -PathType Leaf)) { throw "Falta $name." }
        }
        $examples = (New-Item -ItemType Directory (Join-Path $staging 'examples')).FullName
        $docs = (New-Item -ItemType Directory (Join-Path $staging 'docs')).FullName
        Copy-Item -Path 'docs/*.md' -Destination $docs
        Copy-Item -Path 'examples/*.json' -Destination $examples
        $evidence = 'evidence/dino2-1.4-multicylinder'
        foreach ($name in 'DICTAMEN-FINAL.md', 'GRAFO-GASEOSO-DEFINITIVO.md', 'DESKTOP-FINAL.md', 'CARTER-COMPARTIDO-FINAL.md') {
            Copy-Item -LiteralPath (Join-Path $evidence $name) -Destination $docs
        }
        Copy-Item -LiteralPath (Join-Path $evidence 'L4-physical-network.d4m') -Destination $examples
        @('# Dino2 1.4', '', 'Extraé el ZIP completo y ejecutá Dino2.Desktop.exe.',
            'En Inicio, abrí el multicilíndrico 4T generalizado y elegí una plantilla V12, W12, V16 o W16.',
            'Consultá docs/DESKTOP-FINAL.md y docs/DICTAMEN-FINAL.md para el alcance de la versión.') |
            Set-Content -LiteralPath (Join-Path $staging 'LEEME.md') -Encoding utf8
        $endCommit = git rev-parse HEAD
        if ($LASTEXITCODE -or $endCommit -ne $commit) { throw 'Cambió el commit durante la publicación.' }
        $tree = git status --porcelain
        if ($LASTEXITCODE -or $tree) { throw 'Cambió el árbol durante la publicación.' }
        @{ product = 'Dino2'; version = '1.4.0'; commit = $commit; configuration = 'Release'; rid = 'win-x64';
            runtime = $runtime; selfContained = $true; cleanTree = $true } |
            ConvertTo-Json | Set-Content -LiteralPath (Join-Path $staging 'RELEASE.json') -Encoding utf8
        Get-ChildItem -LiteralPath $staging -Recurse -File | Sort-Object FullName | ForEach-Object {
            $relative = [IO.Path]::GetRelativePath($staging, $_.FullName).Replace('\', '/')
            "$((Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash)  $relative"
        } | Set-Content -LiteralPath (Join-Path $staging 'SHA256SUMS.txt') -Encoding utf8
        [IO.Compression.ZipFile]::CreateFromDirectory($staging, $temporaryArchive, [IO.Compression.CompressionLevel]::Optimal, $false)
        Move-Item -LiteralPath $temporaryArchive -Destination $archive
        $hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash
        "$hash  $archiveName" | Set-Content -LiteralPath "$archive.sha256" -Encoding ascii
        Write-Output "$archive | SHA-256 $hash"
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
