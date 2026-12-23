param([string]$Batch='Reports/NationalTreasureArtBatch_2026-10-08.json',[string[]]$ReviewedIds=@())
$ErrorActionPreference='Stop'
$taskRoot=Split-Path $PSScriptRoot -Parent
$batchPath=Join-Path $taskRoot $Batch
$records=Get-Content -Raw $batchPath | ConvertFrom-Json
$ledgerPath=Join-Path $taskRoot 'Reports/NationalTreasureArtPrompts_v1.json'
$ledger=Get-Content -Raw $ledgerPath | ConvertFrom-Json
$previousReview=Get-Content -Raw (Join-Path $taskRoot 'Reports/NationalTreasureArtReview_v1.json') | ConvertFrom-Json
foreach($record in $records.entries) {
 if($record.PSObject.Properties['generatedPath'] -and $record.generatedPath) {
  $target=Join-Path $taskRoot ('SourceArt/NationalTreasuresDrafts/'+$record.id+'_'+$record.version+'.png')
  if(!(Test-Path -LiteralPath $target)){Copy-Item -LiteralPath $record.generatedPath -Destination $target}
  $record.status='generated_awaiting_visual_review'
  if($ReviewedIds -contains $record.id -or $previousReview.reviewedIds -contains $record.id) {
   $asset=Join-Path $taskRoot $record.assetPath
   if(!(Test-Path -LiteralPath $asset)){Copy-Item -LiteralPath $record.generatedPath -Destination $asset}
   $record.status='reviewed'
  }
 }
 $existing=@($ledger.entries | Where-Object { $_.id -eq $record.id -and $_.version -eq $record.version })
 if($existing.Count -eq 0){$ledger.entries=@($ledger.entries)+@($record)}
 else {
  if(@($existing|Where-Object status -eq 'reviewed').Count -gt 0){
   foreach($entry in $existing){
    if($record.generatedPath -and $entry.generatedPath -ne $record.generatedPath){throw ('Cannot replace an approved prompt version: '+$record.id)}
    $entry.status=$record.status
   }
  } else {
   # Preserve the final prompt/provenance after a pre-approval generation retry.
   $ledger.entries=@($ledger.entries|Where-Object { !($_.id -eq $record.id -and $_.version -eq $record.version) })+@($record)
  }
 }
}
[IO.File]::WriteAllText($ledgerPath,($ledger | ConvertTo-Json -Depth 8))
[IO.File]::WriteAllText($batchPath,($records | ConvertTo-Json -Depth 8))
if($ReviewedIds.Count -gt 0){& (Join-Path $PSScriptRoot 'BuildNationalTreasureArtManifest.ps1') -ReviewedIds $ReviewedIds}
