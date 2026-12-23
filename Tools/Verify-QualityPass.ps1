param([ValidateSet('Edit','Play','Native','Capture','Build','Stress','All')][string]$Stage='All')
$ErrorActionPreference='Stop'
$qualityRoot='C:\josun\Reports\QualityPass_20261103'
New-Item -ItemType Directory -Path $qualityRoot -Force | Out-Null
function Invoke-QualityUnity([string]$Name,[string[]]$Options,[bool]$Native=$false,[bool]$Test=$false) {
    $qualityStarted=[DateTime]::UtcNow
    $qualityArgs=@('-projectPath','C:\josun','-logFile',"$qualityRoot\$Name.log")
    if(-not $Native){$qualityArgs+='-batchmode'}
    if($Test){$qualityArgs+=@('-testResults',"$qualityRoot\$Name.xml")}
    Write-Output "Starting $Name"
    $qualityProcess=Start-Process -FilePath C:\josun\UnityEditor\6000.3.13f1\Editor\Unity.exe -ArgumentList ($qualityArgs+$Options) -WindowStyle Hidden -PassThru
    $qualityProcess.WaitForExit()
    if($Test){
        $qualityFile=Get-Item -LiteralPath "$qualityRoot\$Name.xml"
        if($qualityFile.LastWriteTimeUtc -lt $qualityStarted.AddSeconds(-2)){throw "Stale $Name result"}
        [xml]$qualityResult=Get-Content -LiteralPath $qualityFile.FullName -Raw
        Write-Output "$Name passed=$($qualityResult.'test-run'.passed) failed=$($qualityResult.'test-run'.failed) skipped=$($qualityResult.'test-run'.skipped)"
        if([int]$qualityResult.'test-run'.failed -ne 0 -or [int]$qualityResult.'test-run'.passed -lt 1){throw "$Name test failure"}
    }
    if($qualityProcess.ExitCode -ne 0){throw "$Name exited $($qualityProcess.ExitCode)"}
    Write-Output "Completed $Name"
}
if($Stage -in 'All','Edit'){Invoke-QualityUnity 'FullEdit' @('-runTests','-testPlatform','EditMode') $false $true}
if($Stage -in 'All','Play'){Invoke-QualityUnity 'FullPlay' @('-runTests','-testPlatform','PlayMode') $false $true}
if($Stage -in 'All','Native'){
    Invoke-QualityUnity 'Native' @('-runTests','-testPlatform','PlayMode','-testFilter','QualityPassPlayModeTests.NativeBilingualCardsFitAllThreeResolutionsAndAllAcquisitionEvolutionStates;CampaignStagesPlayModeTests.NativeAuthoredDistrictStructureVisualSmoke;CampaignStagesPlayModeTests.NativeCampaignIntroCombatMinimapAndOutroVisualSmoke;PlayerAppearanceAuditPlayModeTests.NativeCharacterAndSkinSelectionPortraitsRenderWithoutMutatingTheProfile;CombatMusicPlayModeTests.NativeAudioClockTransitionsFromIntroAndKeepsBodyLoopingWhilePaused;ContentCollectionVisualPlayModeTests.NativeCollectionPagesFitAndPreserveProgress;JoseonRelicVisualPlayModeTests.NativeRelicCardsAndEffectsVisualSmoke;UpgradeCardPresentationPlayModeTests.NativeCaptureSelectionCardsInKoreanEnglishAndSixEvolutionLayout') $true $true
}
if($Stage -in 'All','Capture'){
    Invoke-QualityUnity 'Actors-Baseline' @('-quit','--quality-baseline','-executeMethod','Joseon.Editor.PlayerAppearanceAuditBuilder.CaptureQualityBaselineFromCommandLine')
    Invoke-QualityUnity 'Actors' @('-quit','-executeMethod','Joseon.Editor.PlayerAppearanceAuditBuilder.CaptureQualityFromCommandLine')
    Invoke-QualityUnity 'Content' @('-quit','-executeMethod','Joseon.Editor.ContentVisualAuditBuilder.CaptureQualityFromCommandLine')
}
if($Stage -in 'All','Build'){Invoke-QualityUnity 'Build' @('-quit','-executeMethod','Joseon.Editor.PrototypeWindowsBuild.BuildFromCommandLine')}
if($Stage -in 'All','Stress'){
    foreach($qualityMode in 'Land','Naval'){
        foreach($qualityRevision in 'Baseline','After'){
            $qualityName="Stress-$qualityMode-$qualityRevision"
            $qualityArgs=@('--quality-stress','--quality-report',"$qualityRoot\$qualityName.json",'--quality-duration','60','-logFile',"$qualityRoot\$qualityName.log")
            if($qualityMode -eq 'Naval'){$qualityArgs+='--quality-naval'}
            if($qualityRevision -eq 'Baseline'){$qualityArgs+='--quality-baseline'}
            $qualityStarted=[DateTime]::UtcNow
            Write-Output "Starting $qualityName"
            $qualityProcess=Start-Process -FilePath C:\josun\Build\Windows\JoseonPrototype.exe -ArgumentList $qualityArgs -WindowStyle Hidden -PassThru
            $qualityProcess.WaitForExit()
            $qualityFile=Get-Item -LiteralPath "$qualityRoot\$qualityName.json"
            if($qualityFile.LastWriteTimeUtc -lt $qualityStarted.AddSeconds(-2)){throw 'Stale stress result'}
            $qualityResult=Get-Content -LiteralPath $qualityFile.FullName -Raw | ConvertFrom-Json
            if($qualityProcess.ExitCode -ne 0 -or $qualityResult.errors -gt 0 -or $qualityResult.sampledFrames -lt 300){throw "$qualityName failed"}
            Write-Output "$qualityName fps=$($qualityResult.fps) p95=$($qualityResult.p95Ms) CPU=$($qualityResult.cpuP95Ms) GPU=$($qualityResult.gpuP95Ms)"
        }
    }
}
