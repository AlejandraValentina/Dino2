param(
    [Parameter(Mandatory)][string]$Archive,
    [Parameter(Mandatory)][string]$ExpectedSha256,
    [Parameter(Mandatory)][string]$Destination
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = [IO.Path]::GetFullPath($Destination)
if (Test-Path -LiteralPath $root) { throw "Output already exists: $root" }
$zip = (Resolve-Path -LiteralPath $Archive).Path
$hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash
if ($hash -ne $ExpectedSha256) { throw 'Portable SHA-256 mismatch.' }
$package = Join-Path $root 'extracted'
$logs = Join-Path $root 'checks'
Expand-Archive -LiteralPath $zip -DestinationPath $package
New-Item -ItemType Directory -Path $logs | Out-Null
$entries = Get-Content -LiteralPath "$package/SHA256SUMS.txt"
foreach ($entry in $entries) {
    $expected,$relative = $entry -split '  ',2
    if ((Get-FileHash -LiteralPath (Join-Path $package $relative)).Hash -ne $expected) {
        throw "Manifest mismatch: $relative"
    }
}
if ($entries.Count + 1 -ne (Get-ChildItem -LiteralPath $package -Recurse -File | Measure-Object).Count) {
    throw 'Unexpected files in extraction.'
}
"ZIP=$hash; ManifestEntries=$($entries.Count)" | Set-Content -LiteralPath "$logs/integrity.log"

$cli = "$package/Cli/Dino2.Cli.exe"
$operations = @('physical-4t-friction','physical-multi-4t-adapter','physical-2t-adapter','physical-multi-2t-adapter')
foreach ($name in $operations) {
    & $cli --generate-physical-synthetic "$package/examples/$name-design.json" "$logs/$name-campaign.json" "$logs/$name-truth.json" *> "$logs/$name.log"
    if ($LASTEXITCODE -ne 0) { throw "Generation failed: $name" }
    & $cli --calibrate-physical "$logs/$name-campaign.json" "$logs/$name-result.json" *>> "$logs/$name.log"
    if ($LASTEXITCODE -notin @(0,3)) { throw "Fit failed: $name" }
    & $cli --refine-physical "$logs/$name-campaign.json" "$logs/$name-refinement.json" "$logs/$name-result.json" *> "$logs/$name-refinement.log"
    if ($LASTEXITCODE -ne 0) { throw "Refinement failed: $name" }
}
& $cli --calibrate-cd-map "$package/examples/cd-map-directional-synthetic-request.json" "$logs/cd-fit.json" *> "$logs/cd.log"
if ($LASTEXITCODE -ne 0) { throw 'Cd bank failed.' }
& $cli --install-cd-map "$logs/cd-fit.json" "$package/examples/2t-125cc.json" "$logs/cd-installed.json" aggregate-transfer-0d transfer forward *>> "$logs/cd.log"
if ($LASTEXITCODE -ne 0) { throw 'Cd installation failed.' }
& $cli --calibrate-acoustic "$package/examples/acoustic-eindhoven-digitized.csv" "$logs/eindhoven.json" *> "$logs/eindhoven.log"
if ($LASTEXITCODE -ne 0) { throw 'Eindhoven failed.' }
& python (Join-Path $PSScriptRoot 'verify-stage16-continuation.py') $cli "$package/examples/physical-4t-friction-campaign.json" "$logs/continuation" *> "$logs/continuation.log"
if ($LASTEXITCODE -ne 0) { throw 'Abrupt continuation failed.' }
& (Join-Path $PSScriptRoot 'audit-desktop.ps1') -Application "$package/Dino2.Desktop.exe" -Destination "$logs/desktop" *> "$logs/desktop.log"
& (Join-Path $PSScriptRoot 'smoke-publish.ps1') -Application "$package/Dino2.Desktop.exe" -KeepDefaultModel *> "$logs/desktop-published-smoke.log"
if ($LASTEXITCODE -ne 0) { throw 'Published Desktop Otto/4T smoke failed.' }
& (Join-Path $PSScriptRoot 'smoke-stage16-calibration.ps1') -Application "$package/Dino2.Desktop.exe" -CdFit "$logs/cd-fit.json" -Destination "$logs/desktop-calibration" *> "$logs/desktop-calibration.log"
'STAGE16_PORTABLE=PASS' | Set-Content -LiteralPath "$logs/status.txt"
