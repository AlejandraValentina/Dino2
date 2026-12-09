param(
    [Parameter(Mandatory = $true)]
    [string[]] $Variant,
    [string] $Root = (Resolve-Path (Join-Path $PSScriptRoot "..\..\..")).Path,
    [string] $ConfigDir,
    [string] $OutDir
)

$ErrorActionPreference = "Stop"
$dotnet = "E:\dino2\.tools\dotnet\dotnet.exe"
$cli = Join-Path $Root "src\Dino2.Cli\bin\Release\net10.0\Dino2.Cli.dll"
if (-not $ConfigDir) { $ConfigDir = Join-Path $Root "evidence\v4-2t-stage14-evaluacion\e0-refinement\configs" }
if (-not $OutDir) { $OutDir = Join-Path $Root "evidence\v4-2t-stage14-evaluacion\e0-refinement\runs" }
$configDir = $ConfigDir
$outDir = $OutDir
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

foreach ($name in $Variant) {
    $config = Join-Path $configDir "L40mm-15000rpm-$name.dino2"
    $prefix = Join-Path $outDir "L40mm-15000rpm-$name"
    $log = "$prefix.log"
    $sw = [Diagnostics.Stopwatch]::StartNew()
    & $dotnet $cli --2t $config "$prefix-curve.csv" "$prefix-trace.csv" "$prefix-pressure.csv" 2>&1 |
        Tee-Object -FilePath $log
    $code = $LASTEXITCODE
    $sw.Stop()
    $status = if ($code -eq 0) { "ok" } else { "exit_$code" }
    Add-Content -Path "$prefix-status.txt" -Value ("variant={0}`nexit={1}`nelapsed_ms={2}`n" -f $name, $code, $sw.ElapsedMilliseconds)
    Write-Output ("VARIANT_RESULT variant={0} exit={1} elapsed_ms={2}" -f $name, $code, $sw.ElapsedMilliseconds)
}
