param([string]$PortablePath)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$repository = Split-Path -Parent $PSScriptRoot
Push-Location $repository
try {
    [xml]$props = Get-Content -Raw -LiteralPath 'Directory.Build.props'
    $configured = [version]($props.Project.PropertyGroup.VersionPrefix + '.0')
    $productLabel = "Dino2 $($configured.Major).$($configured.Minor)"
    $assemblyPath = Join-Path $repository 'src/Dino2.Desktop/bin/Release/net10.0-windows/Dino2.Desktop.exe'
    if (!(Test-Path -LiteralPath $assemblyPath)) { throw 'No se encontró el ejecutable Release; compilá antes de verificar versiones.' }
    $exeVersion = [Diagnostics.FileVersionInfo]::GetVersionInfo($assemblyPath)
    if ($exeVersion.FileVersion -ne $configured.ToString()) { throw "FileVersion del ejecutable $($exeVersion.FileVersion) != configuración $configured." }
    if (!$exeVersion.ProductVersion.StartsWith($configured.ToString(), [StringComparison]::Ordinal)) {
        throw "ProductVersion del ejecutable ($($exeVersion.ProductVersion)) no coincide con $configured."
    }
    $shellXaml = Get-Content -Raw -LiteralPath 'src/Dino2.Desktop/ShellWindow.xaml'
    $shellCode = Get-Content -Raw -LiteralPath 'src/Dino2.Desktop/ShellWindow.xaml.cs'
    $versionSource = Get-Content -Raw -LiteralPath 'src/Dino2.Desktop/ProductVersion.cs'
    if ($shellXaml -match 'Dino2\s+1\.\d' -or $shellCode -match 'Dino2\s+1\.\d') {
        throw 'Quedó un texto de versión fijo en la shell Desktop.'
    }
    if ($versionSource -notmatch 'GetEntryAssembly' -or $versionSource -notmatch 'SidebarLabel') {
        throw 'Desktop dejó de derivar la versión de los metadatos del ensamblado.'
    }
    if ($productLabel -ne "Dino2 $($exeVersion.FileVersion.Split('.')[0]).$($exeVersion.FileVersion.Split('.')[1])") {
        throw "Etiqueta Desktop $productLabel no coincide con el ejecutable."
    }
    if ($PortablePath) {
        $archive = (Resolve-Path -LiteralPath $PortablePath).Path
        $expectedName = "Dino2-$($configured.Major).$($configured.Minor)-win-x64.zip"
        if ([IO.Path]::GetFileName($archive) -ne $expectedName) { throw "Nombre portable inesperado; se esperaba $expectedName." }
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $zip = [IO.Compression.ZipFile]::OpenRead($archive)
        try {
            $entry = $zip.GetEntry('RELEASE.json')
            if (!$entry) { throw 'Falta RELEASE.json dentro del portable.' }
            $reader = [IO.StreamReader]::new($entry.Open())
            try { $release = $reader.ReadToEnd() | ConvertFrom-Json } finally { $reader.Dispose() }
            if ([version]$release.version -ne $configured) { throw "RELEASE.json $($release.version) != $configured." }
            $exeEntry = $zip.GetEntry('Dino2.Desktop.exe')
            if (!$exeEntry) { throw 'Falta Dino2.Desktop.exe dentro del portable.' }
            $tempExe = Join-Path ([IO.Path]::GetTempPath()) (([guid]::NewGuid().ToString('N')) + '.exe')
            try {
                $zipInputStream = $exeEntry.Open()
                $portableExeStream = [IO.File]::Create($tempExe)
                try { $zipInputStream.CopyTo($portableExeStream) } finally { $portableExeStream.Dispose(); $zipInputStream.Dispose() }
                $portableVersion = [Diagnostics.FileVersionInfo]::GetVersionInfo($tempExe)
                if ($portableVersion.FileVersion -ne $configured.ToString() -or
                    !$portableVersion.ProductVersion.StartsWith($configured.ToString(), [StringComparison]::Ordinal)) {
                    throw "Portable executable version $($portableVersion.ProductVersion) != $configured."
                }
                if ($release.commit -and !$portableVersion.ProductVersion.Contains($release.commit)) {
                    throw 'El commit de RELEASE.json no coincide con InformationalVersion del ejecutable portable.'
                }
            } finally { if (Test-Path -LiteralPath $tempExe) { Remove-Item -LiteralPath $tempExe -Force } }
        } finally { $zip.Dispose() }
    }
    Write-Output "PASS version-consistency configured=$configured executable=$($exeVersion.FileVersion) desktop=$productLabel"
} finally { Pop-Location }
