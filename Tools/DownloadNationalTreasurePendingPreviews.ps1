param([int]$PerItem=2,[string[]]$Ids=@(),[string]$Queue='Reports/NationalTreasurePendingPreviewQueue_2026-10-08.json')
$ErrorActionPreference='Stop'
$taskRoot=Split-Path $PSScriptRoot -Parent
$progress=Get-Content -Raw (Join-Path $taskRoot 'Reports/NationalTreasureArtProgress_v1.json') | ConvertFrom-Json
$report=Get-Content -Raw (Join-Path $taskRoot 'Reports/NationalTreasureAlternativePhotoSources_v1.json') | ConvertFrom-Json
$pending=@($progress.entries | Where-Object status -ne 'reviewed' | ForEach-Object id)
$entries=@()
foreach($item in @($report.entries | Where-Object { $_.id -in $pending -and $_.status -eq 'licensed_alternative_candidates' -and ($Ids.Count -eq 0 -or $_.id -in $Ids) })) {
 $normalizedName=$item.officialName -replace '\s',''
 $candidates=@($item.candidates | Where-Object {$_.identityVerifiedByHeritageId -and $_.licenseCode -in @('A','E')} | Group-Object mediaId | ForEach-Object {$_.Group[0]} | Sort-Object @{Expression={if(($_.description -replace '\s','') -eq $normalizedName){100}else{0}};Descending=$true}, @{Expression='score';Descending=$true} | Select-Object -First $PerItem)
 foreach($candidate in $candidates) {
  if(([Uri]$candidate.url).Host -ne 'devin.aks.ac.kr'){throw 'Unexpected source host'}
  $relative='SourceArt/NationalTreasures_v1/'+$item.id+'_aks_'+$candidate.mediaId+'.jpg'
  $file=Join-Path $taskRoot $relative
  try {
   if(!(Test-Path -LiteralPath $file)){Invoke-WebRequest -Uri $candidate.url -OutFile $file -TimeoutSec 25}
   $bytes=[IO.File]::ReadAllBytes($file)
   $webp=$bytes.Length -ge 12 -and [Text.Encoding]::ASCII.GetString($bytes,0,4) -eq 'RIFF' -and [Text.Encoding]::ASCII.GetString($bytes,8,4) -eq 'WEBP'
   if($bytes.Length -lt 512 -or !(($bytes[0] -eq 255 -and $bytes[1] -eq 216) -or ($bytes[0] -eq 137 -and $bytes[1] -eq 80) -or $webp)){throw 'Invalid reference image'}
   if($webp){$relative=[IO.Path]::ChangeExtension($relative,'.webp');$webpFile=Join-Path $taskRoot $relative;if(!(Test-Path -LiteralPath $webpFile)){Copy-Item -LiteralPath $file -Destination $webpFile}}
   $entries += [ordered]@{id=$item.id;name=$item.officialName;ref=(Join-Path $taskRoot $relative);relative=$relative;mediaId=$candidate.mediaId;description=$candidate.description;sourcePage=$candidate.sourcePage;licenseCode=$candidate.licenseCode;copyrightHolder=$candidate.copyrightHolder;status='awaiting_visual_source_review'}
  }catch{Write-Warning ($item.id+': '+$_.Exception.Message)}
 }
 Write-Output ($item.id+': preview candidates checked')
}
[IO.File]::WriteAllText((Join-Path $taskRoot $Queue),(@{schemaVersion=1;entries=$entries}|ConvertTo-Json -Depth 8))
Write-Output ('Downloaded candidates: '+$entries.Count)
