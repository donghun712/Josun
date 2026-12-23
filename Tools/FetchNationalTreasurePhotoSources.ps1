param([ValidateRange(0,353)][int]$Limit = 353, [switch]$MetadataOnly, [string[]]$Ids = @())
$ErrorActionPreference = 'Stop'
$taskRoot = Split-Path $PSScriptRoot -Parent
$catalog = Get-Content -LiteralPath (Join-Path $taskRoot 'Assets/_Project/Resources/Collectibles/NationalTreasureCatalog.json') -Raw | ConvertFrom-Json
$archiveRoot = Join-Path $taskRoot 'SourceArt/NationalTreasures_v1'
New-Item -ItemType Directory -Path $archiveRoot -Force | Out-Null
function Test-ReferenceImage([string]$Path) {
    if (!(Test-Path -LiteralPath $Path) -or (Get-Item -LiteralPath $Path).Length -lt 512) { return $false }
    $stream = [IO.File]::OpenRead($Path)
    try {
        $header = [byte[]]::new(8); $null = $stream.Read($header, 0, 8)
        $jpeg = $header[0] -eq 255 -and $header[1] -eq 216 -and $header[2] -eq 255
        $png = ($header -join ',') -eq '137,80,78,71,13,10,26,10'
        return ($jpeg -or $png)
    }
    finally { $stream.Dispose() }
}
function Get-OfficialResource([string]$Url, [string]$OutFile = '') {
    for ($attempt = 0; $attempt -lt 3; $attempt++) {
        try {
            if ($OutFile) { Invoke-WebRequest -Uri $Url -OutFile $OutFile -TimeoutSec 40; return }
            return (Invoke-WebRequest -Uri $Url -TimeoutSec 35).Content
        }
        catch { if ($attempt -eq 2) { throw }; Start-Sleep -Seconds (1 + $attempt) }
    }
}
function Get-Score([string]$description, [string]$name) {
    $score = 0
    if ($description.Contains($name)) { $score += 15 }
    if ($description -match '전경|정면|전체|전면|일괄|전신') { $score += 30 }
    if ($description -match '후면|뒷면|측면') { $score -= 10 }
    if ($description -match '부분|세부|확대|내부|현판|파손|복원|발굴|건판|(?<!문)화재|기념식|작업|천장|지폐|기단부|탑신부|상륜부|상부|하부') { $score -= 90 }
    return $score
}
$results = [System.Collections.Generic.List[object]]::new()
foreach ($entry in @($catalog.entries | Select-Object -First $Limit)) {
    if ($Ids.Count -gt 0 -and $entry.id -notin $Ids) { continue }
    $recordFile = Join-Path $archiveRoot ($entry.id + '.json')
    if (Test-Path -LiteralPath $recordFile) {
        $cached = Get-Content -LiteralPath $recordFile -Raw | ConvertFrom-Json
        $cachedPhoto = if ($cached.selected.localReference) { Join-Path $taskRoot $cached.selected.localReference } else { '' }
        if (($cached.status -eq 'reference_ready' -and $cachedPhoto -and (Test-ReferenceImage $cachedPhoto)) -or ($MetadataOnly -and $cached.status -eq 'metadata_ready')) {
            $results.Add($cached); continue
        }
    }
    $apiUrl = 'https://www.khs.go.kr/cha/SearchImageOpenapi.do?ccbaKdcd=11&ccbaAsno=' + $entry.designationCode + '&ccbaCtcd=' + $entry.regionCode
    $record = [ordered]@{ id=$entry.id; officialName=$entry.officialName; sourcePage=$entry.sourceUrl; apiUrl=$apiUrl; retrievedAt=[DateTimeOffset]::Now.ToString('o'); provider='국가유산청'; status='pending'; candidates=@(); selected=$null; error='' }
    try {
        $xmlFile = Join-Path $archiveRoot ($entry.id + '.xml')
        if (Test-Path -LiteralPath $xmlFile) { $xmlContent = Get-Content -LiteralPath $xmlFile -Raw }
        else {
            $xmlContent = Get-OfficialResource $apiUrl
            [xml]$checkDocument = $xmlContent
            if ($null -eq $checkDocument.result) { throw 'Invalid official XML response' }
            [System.IO.File]::WriteAllText($xmlFile, $xmlContent)
            Start-Sleep -Milliseconds 350
        }
        [xml]$document = $xmlContent
        $candidates = @($document.SelectNodes('/result/item/imageUrl') | ForEach-Object {
            $nuri = $_.PreviousSibling.InnerText.Trim()
            $description = $_.NextSibling.InnerText.Trim()
            $url = $_.InnerText.Trim() -replace '^http:', 'https:'
            [ordered]@{ url=$url; licenseCode=$nuri; allowedForCommercialDerivative=($nuri -match '^(A|E)(/F)?$'); description=$description; score=(Get-Score $description $entry.officialName) }
        })
        $record.candidates = $candidates
        $approved = @($candidates | Where-Object { $_.allowedForCommercialDerivative } | Sort-Object -Property @{Expression={$_.score};Descending=$true})
        if ($approved.Count -eq 0) { $record.status = 'needs_alternative_source' }
        else {
            $record.selected = $approved[0]
            $record.status = 'metadata_ready'
            if (!$MetadataOnly) {
                $uri = [Uri]$approved[0].url
                if ($uri.Host -notin @('www.khs.go.kr','khs.go.kr')) { throw 'Unexpected official image host' }
                $extension = [System.IO.Path]::GetExtension($uri.AbsolutePath).ToLowerInvariant()
                if ($extension -notin @('.jpg','.jpeg','.png')) { throw 'Unsupported reference format' }
                $photoFile = Join-Path $archiveRoot ($entry.id + $extension)
                if (!(Test-ReferenceImage $photoFile)) {
                    Get-OfficialResource $uri.AbsoluteUri $photoFile
                    Start-Sleep -Milliseconds 350
                }
                if (!(Test-ReferenceImage $photoFile)) { throw 'Reference response is not a usable JPEG/PNG image' }
                $record.selected.localReference = 'SourceArt/NationalTreasures_v1/' + $entry.id + $extension
                $record.selected.sha256 = (Get-FileHash -LiteralPath $photoFile -Algorithm SHA256).Hash.ToLowerInvariant()
                $record.status = 'reference_ready'
            }
        }
    }
    catch { $record.status='error'; $record.error=$_.Exception.Message }
    [System.IO.File]::WriteAllText($recordFile, ($record | ConvertTo-Json -Depth 8))
    $results.Add($record)
    Write-Output ('{0}/{1} {2}: {3}' -f $results.Count, $Limit, $entry.officialName, $record.status)
}
# A limited retry must not truncate the full 353-slot source index.
$allRecords = @($catalog.entries | ForEach-Object {
    $path = Join-Path $archiveRoot ($_.id + '.json')
    if (Test-Path -LiteralPath $path) { Get-Content -LiteralPath $path -Raw | ConvertFrom-Json }
    else { [pscustomobject]@{id=$_.id;officialName=$_.officialName;status='pending'} }
})
$manifest = [ordered]@{schemaVersion=1;catalogCount=$catalog.entries.Count;retrievedAt=[DateTimeOffset]::Now.ToString('o');mode='official-photo-references-for-pixel-illustration';entries=$allRecords}
[System.IO.File]::WriteAllText((Join-Path $taskRoot 'Reports/NationalTreasurePhotoSources_v1.json'), ($manifest | ConvertTo-Json -Depth 10))
$allRecords | Group-Object status | Select-Object Name,Count | Format-Table -AutoSize
