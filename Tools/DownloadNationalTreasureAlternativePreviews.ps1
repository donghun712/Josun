param([int]$Limit=353)
$ErrorActionPreference='Stop'
$taskRoot=Split-Path $PSScriptRoot -Parent
$report=Get-Content -Raw (Join-Path $taskRoot 'Reports/NationalTreasureAlternativePhotoSources_v1.json') | ConvertFrom-Json
$entries=@()
foreach($item in @($report.entries | Where-Object status -eq 'licensed_alternative_candidates' | Select-Object -First $Limit)) {
 $candidate=@($item.candidates | Where-Object {$_.identityVerifiedByHeritageId -and $_.licenseCode -in @('A','E')} | Sort-Object score -Descending)[0]
 if(!$candidate){continue}
 if(([Uri]$candidate.url).Host -ne 'devin.aks.ac.kr'){throw 'Unexpected source host'}
 $relative='SourceArt/NationalTreasures_v1/'+$item.id+'_aks_'+$candidate.mediaId+'.jpg'
 $file=Join-Path $taskRoot $relative
 try {
  if(!(Test-Path -LiteralPath $file)){Invoke-WebRequest -Uri $candidate.url -OutFile $file -TimeoutSec 35}
  $bytes=[IO.File]::ReadAllBytes($file)
  $webp=$bytes.Length -ge 12 -and [Text.Encoding]::ASCII.GetString($bytes,0,4) -eq 'RIFF' -and [Text.Encoding]::ASCII.GetString($bytes,8,4) -eq 'WEBP'
  if($bytes.Length -lt 512 -or !(($bytes[0] -eq 255 -and $bytes[1] -eq 216) -or ($bytes[0] -eq 137 -and $bytes[1] -eq 80) -or $webp)){throw 'Invalid image bytes'}
  if($webp){$relative=[IO.Path]::ChangeExtension($relative,'.webp');$webpFile=Join-Path $taskRoot $relative;if(!(Test-Path -LiteralPath $webpFile)){Copy-Item -LiteralPath $file -Destination $webpFile}}
  $entries += [ordered]@{id=$item.id;name=$item.officialName;ref=(Join-Path $taskRoot $relative);mediaId=$candidate.mediaId;description=$candidate.description;sourcePage=$candidate.sourcePage;licenseCode=$candidate.licenseCode;copyrightHolder=$candidate.copyrightHolder;status='awaiting_visual_source_review'}
 }catch{Write-Warning ($item.id+': '+$_.Exception.Message)}
}
[IO.File]::WriteAllText((Join-Path $taskRoot 'Reports/NationalTreasureAlternativePreviewQueue.json'),(@{schemaVersion=1;entries=$entries}|ConvertTo-Json -Depth 8))
Write-Output ('Downloaded candidates: '+$entries.Count)
