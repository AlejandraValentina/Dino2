param(
    [string]$Destination = 'artifacts/win-x64-stage16-final-r2',
    [string]$Archive = 'artifacts/Dino2-stage16-final-r2-win-x64.zip'
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$repoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $repoRoot
try {
    $dotnetExe = if (Test-Path -LiteralPath '.tools/dotnet/dotnet.exe') { Join-Path $repoRoot '.tools/dotnet/dotnet.exe' } else { 'dotnet' }
    & $dotnetExe publish src/Dino2.Desktop -c Release -r win-x64 --self-contained true -o $Destination -p:DebugType=None -p:DebugSymbols=false
    if ($LASTEXITCODE -ne 0) { throw 'Publish failed' }
    $cliDestination = Join-Path $Destination 'Cli'
    & $dotnetExe publish src/Dino2.Cli -c Release -r win-x64 --self-contained true -o $cliDestination -p:DebugType=None -p:DebugSymbols=false
    if ($LASTEXITCODE -ne 0) { throw 'CLI publish failed' }
    $examples = Join-Path $Destination 'examples'
    $docs = Join-Path $Destination 'docs'
    New-Item -ItemType Directory -Force $examples, $docs | Out-Null
    Copy-Item -Path examples/*.json -Destination $examples
    Copy-Item -Path examples/*.csv -Destination $examples
    Copy-Item -LiteralPath README.md -Destination (Join-Path $Destination 'README.md')
    Copy-Item -LiteralPath LICENSE -Destination (Join-Path $Destination 'LICENSE')
    Copy-Item -LiteralPath THIRD-PARTY-NOTICES.md -Destination (Join-Path $Destination 'THIRD-PARTY-NOTICES.md')
    Copy-Item -Path docs/*.md -Destination $docs
    if (Test-Path -LiteralPath docs/figures) {
        $figures = Join-Path $docs 'figures'
        New-Item -ItemType Directory -Force $figures | Out-Null
        Copy-Item -Path docs/figures/* -Destination $figures
    }
    $evidence = Join-Path $Destination 'evidence'
    New-Item -ItemType Directory -Force $evidence | Out-Null
    foreach ($folder in @('real-engines', 'consolidacion', 'ux-phase2', 'ux-r4', 'experimental-validation-13')) {
        Copy-Item -LiteralPath (Join-Path 'evidence' $folder) -Destination $evidence -Recurse -Force
    }
    $root = (Resolve-Path -LiteralPath $Destination).Path
    $manifestPath = Join-Path $root 'SHA256SUMS.txt'
    $manifest = Get-ChildItem -LiteralPath $root -Recurse -File | Where-Object { $_.FullName -ne $manifestPath } |
        Sort-Object FullName | ForEach-Object {
            $relative = [IO.Path]::GetRelativePath($root, $_.FullName).Replace('\', '/')
            "$(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256 | Select-Object -ExpandProperty Hash)  $relative"
        }
    Set-Content -LiteralPath $manifestPath -Value $manifest -Encoding utf8
    Compress-Archive -Path (Join-Path $Destination '*') -DestinationPath $Archive -Force
    Write-Output "Distribucion: $Archive. Ejecutar Dino2.Desktop.exe o Cli/Dino2.Cli.exe tras extraer el ZIP."
}
finally { Pop-Location }
