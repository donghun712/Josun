param([int]$Limit=353,[string[]]$Ids=@(),[switch]$RetryMissing)
$ErrorActionPreference='Stop'
$taskRoot=Split-Path $PSScriptRoot -Parent
$sourceRoot=Join-Path $taskRoot 'SourceArt/NationalTreasures_v1'
$manifest=Get-Content -Raw (Join-Path $taskRoot 'Assets/_Project/Resources/Collectibles/NationalTreasureArtManifest.json') | ConvertFrom-Json
$entries=@($manifest.entries | Where-Object {if($Ids.Count){$_.id -in $Ids}else{$_.status -in @('needs_source','source_fetch_failed')}} | Select-Object -First $Limit)
function Decode-Text([string]$value){[Net.WebUtility]::HtmlDecode([regex]::Replace($value,'<[^>]+>','')).Trim()}
$cachedArticleIndex=@{}
foreach($pageFile in Get-ChildItem -LiteralPath $sourceRoot -Filter 'aks-E*.html') {
 $cachedHtml=Get-Content -Raw $pageFile.FullName
 foreach($link in [regex]::Matches($cachedHtml,'href="https://www\.heritage\.go\.kr/heri/cul/culSelectDetail\.do\?ccbaCpno=([0-9]{13})')) {
  $identity='heritage.'+$link.Groups[1].Value
  if(!$cachedArticleIndex.ContainsKey($identity)){$cachedArticleIndex[$identity]=@()}
  $cachedArticleIndex[$identity]+='/Article/'+[IO.Path]::GetFileNameWithoutExtension($pageFile.Name).Substring(4)
 }
}
foreach($entry in $entries) {
 $recordPath=Join-Path $sourceRoot ($entry.id+'_alternatives.json')
 if(Test-Path -LiteralPath $recordPath){
  $cached=Get-Content -Raw $recordPath | ConvertFrom-Json
  if(!$RetryMissing -or $cached.status -eq 'licensed_alternative_candidates'){continue}
 }
 $record=[ordered]@{id=$entry.id;officialName=$entry.officialName;retrievedAt=[DateTimeOffset]::Now.ToString('o');status='no_verified_alternative';candidates=@();error=''}
 try {
  $query=([regex]::Replace($entry.officialName,'\([^)]*\)','')).Trim()
  $searchUrl='https://encykorea.aks.ac.kr/Article/Search?query='+[Uri]::EscapeDataString($query)
  $searchPath=Join-Path $sourceRoot ($entry.id+'_aks_search.html')
  if(!(Test-Path -LiteralPath $searchPath)){Invoke-WebRequest -Uri $searchUrl -OutFile $searchPath -TimeoutSec 30}
  $search=Get-Content -Raw $searchPath
  $results=[regex]::Match($search,'(?s)<div class="bo_gall st_gall">(.*?)(?:<div class="pagination|<div class="paging|<script)').Groups[1].Value
  $articles=@([regex]::Matches($results,'href="(/Article/E[0-9]+)"') | ForEach-Object {$_.Groups[1].Value} | Select-Object -Unique -First 20)
  if($cachedArticleIndex.ContainsKey($entry.id)){$articles=@(@($cachedArticleIndex[$entry.id])+@($articles) | Select-Object -Unique)}
  foreach($article in $articles) {
   $pageUrl='https://encykorea.aks.ac.kr'+$article
   $pagePath=Join-Path $sourceRoot ('aks-'+($article.Split('/')[-1])+'.html')
   if(!(Test-Path -LiteralPath $pagePath)){Invoke-WebRequest -Uri $pageUrl -OutFile $pagePath -TimeoutSec 30}
   $html=Get-Content -Raw $pagePath
   # Match the heritage identity, not just a similar title or another museum's vase.
   if($html -notmatch ('href="https://www\.heritage\.go\.kr/heri/cul/culSelectDetail\.do\?ccbaCpno='+[regex]::Escape($entry.id.Substring(9)))){continue}
   $slides=[regex]::Matches($html,'(?s)<div class="slide" data-mid="([^"]+)">(.*?)(?=<div class="slide" data-mid=|<div class="sub_view|<div class="media_list|$)')
   foreach($slide in $slides) {
    $body=$slide.Groups[2].Value
    $license=[regex]::Match($body,'src="/images/open0([0-4])\.png"').Groups[1].Value
    if($license -notin @('0','1')){continue}
    $url=[Net.WebUtility]::HtmlDecode([regex]::Match($body,'class="slide_img" src="([^"]+)"').Groups[1].Value)
    if(!$url -or ([Uri]$url).Host -ne 'devin.aks.ac.kr'){continue}
    $title=Decode-Text ([regex]::Match($body,'(?s)<span class="img_tit">(.*?)</span>').Groups[1].Value)
    $author=Decode-Text ([regex]::Match($body,'(?s)<strong>저작권</strong><span>(.*?)</span>').Groups[1].Value)
    $description=Decode-Text ([regex]::Match($body,'(?s)<p class="des">(.*?)</p>').Groups[1].Value)
    $score=if($title -match '부분|세부|확대|내부|후면|뒷면'){-50}else{10}
    $record.candidates += [ordered]@{url=$url;sourcePage=$pageUrl;provider='한국학중앙연구원 한국민족문화대백과사전';copyrightHolder=$author;description=$title;detail=$description;licenseCode=$(if($license -eq '0'){'E'}else{'A'});licenseEvidence='공공누리 제'+$license+'유형';mediaId=$slide.Groups[1].Value;score=$score;identityVerifiedByHeritageId=$true}
   }
  }
  $record.candidates=@($record.candidates | Sort-Object score -Descending)
  if($record.candidates.Count){$record.status='licensed_alternative_candidates'}
 }catch{$record.status='error';$record.error=$_.Exception.Message}
 [IO.File]::WriteAllText($recordPath,($record | ConvertTo-Json -Depth 8))
 Write-Output ($entry.id+' '+$record.status+' '+$record.candidates.Count)
 Start-Sleep -Milliseconds 300
}
$all=@(Get-ChildItem -LiteralPath $sourceRoot -Filter '*_alternatives.json' | ForEach-Object {Get-Content -Raw $_.FullName | ConvertFrom-Json})
[IO.File]::WriteAllText((Join-Path $taskRoot 'Reports/NationalTreasureAlternativePhotoSources_v1.json'),(@{schemaVersion=1;entries=$all} | ConvertTo-Json -Depth 9))
