param()
$ErrorActionPreference = 'Stop'
# Text-only official list request. No image/detail endpoints are fetched.
$sourceUrl = 'https://www.khs.go.kr/cha/SearchKindOpenapiList.do?ccbaKdcd=11&pageUnit=1000&pageIndex=1&ccbaCncl=N'
[xml]$document = (Invoke-WebRequest -Uri $sourceUrl -TimeoutSec 45).Content
$items = @($document.result.item)
$total = [int]$document.result.totalCnt
if ($items.Count -ne $total) { throw "Incomplete official response: $($items.Count)/$total" }
$entries = @($items | ForEach-Object {
    if ([string]$_.ccbaKdcd -ne '11' -or [string]$_.ccbaCncl -ne 'N') {
        throw 'Response contains a non-national-treasure or cancelled entry.'
    }
    $name = $_.ccbaMnm1.InnerText
    if ([string]::IsNullOrWhiteSpace($name)) { throw 'Missing official name.' }
    [ordered]@{
        id = 'heritage.' + [string]$_.ccbaCpno
        officialName = $name
        region = $_.ccbaCtcdNm.InnerText
        designationCode = [string]$_.ccbaAsno
        regionCode = [string]$_.ccbaCtcd
        sourceUrl = 'https://www.heritage.go.kr/heri/cul/culSelectDetail.do?ccbaCpno=' + [string]$_.ccbaCpno + '&ccbaKdcd=11&ccbaCtcd=' + [string]$_.ccbaCtcd + '&ccbaAsno=' + [string]$_.ccbaAsno
    }
})
if (@($entries.id | Select-Object -Unique).Count -ne $total) { throw 'Duplicate official identifiers.' }
[ordered]@{
    schemaVersion = 1
    retrievedAt = [DateTimeOffset]::UtcNow.ToOffset([TimeSpan]::FromHours(9)).ToString('yyyy-MM-ddTHH:mm:sszzz')
    provider = '국가유산청'
    sourceUrl = $sourceUrl
    officialRecordCount = $total
    includesImages = $false
    entries = $entries
} | ConvertTo-Json -Depth 6
