param([Parameter(Mandatory=$true)][string]$ArchivePath, [Parameter(Mandatory=$true)][string]$ExpectedCommit)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
Add-Type -AssemblyName System.IO.Compression.FileSystem
if ($ExpectedCommit -notmatch '^[a-fA-F0-9]{40}$') { throw 'Invalid commit.' }
$archive=(Resolve-Path -LiteralPath $ArchivePath).Path
$hash=(Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash
$record=(Get-Content -Raw -LiteralPath "$archive.sha256").Trim()
if ($record -notmatch '^([0-9a-fA-F]{64})  (.+)$' -or $Matches[1] -ne $hash -or $Matches[2] -cne [IO.Path]::GetFileName($archive)) { throw 'ZIP SHA256 mismatch.' }
$target=Join-Path ([IO.Path]::GetDirectoryName($archive)) ('verify-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $target | Out-Null
try {
 $seen=New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
 $zip=[IO.Compression.ZipFile]::OpenRead($archive)
 try {
  foreach($entry in $zip.Entries){
   $name=$entry.FullName.Replace('\','/')
   if($name -match '(^/|:|(^|/)\.\.?(/|$))' -or !$seen.Add($name.TrimEnd('/'))){throw "Invalid or duplicate ZIP entry: $name"}
   $dest=[IO.Path]::GetFullPath((Join-Path $target $name))
   if(!$dest.StartsWith($target+'\',[StringComparison]::OrdinalIgnoreCase)){throw "ZIP entry outside destination: $name"}
   if($name.EndsWith('/')){New-Item -ItemType Directory -Force -Path $dest|Out-Null;continue}
   New-Item -ItemType Directory -Force -Path ([IO.Path]::GetDirectoryName($dest))|Out-Null
   [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$dest,$false)
  }
 } finally {$zip.Dispose()}
 $manifest=Join-Path $target 'SHA256SUMS.txt'
 $expected=New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
 foreach($line in Get-Content -LiteralPath $manifest){
  if($line -notmatch '^([0-9a-fA-F]{64})  (.+)$'){throw 'Invalid manifest line.'}
  $h=$Matches[1];$name=$Matches[2]
  if($name -match '(^/|\\|:|(^|/)\.\.?(/|$))' -or $name -ieq 'SHA256SUMS.txt' -or !$expected.Add($name)){throw "Invalid manifest path: $name"}
  $f=[IO.Path]::GetFullPath((Join-Path $target $name))
  if(!$f.StartsWith($target+'\',[StringComparison]::OrdinalIgnoreCase) -or !(Test-Path -LiteralPath $f -PathType Leaf) -or (Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash -ne $h){throw "Manifest hash mismatch: $name"}
 }
 $actual=@(Get-ChildItem -LiteralPath $target -Recurse -File | ForEach-Object {$_.FullName.Substring($target.Length+1).Replace('\','/')} | Where-Object {$_ -ine 'SHA256SUMS.txt'})
 if($actual.Count -ne $expected.Count){throw 'Manifest file count mismatch.'}
 foreach($name in $actual){if(!$expected.Contains($name)){throw "Unlisted file: $name"}}
 $release=Get-Content -Raw -LiteralPath (Join-Path $target 'RELEASE.json')|ConvertFrom-Json
 if($release.product -ne 'Dino2' -or $release.version -notin @('1.7.1','1.7.1.0') -or $release.commit -ne $ExpectedCommit -or $release.configuration -ne 'Release' -or $release.rid -ne 'win-x64' -or $release.runtime -ne '10.0.16' -or $release.selfContained -ne $true -or $release.cleanTree -ne $true){throw 'Release metadata mismatch.'}
 foreach($name in @('Dino2.Desktop.exe','coreclr.dll','PresentationFramework.dll')){if(!$expected.Contains($name)){throw "Missing runtime entry: $name"}}
 $v=[Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $target 'Dino2.Desktop.exe'))
 if($v.FileVersion -ne '1.7.1.0' -or !$v.ProductVersion.StartsWith('1.7.1')){throw 'Executable version mismatch.'}
 [pscustomobject]@{ok=$true;archive=$archive;sha256=$hash;commit=$release.commit;version=$release.version;files=$actual.Count;cleanExtraction=$true}|ConvertTo-Json
} finally {
 if((Test-Path -LiteralPath $target) -and [IO.Path]::GetFileName($target) -like 'verify-*'){Remove-Item -LiteralPath $target -Recurse -Force}
}
