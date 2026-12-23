param([Parameter(Mandatory=$true)][string]$Id,[Parameter(Mandatory=$true)][string]$Url,[Parameter(Mandatory=$true)][string]$LocalReference)
$ErrorActionPreference='Stop'
$taskRoot=Split-Path $PSScriptRoot -Parent
if($Id -notmatch '^heritage\.[0-9]{13}$'){throw 'Invalid ID'}
$path=Join-Path $taskRoot ('SourceArt/NationalTreasures_v1/'+$Id+'.json')
$record=Get-Content -Raw $path | ConvertFrom-Json
$candidate=@($record.candidates | Where-Object {$_.url -eq $Url -and $_.licenseCode -in @('A','E','A/F','E/F')})
if($candidate.Count -ne 1){throw 'Select one licensed source belonging to this exact catalog ID'}
if($LocalReference -notmatch ('^SourceArt/NationalTreasures_v1/'+[regex]::Escape($Id)+'(?:_reference_[0-9]+)?\.jpg$')){throw 'Unexpected local reference path'}
if(!(Test-Path -LiteralPath (Join-Path $taskRoot $LocalReference))){throw 'Reference must be downloaded and visually inspected first'}
$history=if($record.PSObject.Properties['selectedHistory']){@($record.selectedHistory)}else{@()}
$record | Add-Member selectedHistory (@($history)+@($record.selected)) -Force
$selected=$candidate[0]
$selected | Add-Member localReference $LocalReference -Force
$selected | Add-Member sha256 (Get-FileHash -LiteralPath (Join-Path $taskRoot $LocalReference)).Hash.ToLowerInvariant() -Force
$record.selected=$selected;$record.status='reference_ready';$record.error='';$record.retrievedAt=[DateTimeOffset]::Now.ToString('o')
[IO.File]::WriteAllText($path,($record|ConvertTo-Json -Depth 10))
