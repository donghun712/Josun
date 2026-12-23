param()
$ErrorActionPreference='Stop'
$taskRoot=Split-Path $PSScriptRoot -Parent
$existingBatch=Join-Path $taskRoot 'Reports/NationalTreasureArtBatch_X_2026-10-08.json'
if(Test-Path -LiteralPath $existingBatch){
 $existing=Get-Content -LiteralPath $existingBatch -Raw|ConvertFrom-Json
 if(@($existing.entries|Where-Object generatedPath -ne '').Count -gt 0){throw 'This batch already has generated assets. Preserve it and prepare a new versioned batch instead.'}
}
$subjects=(Get-Content (Join-Path $taskRoot 'Reports/NationalTreasureSubstituteSubjects_2026-10-08.json') -Raw|ConvertFrom-Json).entries
$conditions=(Get-Content (Join-Path $taskRoot 'Reports/NationalTreasureRemainingConditions_2026-10-08.json') -Raw|ConvertFrom-Json).entries
$entries=@(foreach($subject in $subjects){
 $condition=$conditions|Where-Object id -eq $subject.id
 if(!$condition -or $condition.networkError -or !$condition.factualDescription){throw ('Unchecked identity '+$subject.id)}
 $version='v1'
 if(Test-Path (Join-Path $taskRoot ('SourceArt/NationalTreasuresDrafts/'+$subject.id+'_v1.png'))){$version='v2'}
 $prompt="Use case: stylized-concept`nAsset type: one Joseon national-treasure collection icon, transparent PNG.`nPrimary request: Create an independently drawn approximate pixel-art stand-in based only on the following factual object features. It is NOT an exact replica of a specific museum photograph. Subject identity for metadata only: $($condition.officialName).`nSubject: $($subject.subject)`nStyle/medium: crisp museum-quality 2D pixel art, visible square pixel clusters and stepped edges, as if drawn on a detailed 160-pixel game canvas and enlarged nearest-neighbor. Restrained natural historical materials, clean dark outline, readable at small size. No smooth painterly rendering.`nComposition: entire object or artifact group centered, fills 75-85 percent of a square canvas, all extremities visible with 10 percent transparent margin. Real alpha outside the object; paper or cloth surface stays opaque. No background rectangle except when the actual subject is a paper or cloth artifact.`nConstraints: no labels, captions, invented readable inscriptions, logo, watermark, UI card frame, display stand, cast shadow, glow, modern signage, or unrelated props. One distinct icon only. Do not claim exact historical reconstruction."
 [ordered]@{id=$subject.id;name=$condition.officialName;version=$version;assetPath='Assets/_Project/Resources/Collectibles/PixelArt/'+$subject.id+'_'+$version+'.png';referencePaths=@();sourcePage=$condition.sourcePage;licenseCode='ORIGINAL';artKind='feature-based-substitute';userAuthorizedSubstitute=$true;restrictedPhotosUsed=$false;photoDescription=$subject.note+' · 사진을 복제하지 않은 특징 기반 대체 도트';checkedAt=$condition.checkedAt;conditionReason=$condition.previousReason;prompt=$prompt;status='awaiting_generation';generatedPath=''}
})
$batch=[ordered]@{schemaVersion=1;mode='built-in-image_gen';authorization='사용자가 2026-10-08 자료가 애매한 경우 비슷한 도트로 대체하도록 요청함';entries=$entries}
[IO.File]::WriteAllText((Join-Path $taskRoot 'Reports/NationalTreasureArtBatch_X_2026-10-08.json'),($batch|ConvertTo-Json -Depth 6))
Write-Output ('Prepared '+$entries.Count+' independent substitutes; no photograph inputs')
