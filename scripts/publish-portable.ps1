param([string]$DestinationDirectory)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
Add-Type -AssemblyName System.IO.Compression
Set-StrictMode -Version Latest
$repository = Split-Path -Parent $PSScriptRoot
Push-Location $repository
try {
    [xml]$props = Get-Content -Raw -LiteralPath 'Directory.Build.props'
    $version = [version]($props.Project.PropertyGroup.VersionPrefix + '.0')
    $label = $version.ToString(3)
    if (!$DestinationDirectory) { $DestinationDirectory = "artifacts/dino2-$label-final/distribucion" }
    $dotnet = if (Test-Path -LiteralPath '.tools/dotnet/dotnet.exe') { Join-Path $repository '.tools/dotnet/dotnet.exe' } else { 'dotnet' }
    $commit = (git rev-parse HEAD).Trim()
    if ($LASTEXITCODE) { throw 'No se pudo identificar el commit.' }
    if (git status --porcelain) { throw 'La distribución requiere un árbol Git limpio.' }
    $destination = (New-Item -ItemType Directory -Force -Path $DestinationDirectory).FullName
    $archiveName = "Dino2-$label-win-x64.zip"
    $archive = Join-Path $destination $archiveName
    if ((Test-Path -LiteralPath $archive) -or (Test-Path -LiteralPath "$archive.sha256")) {
        throw "Ya existe una distribución en $destination."
    }
    $staging = (New-Item -ItemType Directory -Path (Join-Path $destination ("staging-" + [guid]::NewGuid().ToString('N')))).FullName
    $temporaryArchive = "$archive.$([guid]::NewGuid().ToString('N')).tmp"
    try {
        & $dotnet publish src/Dino2.Desktop -c Release -r win-x64 --self-contained true --ignore-failed-sources `
            -o $staging "-p:RuntimeFrameworkVersion=10.0.16" "-p:SourceRevisionId=$commit" '-p:DebugType=None' '-p:DebugSymbols=false'
        if ($LASTEXITCODE) { throw 'Falló la publicación de Desktop.' }
        foreach ($name in 'Dino2.Desktop.exe', 'coreclr.dll', 'PresentationFramework.dll') {
            if (!(Test-Path -LiteralPath (Join-Path $staging $name) -PathType Leaf)) { throw "Falta $name en el portable." }
        }
        $cliStaging = (New-Item -ItemType Directory -Path (Join-Path $staging 'Cli')).FullName
        & $dotnet publish src/Dino2.Cli -c Release -r win-x64 --self-contained true --ignore-failed-sources `
            -o $cliStaging "-p:RuntimeFrameworkVersion=10.0.16" "-p:SourceRevisionId=$commit" '-p:DebugType=None' '-p:DebugSymbols=false'
        if ($LASTEXITCODE) { throw 'Falló la publicación de CLI.' }
        foreach ($name in 'Dino2.Cli.exe', 'coreclr.dll') {
            if (!(Test-Path -LiteralPath (Join-Path $cliStaging $name) -PathType Leaf)) { throw "Falta Cli/$name en el portable." }
        }
        $examples = (New-Item -ItemType Directory (Join-Path $staging 'examples')).FullName
        $docs = (New-Item -ItemType Directory (Join-Path $staging 'docs')).FullName
        Copy-Item -Path 'docs/*.md' -Destination $docs
        $productDocs = (New-Item -ItemType Directory (Join-Path $docs 'dino2-3.0')).FullName
        Copy-Item -Path 'docs/dino2-3.0/*.md' -Destination $productDocs
        $captures = if (Test-Path -LiteralPath 'evidence/dino2-3.0/capturas' -PathType Container) {
            @(Get-ChildItem -LiteralPath 'evidence/dino2-3.0/capturas' -Filter '*.png' -File)
        } else { @() }
        if ($captures.Count -gt 0) {
            $captureDocs = (New-Item -ItemType Directory (Join-Path $docs 'capturas')).FullName
            Copy-Item -LiteralPath $captures.FullName -Destination $captureDocs
        }
        Copy-Item -LiteralPath 'LICENSE', 'THIRD-PARTY-NOTICES.md' -Destination $staging
        Copy-Item -Path 'examples/*.json' -Destination $examples
        Copy-Item -Path 'examples/*.csv' -Destination $examples
        Copy-Item -LiteralPath 'examples/supercharging-v8-roots.d4m', 'examples/supercharging-2t-roots-intercooler.d2t',
            'examples/turbo-l4-mapped.d4m' -Destination $examples
        @("# Dino2 $label", '', 'Extraé el ZIP completo y ejecutá Dino2.Desktop.exe.',
          'La aplicación incluye su runtime .NET y deriva su versión de los metadatos del ejecutable.') |
            Set-Content -LiteralPath (Join-Path $staging 'LEEME.md') -Encoding utf8
        if ((git rev-parse HEAD).Trim() -ne $commit -or (git status --porcelain)) { throw 'El repositorio cambió durante la publicación.' }
        @{ product = 'Dino2'; version = $version.ToString(); commit = $commit; configuration = 'Release'; rid = 'win-x64';
            runtime = '10.0.16'; selfContained = $true; cleanTree = $true } |
            ConvertTo-Json | Set-Content -LiteralPath (Join-Path $staging 'RELEASE.json') -Encoding utf8
        Get-ChildItem -LiteralPath $staging -Recurse -File | Sort-Object FullName | ForEach-Object {
            $prefix = $staging.TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
            if (!$_.FullName.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) { throw 'Unexpected staging path.' }
            $relative = $_.FullName.Substring($prefix.Length).Replace('\', '/')
            "$((Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash)  $relative"
        } | Set-Content -LiteralPath (Join-Path $staging 'SHA256SUMS.txt') -Encoding utf8
        $zipStream = [IO.File]::Open($temporaryArchive, [IO.FileMode]::CreateNew, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None)
        $zip = [IO.Compression.ZipArchive]::new($zipStream, [IO.Compression.ZipArchiveMode]::Create, $false)
        try {
            $fixedDate = [DateTimeOffset]::new(2000, 1, 1, 0, 0, 0, [TimeSpan]::Zero)
            $prefix = $staging.TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
            foreach ($file in (Get-ChildItem -LiteralPath $staging -Recurse -File | Sort-Object FullName)) {
                if (!$file.FullName.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) { throw 'Unexpected ZIP source path.' }
                $relative = $file.FullName.Substring($prefix.Length).Replace('\', '/')
                $entry = $zip.CreateEntry($relative, [IO.Compression.CompressionLevel]::Optimal)
                $entry.LastWriteTime = $fixedDate
                $inputStream = [IO.File]::OpenRead($file.FullName)
                $outputStream = $entry.Open()
                try { $inputStream.CopyTo($outputStream) } finally { $outputStream.Dispose(); $inputStream.Dispose() }
            }
        } finally { $zip.Dispose(); $zipStream.Dispose() }
        Move-Item -LiteralPath $temporaryArchive -Destination $archive
        $hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash
        "$hash  $archiveName" | Set-Content -LiteralPath "$archive.sha256" -Encoding ascii
        Write-Output "$archive | SHA-256 $hash | $version | commit $commit"
    } finally {
        if (Test-Path -LiteralPath $temporaryArchive) { Remove-Item -LiteralPath $temporaryArchive }
        if (Test-Path -LiteralPath $staging) {
            $resolved = (Resolve-Path -LiteralPath $staging).Path
            if ([IO.Path]::GetDirectoryName($resolved) -eq $destination -and [IO.Path]::GetFileName($resolved) -like 'staging-*') {
                Remove-Item -LiteralPath $resolved -Recurse -Force
            }
        }
    }
} finally { Pop-Location }
