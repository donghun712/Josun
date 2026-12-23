param([int]$PerItem=2)
$ErrorActionPreference='Stop'
$taskRoot=Split-Path $PSScriptRoot -Parent
$manifest=Get-Content -Raw (Join-Path $taskRoot 'Assets/_Project/Resources/Collectibles/NationalTreasureArtManifest.json') | ConvertFrom-Json
$active=@((Get-Content -Raw (Join-Path $taskRoot 'Reports/NationalTreasureAlternativePreviewQueue.json')|ConvertFrom-Json).entries.id)+@('heritage.1113700400000','heritage.1113200480000','heritage.1113603040000','heritage.1113803050000')
$entries=@()
foreach($item in $manifest.entries | Where-Object {$_.status -eq 'awaiting_reference_review' -and $_.id -notin $active}) {
 $record=Get-Content -Raw (Join-Path $taskRoot ('SourceArt/NationalTreasures_v1/'+$item.id+'.json')) | ConvertFrom-Json
 if($record.selected.provider -eq '한국학중앙연구원 한국민족문화대백과사전'){continue}
 $ranked=@($record.candidates | Where-Object {$_.licenseCode -in @('A','E','A/F','E/F')} | ForEach-Object {
  $score=0
  if($_.description -match '전경|전면|정면|전체|전신'){$score+=40}
  if($_.description -match '부분|공포|상부|하부|기단부|탑신|상륜|확대|내부|보호각|비각|현판|손모습|전시|자료출처|천장|파손|후면|뒷면'){$score-=80}
  if($_.url -eq $record.selected.url){$score-=5}
  $_ | Add-Member qaScore $score -Force -PassThru
 } | Sort-Object qaScore -Descending | Select-Object -First $PerItem)
 foreach($candidate in $ranked) {
  if(([Uri]$candidate.url).Host -ne 'www.khs.go.kr'){throw 'Unexpected source host'}
  $basename=[IO.Path]::GetFileNameWithoutExtension(([Uri]$candidate.url).AbsolutePath)
  $relative='SourceArt/NationalTreasures_v1/'+$item.id+'_reference_'+$basename+'.jpg'
  $file=Join-Path $taskRoot $relative
  try {
   if(!(Test-Path -LiteralPath $file)){Invoke-WebRequest -Uri $candidate.url -OutFile $file -TimeoutSec 30}
   $entries += [ordered]@{id=$item.id;name=$item.officialName;ref=(Join-Path $taskRoot $relative);url=$candidate.url;relative=$relative;description=$candidate.description;licenseCode=$candidate.licenseCode;status='awaiting_visual_source_review'}
  }catch{Write-Warning ($item.id+': '+$_.Exception.Message)}
 }
}
[IO.File]::WriteAllText((Join-Path $taskRoot 'Reports/NationalTreasureRemainingPreviewQueue.json'),(@{schemaVersion=1;entries=$entries}|ConvertTo-Json -Depth 8))
Write-Output ('Remaining reference candidates: '+$entries.Count)
