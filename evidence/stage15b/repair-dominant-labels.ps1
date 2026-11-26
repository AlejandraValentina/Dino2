param(
    [Parameter(Mandatory = $true)][string]$EvidenceDirectory,
    [switch]$VerifyOnly
)

$ErrorActionPreference = 'Stop'
$utf8 = [System.Text.UTF8Encoding]::new($false)
$files = Get-ChildItem -LiteralPath $EvidenceDirectory -Filter 'dynamic-history-*.csv' -File
if ($files.Count -eq 0) { throw "No dynamic-history CSV files found in $EvidenceDirectory" }
$pattern = 'escape · celda (\d+) ·'
foreach ($file in $files) {
    $raw = [System.IO.File]::ReadAllText($file.FullName)
    $remaining = [System.Collections.Generic.List[int]]::new()
    $fixed = [regex]::Replace($raw, $pattern, {
        param($match)
        $cell = [int]$match.Groups[1].Value
        if ($cell -le 32) { return $match.Value }
        if ($cell -le 44) { return 'transfer rama 1 · celda ' + ($cell - 32) + ' ·' }
        if ($cell -le 64) { return 'transfer rama 2 · celda ' + ($cell - 44) + ' ·' }
        $remaining.Add($cell)
        return $match.Value
    })
    if ($remaining.Count -gt 0) { throw "Unmapped legacy duct cell index in $($file.Name): $($remaining -join ', ')" }
    if ($VerifyOnly) {
        if ($fixed -cne $raw) { throw "Legacy labels remain in $($file.Name)" }
    } elseif ($fixed -cne $raw) {
        [System.IO.File]::WriteAllText($file.FullName, $fixed, $utf8)
        Write-Output "Relabeled $($file.Name)"
    }
}
Write-Output "Verified $($files.Count) histories; numerical columns are untouched because the transformation only matches the dominant-label phrase."
