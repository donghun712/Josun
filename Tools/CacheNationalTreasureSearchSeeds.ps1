$ErrorActionPreference='Stop'
$taskRoot=Split-Path $PSScriptRoot -Parent
$seeds=Get-Content -Raw (Join-Path $taskRoot 'Reports/NationalTreasureAdditionalSearchSeeds_2026-10-08.json') | ConvertFrom-Json
$urls=@($seeds.searches.urls | Select-Object -Unique)
foreach($url in $urls){
 if($url -notmatch '^https://encykorea\.aks\.ac\.kr/Article/(E[0-9]+)$'){throw 'Unexpected seed URL'}
 $path=Join-Path $taskRoot ('SourceArt/NationalTreasures_v1/aks-'+$Matches[1]+'.html')
 if(!(Test-Path -LiteralPath $path)){try{Invoke-WebRequest -Uri $url -OutFile $path -TimeoutSec 20}catch{Write-Warning ($url+': '+$_.Exception.Message)}}
}
$ids=@((Get-Content -Raw (Join-Path $taskRoot 'Reports/NationalTreasureArtPending_v1.json') | ConvertFrom-Json).entries.id)
& (Join-Path $PSScriptRoot 'FindNationalTreasureAlternativePhotos.ps1') -Ids $ids -RetryMissing
