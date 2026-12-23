param([Parameter(Mandatory)][string]$Results)
$ErrorActionPreference='Stop'
$taskRoot=Split-Path $PSScriptRoot -Parent
$batchFile=Join-Path $taskRoot 'Reports/NationalTreasureArtBatch_X_2026-10-08.json'
$batch=Get-Content -LiteralPath $batchFile -Raw|ConvertFrom-Json
foreach($result in ($Results|ConvertFrom-Json)){
 $row=@($batch.entries|Where-Object id -eq $result.id)
 if($row.Count -ne 1 -or !(Test-Path -LiteralPath $result.generatedPath)){throw 'Invalid generation result'}
 if($row[0].status -eq 'reviewed'){throw 'Cannot replace approved output'}
 $row[0].generatedPath=$result.generatedPath
 if($result.PSObject.Properties['prompt']){$row[0].prompt=$result.prompt}
}
[IO.File]::WriteAllText($batchFile,($batch|ConvertTo-Json -Depth 8))
& (Join-Path $PSScriptRoot 'RegisterNationalTreasureGeneratedArt.ps1') -Batch 'Reports/NationalTreasureArtBatch_X_2026-10-08.json'
Write-Output ('Saved '+@($batch.entries|Where-Object generatedPath -ne '').Count+' generated drafts')
