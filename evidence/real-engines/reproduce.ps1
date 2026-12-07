param(
    [Parameter(Mandatory)][string]$Cli,
    [string]$Output = 'artifacts/real-engine-reproduction',
    [string]$ReferenceCli
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$Cli = (Resolve-Path -LiteralPath $Cli).Path
if ($ReferenceCli) { $ReferenceCli = (Resolve-Path -LiteralPath $ReferenceCli).Path }
New-Item -ItemType Directory -Path $Output -Force | Out-Null
$Output = (Resolve-Path -LiteralPath $Output).Path

function Run-Engine([string]$File, [string]$Runner, [string]$Prefix) {
    $stem = $Prefix + [IO.Path]::GetFileNameWithoutExtension($File)
    $mode = if ($stem -like '*LJ465Q*') { '--multi' } else { '--2t' }
    $timer = [Diagnostics.Stopwatch]::StartNew()
    $root = Join-Path $Output $stem
    & $Runner $mode $File "$root.csv" "$root-trace.csv" > "$root.out" 2> "$root.err"
    [pscustomobject]@{
        case = $stem
        exit = $LASTEXITCODE
        elapsed_seconds = [math]::Round($timer.Elapsed.TotalSeconds, 3)
    }
}

$results = @(
    if ($ReferenceCli) {
        Get-ChildItem (Join-Path $PSScriptRoot 'original') -Filter *.json | ForEach-Object {
            Run-Engine $_.FullName $ReferenceCli 'base-'
        }
    }
    Get-ChildItem (Join-Path $PSScriptRoot 'configurations') -Filter *.json | ForEach-Object {
        Run-Engine $_.FullName $Cli ''
    }
)
$results | Export-Csv (Join-Path $Output 'execution.csv') -NoTypeInformation -Encoding utf8
$results | Format-Table -AutoSize
