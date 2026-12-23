param([Parameter(Mandatory=$true)][string]$Id,[Parameter(Mandatory=$true)][string]$MediaId)
$ErrorActionPreference='Stop'
$taskRoot=Split-Path $PSScriptRoot -Parent
if($Id -notmatch '^heritage\.[0-9]{13}$' -or $MediaId -notmatch '^[a-f0-9-]{36}$'){throw 'Invalid identity'}
$review=Get-Content -Raw (Join-Path $taskRoot 'Reports/NationalTreasureArtReview_v1.json') | ConvertFrom-Json
if($Id -in $review.reviewedIds){throw 'Reviewed art requires explicit re-review before its source changes'}
$sourceRoot=Join-Path $taskRoot 'SourceArt/NationalTreasures_v1'
$alternative=Get-Content -Raw (Join-Path $sourceRoot ($Id+'_alternatives.json')) | ConvertFrom-Json
$matches=@($alternative.candidates | Where-Object {$_.mediaId -eq $MediaId -and $_.identityVerifiedByHeritageId -eq $true -and $_.licenseCode -in @('A','E')})
if($matches.Count -eq 0){throw 'Select a verified, individually licensed candidate'}
if(@($matches | Group-Object url,licenseCode,copyrightHolder).Count -ne 1){throw 'Conflicting source identity or licensing for this media ID'}
$selected=$matches[0]
if(([Uri]$selected.url).Host -ne 'devin.aks.ac.kr' -or $selected.sourcePage -notmatch '^https://encykorea\.aks\.ac\.kr/Article/E[0-9]+$'){throw 'Unexpected source host'}
$relative='SourceArt/NationalTreasures_v1/'+$Id+'_aks_'+$MediaId+'.jpg'
$photo=Join-Path $taskRoot $relative
if(!(Test-Path -LiteralPath $photo)){Invoke-WebRequest -Uri $selected.url -OutFile $photo -TimeoutSec 40}
$bytes=[IO.File]::ReadAllBytes($photo)
$webp=$bytes.Length -ge 12 -and [Text.Encoding]::ASCII.GetString($bytes,0,4) -eq 'RIFF' -and [Text.Encoding]::ASCII.GetString($bytes,8,4) -eq 'WEBP'
if($bytes.Length -lt 512 -or !(($bytes[0] -eq 255 -and $bytes[1] -eq 216) -or ($bytes[0] -eq 137 -and $bytes[1] -eq 80) -or $webp)){throw 'Downloaded file is not a valid JPEG/PNG/WebP reference'}
if($webp){$webpPhoto=[IO.Path]::ChangeExtension($photo,'.webp');if(!(Test-Path -LiteralPath $webpPhoto)){Copy-Item -LiteralPath $photo -Destination $webpPhoto};$photo=$webpPhoto;$relative=[IO.Path]::ChangeExtension($relative,'.webp')}
$selected | Add-Member -NotePropertyName localReference -NotePropertyValue $relative -Force
$selected | Add-Member -NotePropertyName sha256 -NotePropertyValue (Get-FileHash -LiteralPath $photo).Hash.ToLowerInvariant() -Force
$recordFile=Join-Path $sourceRoot ($Id+'.json')
$record=Get-Content -Raw $recordFile | ConvertFrom-Json
$history=if($record.PSObject.Properties['selectedHistory']){@($record.selectedHistory)}else{@()}
$record | Add-Member -NotePropertyName selectedHistory -NotePropertyValue (@($history)+@($record.selected)) -Force
$record.selected=$selected;$record.status='reference_ready';$record.error=''
$record.retrievedAt=[DateTimeOffset]::Now.ToString('o')
[IO.File]::WriteAllText($recordFile,($record | ConvertTo-Json -Depth 10))
Write-Output $relative
