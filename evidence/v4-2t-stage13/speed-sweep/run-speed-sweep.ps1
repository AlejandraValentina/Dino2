$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$repo=(Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$dir=$PSScriptRoot
$base=Join-Path $dir '..\original\V4-mono-5T-jet-original.dino2'
$dotnet='E:\dino2\.tools\dotnet\dotnet.exe'
$dll=Join-Path $repo 'src\Dino2.Cli\bin\Release\net10.0\Dino2.Cli.dll'
$outcomes=@()
foreach($mm in @(40,100)){
 foreach($rpm in @(10000,11000,12000,13000,14000,15000)){
    $p=Get-Content -LiteralPath $base -Raw | ConvertFrom-Json
    foreach($path in $p.project.current.independentTransfers.paths){$path.geometry.lengthM=$mm/1000.0}
    $p.project.current.speeds.start=$rpm; $p.project.current.speeds.end=$rpm; $p.project.current.speeds.step=1000
    $tag="L${mm}mm-$rpm`rpm"
    $input=Join-Path $dir "$tag.dino2"; $csv=Join-Path $dir "$tag.csv"
    $trace=Join-Path $dir "$tag-trace.csv"; $pressure=Join-Path $dir "$tag-pressure.csv"
    $log=Join-Path $dir "$tag.log"
    $p | ConvertTo-Json -Depth 80 | Set-Content -LiteralPath $input -Encoding utf8
    & $dotnet $dll --2t $input $csv $trace $pressure *> $log
    $outcomes += [pscustomobject]@{case=$tag;length_mm=$mm;rpm=$rpm;exit_code=$LASTEXITCODE;csv=(Test-Path $csv)}
 }
}
$outcomes | Export-Csv (Join-Path $dir 'speed-sweep-status.csv') -NoTypeInformation -Encoding utf8
