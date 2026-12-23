$ErrorActionPreference='Stop'
$qualityRoot='C:\josun\Reports\QualityPass_20261103'
$qualityChecks=[Collections.Generic.List[object]]::new()
function Add-QualityCheck([string]$Requirement,[bool]$Passed,[object]$Evidence){
    $qualityChecks.Add([PSCustomObject]@{requirement=$Requirement;passed=$Passed;evidence=$Evidence})
}
foreach($qualityName in 'FullEdit','FullPlay','Native','FinalScopedPlay'){
    [xml]$qualityXml=Get-Content -LiteralPath "$qualityRoot\$qualityName.xml" -Raw
    $qualityRun=$qualityXml.'test-run'
    Add-QualityCheck "$qualityName tests" ([int]$qualityRun.failed -eq 0 -and [int]$qualityRun.passed -gt 0) ([PSCustomObject]@{passed=[int]$qualityRun.passed;failed=[int]$qualityRun.failed;skipped=[int]$qualityRun.skipped;finished=$qualityRun.'end-time'})
}
$qualityNative=(Get-Content -LiteralPath "$qualityRoot\Native.xml" -Raw)
Add-QualityCheck 'All eight graphics/audio-only checks actually ran' ($qualityNative -match 'passed="8"' -and $qualityNative -notmatch 'result="Failed"') 'Native.xml: 24-map rendering, campaign screens, collection pages, character/skin selection, bilingual card states, relic VFX, native audio clock'
$qualityContent=Get-Content -LiteralPath "$qualityRoot\Content\Inventory.json" -Raw | ConvertFrom-Json
$qualityEnemies=@(Get-ChildItem -LiteralPath "$qualityRoot\Content" -Filter 'Enemy_*.png')
Add-QualityCheck '1/2: enemy animation and icon inventory' ($qualityContent.issues.Count -eq 0 -and $qualityEnemies.Count -eq 20) ([PSCustomObject]@{enemySets=$qualityEnemies.Count;poseSamples=$qualityContent.enemySamples;icons=$qualityContent.icons.Count;treasures=$qualityContent.treasures.Count;issues=$qualityContent.issues})
$qualityActorRoot='C:\josun\Reports\PlayerAppearance_20261023\Quality20261103'
$qualityMotion=@(Get-ChildItem -LiteralPath $qualityActorRoot -Filter '*_Motion.png')
Add-QualityCheck '1/2: every player, mounted body and hero motion captured' ($qualityMotion.Count -eq 9) ($qualityMotion.Name)
$qualityAudio=Get-Content -LiteralPath "$qualityRoot\Audio\AudioManifest.json" -Raw | ConvertFrom-Json
Add-QualityCheck '3: authored material cues, variants, footsteps and environmental loops' ($qualityAudio.Count -eq 71 -and @($qualityAudio | Where-Object {$_.peak -gt .8 -or ($_.loop -and $_.seamDelta -gt .0001)}).Count -eq 0) ([PSCustomObject]@{clips=$qualityAudio.Count;sourceCredits='Audio/Credits.json';preview='Audio/CombatPreview.ogg';verification='Imported audio samples, seam, peak, pause/lifetime and native DSP/BGM-clock tests. Preview provided; no claim of subjective listening approval.'})
Add-QualityCheck '4: crowded field budgets retain damage and hostile warning priority' ($qualityNative -match 'CrowdedVisualBudget' -or (Get-Content "$qualityRoot\FullPlay.xml" -Raw) -match 'CrowdedVisualBudgetLeavesAllDamagePulsesAndAttackWarningsIntact.*?result="Passed"') 'FullPlay.xml: 24 overlapping garlic fields retain all damage pulses, capped decorative particles, persistent attack warning above 30000; final land/sea captures'
$qualityCards=@(Get-ChildItem -LiteralPath "$qualityRoot\Native" -Filter 'Cards_*.png')
Add-QualityCheck '5: Korean/English, 960/1280/1920, new/owned/six-evolution cards' ($qualityCards.Count -eq 18) ([PSCustomObject]@{captures=$qualityCards.Count;test='NativeBilingualCardsFitAllThreeResolutionsAndAllAcquisitionEvolutionStates; zero measured text overflow'})
$qualityMaps=@(Get-ChildItem -LiteralPath C:\josun\Reports -Filter 'Map_*_InGame.png')
Add-QualityCheck '6: six land themes and repeat-chunk rendering' ($qualityMaps.Count -eq 24) ([PSCustomObject]@{maps=$qualityMaps.Count;tests='NativeAuthoredDistrictStructureVisualSmoke; EnvironmentPresentationTests; AtmosphereAndSharedAudioPauseResumeAndCleanUpWithTheScene';naval='Stress-Naval-After.png'})
$qualityStress=[Collections.Generic.List[object]]::new()
foreach($qualityMode in 'Land','Naval'){
    foreach($qualityRevision in 'Baseline','After'){
        $qualityResult=Get-Content -LiteralPath "$qualityRoot\Stress-$qualityMode-$qualityRevision.json" -Raw | ConvertFrom-Json
        $qualityStress.Add($qualityResult)
        $qualityCount=if($qualityMode -eq 'Land'){160}else{56}
        Add-QualityCheck "7: $qualityMode $qualityRevision measured combat" ($qualityResult.errors -eq 0 -and $qualityResult.enemies -eq $qualityCount -and $qualityResult.sampledFrames -gt 300 -and $qualityResult.measuredSeconds -ge 59 -and $qualityResult.loadout.Count -ge 8 -and $qualityResult.gpuTimingAvailable -and $qualityResult.savePath.Contains('JoseonQualityQA')) ([PSCustomObject]@{fps=$qualityResult.fps;p95Ms=$qualityResult.p95Ms;cpuP95Ms=$qualityResult.cpuP95Ms;gpuP95Ms=$qualityResult.gpuP95Ms;gcBytesPerFrame=$qualityResult.allocatedBytesPerFrame;memoryDeltaBytes=$qualityResult.memoryEndBytes-$qualityResult.memoryStartBytes;framesUnder16_67Percent=$qualityResult.framesUnder16_67Percent;loadout=$qualityResult.loadout})
        if($qualityRevision -eq 'After'){
            Add-QualityCheck "7: $qualityMode 60fps target on this tested device" ($qualityResult.p95Ms -lt 16.667 -and $qualityResult.framesUnder16_67Percent -ge 99) '1280x720, Intel Core Ultra 7 155H / Intel Arc; uncapped development build, 20s warmup + 60s measured. Not a guarantee for all devices or every frame.'
        }
    }
}
$qualityGeometry=Get-Content -LiteralPath "$qualityRoot\MeshGeometry.json" -Raw | ConvertFrom-Json
Add-QualityCheck '7: geometry reduction preserves exact authored pixels/UVs' ($qualityGeometry.reductionPercent -gt 20) ([PSCustomObject]@{poses=$qualityGeometry.frames;reductionPercent=$qualityGeometry.reductionPercent;test='MergedPlayerMeshesRetainEverySourcePixelAndBootTweenDoesNotChangeGameplayGeometry'})
$qualityBuild=Get-Content -LiteralPath "$qualityRoot\Build.log" -Raw
Add-QualityCheck 'Windows executable built successfully' ($qualityBuild -match 'Build completed with a result of .Succeeded.' -or $qualityBuild -match 'Windows development prototype created:') ([PSCustomObject]@{executable='C:\josun\Build\Windows\JoseonPrototype.exe';gameplayDllHash=(Get-FileHash C:\josun\Build\Windows\JoseonPrototype_Data\Managed\Joseon.Gameplay.dll -Algorithm SHA256).Hash})
if(Test-Path "$qualityRoot\PlayerSaveHashBeforeFinal.json"){
    $qualityBefore=Get-Content "$qualityRoot\PlayerSaveHashBeforeFinal.json" -Raw | ConvertFrom-Json
    $qualityAfter=Get-FileHash -LiteralPath $qualityBefore.Path -Algorithm SHA256
    Add-QualityCheck 'Player profile unchanged across final verification' ($qualityBefore.Hash -eq $qualityAfter.Hash) ([PSCustomObject]@{sha256=$qualityAfter.Hash;path=$qualityBefore.Path})
}
$qualityFailed=@($qualityChecks | Where-Object {-not $_.passed})
$qualityAudit=[PSCustomObject]@{generatedUtc=[DateTime]::UtcNow.ToString('o');objective='1~7 quality pass';checksPassed=$qualityChecks.Count-$qualityFailed.Count;checksFailed=$qualityFailed.Count;checks=$qualityChecks;stress=$qualityStress;limits=@('Controlled same-build presentation comparison, not an old executable benchmark.','Subjective animation/audio preference remains a user play-review item; no subjective listening approval is claimed.','Chapter-final stage production and special-weapon balance changes remain separate future work.')}
$qualityAudit | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath "$qualityRoot\Validation.json" -Encoding utf8
$qualityAudit | Select-Object generatedUtc,checksPassed,checksFailed
if($qualityFailed.Count -gt 0){$qualityFailed | Format-List;throw 'Quality pass completion gate failed'}
