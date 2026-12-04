param(
    [string]$Sdk = 'dotnet',
    [switch]$SkipRegression
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
Push-Location $root
try {
    $auditOutput = Join-Path $root 'evidence/auditoria-cientifica-10'
    $auditBuild = Join-Path $root 'artifacts/auditoria-cientifica-build'
    $auditSdk = (Get-Command $Sdk -CommandType Application).Source
    New-Item -ItemType Directory -Force $auditOutput | Out-Null

    & $auditSdk build tools/ScientificAudit/Audit.csproj -c Release --artifacts-path $auditBuild *> (Join-Path $auditOutput 'bench-build.log')
    if ($LASTEXITCODE) { throw 'Compilación del arnés fallida. Consultar bench-build.log.' }

    $auditDll = Get-ChildItem (Join-Path $auditBuild 'bin/Audit') -Recurse -Filter Dino2.FourStroke.Tests.dll |
        Select-Object -First 1 -ExpandProperty FullName
    foreach ($mode in 'bench', '4t', '2t', 'multi', 'history') {
        & $auditSdk $auditDll $mode $auditOutput *> (Join-Path $auditOutput "$mode.log")
        if ($LASTEXITCODE) { throw "Error del arnés en $mode. Consultar $mode.log." }
    }

    $regressionExit = 0
    if (!$SkipRegression) {
        $previousPath = $env:PATH
        try {
            $env:PATH = "$(Split-Path -Parent $auditSdk)$([IO.Path]::PathSeparator)$previousPath"
            & pwsh -NoProfile -File scripts/verify.ps1 *> (Join-Path $auditOutput 'regresion.log')
            $regressionExit = $LASTEXITCODE
        }
        finally { $env:PATH = $previousPath }
    }

    & python tools/ScientificAudit/analyze.py
    if ($LASTEXITCODE -or $regressionExit) { exit 1 }
}
finally { Pop-Location }
