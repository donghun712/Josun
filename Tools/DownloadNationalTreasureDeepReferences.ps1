param([string[]]$Ids=@('heritage.1113400070000','heritage.1113300410000','heritage.1111100850000','heritage.1113701090000','heritage.1113601440000','heritage.1113301980000','heritage.1111102800000','heritage.1113603080000'))
$ErrorActionPreference='Stop'
$taskRoot=Split-Path $PSScriptRoot -Parent
$rows=@()
foreach($id in $Ids){
 $m=Get-Content -Raw (Join-Path $taskRoot ('SourceArt/NationalTreasures_v1/'+$id+'.json')) | ConvertFrom-Json
 foreach($c in $m.candidates | Where-Object {$_.licenseCode -in @('A','E','A/F','E/F')}){
  if(([Uri]$c.url).Host -ne 'www.khs.go.kr'){throw 'Unexpected source host'}
  $basename=[IO.Path]::GetFileNameWithoutExtension(([Uri]$c.url).AbsolutePath)
  $relative='SourceArt/NationalTreasures_v1/'+$id+'_reference_'+$basename+'.jpg'
  $rows+= [pscustomobject]@{id=$id;name=$m.officialName;ref=(Join-Path $taskRoot $relative);relative=$relative;url=$c.url;description=$c.description;licenseCode=$c.licenseCode}
 }
}
$results=@(foreach($r in $rows){
 try{if(!(Test-Path -LiteralPath $r.ref)){Invoke-WebRequest -Uri $r.url -OutFile $r.ref -TimeoutSec 25}; $r}
 catch{Write-Warning ($r.id+': '+$_.Exception.Message)}
})
[IO.File]::WriteAllText((Join-Path $taskRoot 'Reports/NationalTreasureDeepReferenceQueue.json'),(@{schemaVersion=1;entries=@($results|Sort-Object id,url)} | ConvertTo-Json -Depth 5))
Write-Output ('Verified-metadata candidate photos downloaded: '+$results.Count)
