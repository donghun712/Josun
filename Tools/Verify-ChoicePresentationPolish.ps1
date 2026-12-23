$ErrorActionPreference = 'Stop'
$taskProject = 'C:\josun'
$taskUnity = 'C:\josun\UnityEditor\6000.3.13f1\Editor\Unity.exe'
function Invoke-ChoiceStage([string]$taskLabel, [string[]]$taskOptions, [string]$taskResult = '', [bool]$taskNative = $false) {
    Write-Output "Starting $taskLabel"
    $taskStarted = [DateTime]::UtcNow
    $taskBase = @('-projectPath', $taskProject)
    if (-not $taskNative) { $taskBase += '-batchmode' }
    $taskRun = Start-Process -FilePath $taskUnity -ArgumentList ($taskBase + $taskOptions) -WindowStyle Hidden -PassThru
    $taskRun.WaitForExit()
    if ($taskRun.ExitCode -ne 0) { throw "$taskLabel failed with exit code $($taskRun.ExitCode)" }
    if ($taskResult) {
        $taskFile = Get-Item -LiteralPath $taskResult
        if ($taskFile.LastWriteTimeUtc -lt $taskStarted.AddSeconds(-2)) { throw "$taskLabel did not produce fresh results" }
        [xml]$taskXml = Get-Content -LiteralPath $taskResult -Raw
        $taskSuite = $taskXml.'test-run'
        if ([int]$taskSuite.failed -ne 0 -or [int]$taskSuite.passed -lt 1) { throw "$taskLabel has failures: $($taskSuite.failed)" }
        Write-Output "$taskLabel passed=$($taskSuite.passed) skipped=$($taskSuite.skipped)"
    }
    Write-Output "Completed $taskLabel"
}
Invoke-ChoiceStage 'Apply' @('-quit','-executeMethod','Joseon.Editor.ChoicePresentationPolishBuilder.ApplyFromCommandLine','-logFile','C:\josun\Reports\Choice_Polish_Apply.log')
Invoke-ChoiceStage 'EditMode' @('-runTests','-testPlatform','EditMode','-testResults','C:\josun\Reports\Choice_Polish_EditMode.xml','-logFile','C:\josun\Reports\Choice_Polish_EditMode.log') 'C:\josun\Reports\Choice_Polish_EditMode.xml'
Invoke-ChoiceStage 'PlayMode' @('-runTests','-testPlatform','PlayMode','-testResults','C:\josun\Reports\Choice_Polish_PlayMode.xml','-logFile','C:\josun\Reports\Choice_Polish_PlayMode.log') 'C:\josun\Reports\Choice_Polish_PlayMode.xml'
Invoke-ChoiceStage 'Native card captures' @('-runTests','-testPlatform','PlayMode','-testFilter','Joseon.Gameplay.PlayModeTests.UpgradeCardPresentationPlayModeTests.NativeCaptureSelectionCardsInKoreanEnglishAndSixEvolutionLayout','-testResults','C:\josun\Reports\Choice_Polish_Native.xml','-logFile','C:\josun\Reports\Choice_Polish_Native.log') 'C:\josun\Reports\Choice_Polish_Native.xml' $true
Invoke-ChoiceStage 'Windows build' @('-quit','-executeMethod','Joseon.Editor.ChoicePresentationPolishBuilder.BuildFromCommandLine','-logFile','C:\josun\Reports\Choice_Polish_Windows_Build.log')
Write-Output 'Choice presentation polish verification complete.'
