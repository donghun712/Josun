param()
$ErrorActionPreference='Stop'
$taskRoot=Split-Path $PSScriptRoot -Parent
$pending=(Get-Content (Join-Path $taskRoot 'Reports/NationalTreasureArtPending_v1.json') -Raw|ConvertFrom-Json).entries
if(@($pending).Count -eq 0){throw 'There are no remaining image slots; retain the existing condition-check report.'}
$catalog=(Get-Content (Join-Path $taskRoot 'Assets/_Project/Resources/Collectibles/NationalTreasureCatalog.json') -Raw|ConvertFrom-Json).entries
$alternatives=(Get-Content (Join-Path $taskRoot 'Reports/NationalTreasureAlternativePhotoSources_v1.json') -Raw|ConvertFrom-Json).entries
$rows=@(foreach($row in $pending){
 $entry=$catalog|Where-Object id -eq $row.id
 $cached=Get-Content (Join-Path $taskRoot ('SourceArt/NationalTreasures_v1/'+$row.id+'.json')) -Raw|ConvertFrom-Json
 $alt=$alternatives|Where-Object id -eq $row.id
 $detailUrl='https://www.khs.go.kr/cha/SearchKindOpenapiDt.do?ccbaKdcd=11&ccbaAsno='+$entry.designationCode+'&ccbaCtcd='+$entry.regionCode
 $record=[ordered]@{id=$row.id;officialName=$entry.officialName;sourcePage=$entry.sourceUrl;detailApi=$detailUrl;photoApi=$cached.apiUrl;checkedAt=[DateTimeOffset]::Now.ToString('o');officialPhotoCodes=@();alternativePages=@($alt.candidates.sourcePage|Select-Object -Unique);previousReason=$row.reason;factualDescription='';networkError='';decision='independent-feature-based-substitute';restrictedPhotosUsed=$false;userAuthorizedSubstitute=$true}
 try{
  [xml]$detail=(Invoke-WebRequest -Uri $detailUrl -TimeoutSec 30).Content
  if($detail.result.item.ccbaMnm1.InnerText.Trim() -ne $entry.officialName.Trim()){throw 'Official identity mismatch'}
  $record.factualDescription=$detail.result.item.content.InnerText
  [xml]$photos=(Invoke-WebRequest -Uri $cached.apiUrl -TimeoutSec 30).Content
  $record.officialPhotoCodes=@($photos.SelectNodes('/result/item/imageUrl')|ForEach-Object {$_.PreviousSibling.InnerText.Trim()}|Select-Object -Unique)
 } catch {$record.networkError=$_.Exception.Message;$record.officialPhotoCodes=@($cached.candidates.licenseCode|Select-Object -Unique)}
 [pscustomobject]$record
 Write-Host ($row.id+' '+$entry.officialName+' checked')
})
$report=[ordered]@{schemaVersion=1;mode='text-only-condition-check';authorization='2026-10-08 user explicitly permitted similar-looking pixel substitutes when references are ambiguous';entries=$rows}
[IO.File]::WriteAllText((Join-Path $taskRoot 'Reports/NationalTreasureRemainingConditions_2026-10-08.json'),($report|ConvertTo-Json -Depth 8))
Write-Output ('Checked '+$rows.Count+'; network errors '+@($rows|Where-Object networkError -ne '').Count)
