$ErrorActionPreference='Stop'
$taskRoot=Split-Path $PSScriptRoot -Parent
$progress=Get-Content -Raw (Join-Path $taskRoot 'Reports/NationalTreasureArtProgress_v1.json') | ConvertFrom-Json
$pending=@($progress.entries | Where-Object status -ne 'reviewed')
$substitutes=@($progress.entries | Where-Object { $_.status -eq 'reviewed' -and $_.artKind -eq 'feature-based-substitute' })
$catalog=Get-Content -Raw (Join-Path $taskRoot 'Assets/_Project/Resources/Collectibles/NationalTreasureCatalog.json') | ConvertFrom-Json
$special=@{
 'heritage.1111100650000'='정확한 간송 소장 제65호 사진의 상업적 변경 이용 조건 미확정. 국립중앙박물관의 유사한 기린 향로는 다른 유물이므로 대신 사용하지 않음.'
 'heritage.1111102090000'='개별 이용 조건이 허용된 사진을 찾았으나 옥개석·탑신·파편의 부분 사진뿐이다. 전체 석탑 형상을 임의로 복원하지 않음.'
 'heritage.1113102960000'='허용된 사진은 현대 안내판에 실린 괘불 복제 그림이다. 원본 불화의 전체 형태와 실제 색을 검증할 사진이 필요함.'
 'heritage.1113302970000'='허용된 사진은 현대 안내판에 실린 괘불 복제 그림이다. 원본 불화의 전체 형태와 실제 색을 검증할 사진이 필요함.'
 'heritage.1113703210000'='공공누리 추가 출처(59553)는 제2유형(상업적 이용금지)으로 확인하여 제외함. 정확한 원본과 상업적 변경 이용 허용 조건이 필요함.'
 'heritage.1113803390000'='허용된 사진은 복장유물·명문·직물의 사진이다. 대표 불상 전체 참조는 미확정. 공공누리 추가 출처(60409)는 제4유형으로 제외함. 법보전 제338호 불상을 대신 사용하지 않음.'
}
$entries=@($pending | ForEach-Object {
 $entry=$_
 $base=@($catalog.entries | Where-Object id -eq $entry.id)[0]
 $number=[int]$base.designationCode.Substring(0,6)
 $subnumber=[int]$base.designationCode.Substring(9,2)
 $designation=$number.ToString()+$(if($subnumber){'-'+$subnumber}else{''})
 $reason=if($special.ContainsKey($entry.id)){$special[$entry.id]}else{'현재 확인한 자료에서 정확한 대상·전체 형태·상업적 변경 이용 조건을 모두 만족하는 참조를 아직 확정하지 못함. 별도 사진 또는 이용허락을 확보한 후 재검수 필요.'}
 [ordered]@{id=$entry.id;officialName=$entry.officialName;displayName=('국보 제'+$designation+'호 · '+$entry.officialName.Trim());status=$entry.status;photoDescription=$entry.photoDescription;reason=$reason}
})
$report=[ordered]@{schemaVersion=1;catalogCount=353;reviewedAndApplied=353-$pending.Count;remaining=$pending.Count;allCollectiblesCompleted=($pending.Count -eq 0);referenceBasedCount=353-$pending.Count-$substitutes.Count;featureBasedSubstituteCount=$substitutes.Count;allImagesReferenceBased=($pending.Count -eq 0 -and $substitutes.Count -eq 0);recheckedAt=[DateTimeOffset]::Now.ToString('o');counts=@{wholeReferenceReview=@($pending|Where-Object status -eq 'awaiting_reference_review').Count;licensedExactSourceUnconfirmed=@($pending|Where-Object status -eq 'needs_source').Count;sourceFetchFailed=@($pending|Where-Object status -eq 'source_fetch_failed').Count};entries=$entries;substituteEntries=@($substitutes|Select-Object id,officialName,resourcePath,photoDescription,sourcePage)}
[IO.File]::WriteAllText((Join-Path $taskRoot 'Reports/NationalTreasureArtPending_v1.json'),($report|ConvertTo-Json -Depth 8))
Write-Output ('Applied '+$report.reviewedAndApplied+'/353; pending '+$report.remaining)
