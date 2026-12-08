$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$repo=(Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$dir=$PSScriptRoot
$base=Join-Path $dir '..\original\V4-mono-5T-jet-original.dino2'
$dotnet='E:\dino2\.tools\dotnet\dotnet.exe'
$dll=Join-Path $repo 'src\Dino2.Cli\bin\Release\net10.0\Dino2.Cli.dll'
$outcomes=@()
foreach($mm in @(40,50,60,70,80,100)){
    $p=Get-Content -LiteralPath $base -Raw | ConvertFrom-Json
    foreach($path in $p.project.current.independentTransfers.paths){$path.geometry.lengthM=$mm/1000.0}
    $tag="length-$mm`mm"
    $input=Join-Path $dir "$tag.dino2"; $csv=Join-Path $dir "$tag.csv"
    $trace=Join-Path $dir "$tag-trace.csv"; $pressure=Join-Path $dir "$tag-pressure.csv"
    $log=Join-Path $dir "$tag.log"
    $p | ConvertTo-Json -Depth 80 | Set-Content -LiteralPath $input -Encoding utf8
    & $dotnet $dll --2t $input $csv $trace $pressure *> $log
    $outcomes += [pscustomobject]@{case=$tag;exit_code=$LASTEXITCODE;csv=(Test-Path $csv)}
}
$outcomes | Export-Csv (Join-Path $dir 'length-sweep-status.csv') -NoTypeInformation -Encoding utf8
