param([Parameter(Mandatory)][string]$Archive)
$ErrorActionPreference = 'Stop'
$zip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Archive).Path)
try {
    $entry = $zip.GetEntry('SHA256SUMS.txt')
    if ($null -eq $entry) { throw 'Falta el manifiesto SHA-256.' }
    $reader = [IO.StreamReader]::new($entry.Open())
    try { $manifest = $reader.ReadToEnd() -split "\r?\n" }
    finally { $reader.Dispose() }
    $entries = $zip.Entries | Where-Object { $_.Name -ne '' -and $_.Name -ne 'SHA256SUMS.txt' }
    $checked = 0
    foreach ($line in $manifest) {
        if ($line -eq '') { continue }
        if ($line -notmatch '^([0-9a-f]{64})  (.+)$') { throw "Línea inválida: $line" }
        $expected = $Matches[1]
        $file = $zip.GetEntry($Matches[2].Replace('\', '/'))
        if ($null -eq $file) { throw "Falta $($Matches[2])." }
        $content = $file.Open()
        try {
            $actual = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($content))
            if ($actual -ne $expected) { throw "Huella distinta para $($file.FullName)." }
        }
        finally { $content.Dispose() }
        $checked++
    }
    if ($checked -ne @($entries).Count) { throw 'Hay entradas sin verificar.' }
    Write-Output "PASS ZIP íntegro: $checked archivos."
    Get-FileHash -LiteralPath $Archive -Algorithm SHA256 | Select-Object Hash,Path
}
finally { $zip.Dispose() }
