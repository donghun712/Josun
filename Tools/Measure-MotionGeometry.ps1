$ErrorActionPreference='Stop'
$qualityRows=[Collections.Generic.List[object]]::new()
$qualityPaths=@('Assets/_Project/Resources/PlayerMotion','Assets/_Project/Resources/EnemyMotion')
foreach($qualityRoot in $qualityPaths){
    foreach($qualityFile in Get-ChildItem -LiteralPath $qualityRoot -Filter '*_Metrics.json'){
        $qualityData=Get-Content -LiteralPath $qualityFile.FullName -Raw | ConvertFrom-Json
        if(-not $qualityData.runOffsets){continue}
        for($qualityIndex=0;$qualityIndex -lt $qualityData.names.Count;$qualityIndex++){
            $qualityActive=@{}; $qualityMerged=0
            $qualityFirst=[int]$qualityData.runOffsets[$qualityIndex]
            $qualityEnd=[int]$qualityData.runOffsets[$qualityIndex+1]
            for($qualityOffset=$qualityFirst;$qualityOffset -lt $qualityEnd;$qualityOffset+=3){
                $qualityY=[int]$qualityData.runs[$qualityOffset]
                $qualityLeft=[int]$qualityData.runs[$qualityOffset+1]
                $qualityRight=[int]$qualityData.runs[$qualityOffset+2]
                $qualityKey="$qualityLeft,$qualityRight"
                if(-not $qualityActive.ContainsKey($qualityKey) -or $qualityActive[$qualityKey] -ne $qualityY){$qualityMerged++}
                $qualityActive[$qualityKey]=$qualityY+1
            }
            $qualityOriginal=($qualityEnd-$qualityFirst)/3
            $qualityRows.Add([PSCustomObject]@{atlas=$qualityFile.BaseName;pose=$qualityData.names[$qualityIndex];originalQuads=$qualityOriginal;mergedQuads=$qualityMerged;originalVertices=$qualityOriginal*4;mergedVertices=$qualityMerged*4})
        }
    }
}
$qualityBefore=($qualityRows | Measure-Object originalVertices -Sum).Sum
$qualityAfter=($qualityRows | Measure-Object mergedVertices -Sum).Sum
$qualityReport=[PSCustomObject]@{generatedUtc=[DateTime]::UtcNow.ToString('o');source='Authored silhouette row-run metrics; same vertical-run coalescing as the renderer';frames=$qualityRows.Count;beforeVertices=$qualityBefore;afterVertices=$qualityAfter;reductionPercent=[Math]::Round((1-$qualityAfter/$qualityBefore)*100,2);rows=$qualityRows}
$qualityReport | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath Reports/QualityPass_20261103/MeshGeometry.json -Encoding utf8
$qualityReport | Select-Object frames,beforeVertices,afterVertices,reductionPercent
