param([string[]]$ReviewedIds = @(), [hashtable]$ApprovedRevisions = @{})
$ErrorActionPreference = 'Stop'
$taskRoot = Split-Path $PSScriptRoot -Parent
$catalog = Get-Content -LiteralPath (Join-Path $taskRoot 'Assets/_Project/Resources/Collectibles/NationalTreasureCatalog.json') -Raw | ConvertFrom-Json
$reviewFile = Join-Path $taskRoot 'Reports/NationalTreasureArtReview_v1.json'
$previous = if (Test-Path -LiteralPath $reviewFile) { Get-Content -LiteralPath $reviewFile -Raw | ConvertFrom-Json } else { $null }
$revisions = @{}
if ($previous -and $previous.revisions) {
    foreach ($property in $previous.revisions.PSObject.Properties) { $revisions[$property.Name] = $property.Value }
}
foreach ($id in $ApprovedRevisions.Keys) {
    if ($ApprovedRevisions[$id] -notmatch '^v[1-9][0-9]*$') { throw ('Invalid approved revision: ' + $id) }
    $revisions[$id] = $ApprovedRevisions[$id]
}
if ($ReviewedIds.Count -gt 0 -or $ApprovedRevisions.Count -gt 0) {
    $previousIds = if ($previous) { @($previous.reviewedIds) } else { @() }
    $reviewed = @(@($previousIds) + @($ReviewedIds) | Select-Object -Unique)
}
else { $reviewed = if ($previous) { @($previous.reviewedIds) } else { @() } }
$substituteFile = Join-Path $taskRoot 'Reports/NationalTreasureArtBatch_X_2026-10-08.json'
$substitutes = if (Test-Path -LiteralPath $substituteFile) { @((Get-Content -LiteralPath $substituteFile -Raw | ConvertFrom-Json).entries) } else { @() }
$entries = @($catalog.entries | ForEach-Object {
    $entry = $_
    $record = [ordered]@{ id=$entry.id; officialName=$entry.officialName; resourcePath=''; provider='국가유산청'; copyrightHolder=''; photoSourcePage=$entry.sourceUrl; photoDescription=''; licenseCode=''; sourcePage=$entry.sourceUrl; imageUrl=''; retrievedAt=''; status='needs_source'; artKind='reference-faithful'; userAuthorizedSubstitute=$false; independentCreationConfirmed=$false }
    $sourceFile = Join-Path $taskRoot ('SourceArt/NationalTreasures_v1/' + $entry.id + '.json')
    if (Test-Path -LiteralPath $sourceFile) {
        $source = Get-Content -LiteralPath $sourceFile -Raw | ConvertFrom-Json
        if ($source.status -eq 'reference_ready') {
            $record.status='awaiting_reference_review'
            $record.photoDescription=$source.selected.description; $record.licenseCode=$source.selected.licenseCode
            $record.imageUrl=$source.selected.url; $record.retrievedAt=$source.retrievedAt
            if($source.selected.PSObject.Properties['sourcePage']){$record.photoSourcePage=$source.selected.sourcePage}
            if($source.selected.PSObject.Properties['provider']){$record.provider=$source.selected.provider}
            if($source.selected.PSObject.Properties['copyrightHolder']){$record.copyrightHolder=$source.selected.copyrightHolder}
            $revision = if ($revisions.ContainsKey($entry.id)) { $revisions[$entry.id] } else { 'v1' }
            $assetRelative = 'Collectibles/PixelArt/' + $entry.id + '_' + $revision
            $assetFile = Join-Path $taskRoot ('Assets/_Project/Resources/' + $assetRelative + '.png')
            if ($reviewed -contains $entry.id -and !(@($substitutes | Where-Object { $_.id -eq $entry.id -and $_.status -eq 'reviewed' }).Count)) {
                if (!(Test-Path -LiteralPath $assetFile)) { throw ('Reviewed illustration is missing: ' + $entry.id) }
                if ($record.licenseCode -notmatch '^((A|E)(/F)?|PD-Art)$') { throw ('Disallowed reference license: ' + $entry.id) }
                $record.resourcePath = $assetRelative; $record.status='reviewed'
            }
        }
        elseif ($source.status -eq 'error') { $record.status='source_fetch_failed' }
    }
    $substitute = @($substitutes | Where-Object { $_.id -eq $entry.id -and $_.status -eq 'reviewed' })
    if ($substitute.Count -gt 1) { throw ('Duplicate substitute approval: ' + $entry.id) }
    if ($substitute.Count -eq 1) {
        $art = $substitute[0]
        if (!$art.userAuthorizedSubstitute -or $art.restrictedPhotosUsed -or @($art.referencePaths).Count -ne 0 -or
            $art.artKind -ne 'feature-based-substitute' -or $art.licenseCode -ne 'ORIGINAL' -or
            $art.sourcePage -ne $entry.sourceUrl -or $art.name -ne $entry.officialName -or !$art.generatedPath) {
            throw ('Invalid independent substitute provenance: ' + $entry.id)
        }
        if ($reviewed -notcontains $entry.id) { throw ('Substitute is missing visual approval: ' + $entry.id) }
        $assetRelative = 'Collectibles/PixelArt/' + $entry.id + '_' + $art.version
        if ($art.version -notmatch '^v[1-9][0-9]*$' -or !(Test-Path -LiteralPath (Join-Path $taskRoot ('Assets/_Project/Resources/' + $assetRelative + '.png')))) { throw ('Substitute asset is missing: ' + $entry.id) }
        $record.resourcePath=$assetRelative; $record.status='reviewed'
        $record.provider='유물 특징 기반 독립 생성'; $record.artKind='feature-based-substitute'
        $record.userAuthorizedSubstitute=$true; $record.independentCreationConfirmed=$true
        $record.licenseCode='ORIGINAL'; $record.photoSourcePage=''; $record.imageUrl=''; $record.copyrightHolder=''
        $record.photoDescription=$art.photoDescription; $record.retrievedAt=$art.checkedAt
    }
    $record
})
$manifest = [ordered]@{schemaVersion=1;catalogCount=353;style='pixel-illustration-with-labelled-substitutes';entries=$entries}
if (@($reviewed | Where-Object { $_ -notin $catalog.entries.id }).Count -gt 0) { throw 'Unknown reviewed collectible ID' }
[System.IO.File]::WriteAllText($reviewFile, (@{schemaVersion=1;reviewedIds=$reviewed;revisions=$revisions} | ConvertTo-Json -Depth 4))
$json = $manifest | ConvertTo-Json -Depth 6
[System.IO.File]::WriteAllText((Join-Path $taskRoot 'Assets/_Project/Resources/Collectibles/NationalTreasureArtManifest.json'), $json)
[System.IO.File]::WriteAllText((Join-Path $taskRoot 'Reports/NationalTreasureArtProgress_v1.json'), $json)
$entries | ForEach-Object { [pscustomobject]$_ } | Group-Object status | Select-Object Name,Count | Format-Table -AutoSize
