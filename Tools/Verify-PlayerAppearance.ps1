$ErrorActionPreference = 'Stop'
$taskProject = 'C:\josun'
$taskUnity = 'C:\josun\UnityEditor\6000.3.13f1\Editor\Unity.exe'
$taskReport = 'C:\josun\Reports\PlayerAppearance_20261023'
function Invoke-AppearanceStage([string]$taskLabel, [string[]]$taskOptions, [string]$taskResult = '', [bool]$taskNative = $false) {
    Write-Output "Starting $taskLabel"
    $taskStarted = [DateTime]::UtcNow
    $taskBase = @('-projectPath', $taskProject)
    if (-not $taskNative) { $taskBase += '-batchmode' }
    $taskProcess = Start-Process -FilePath $taskUnity -ArgumentList ($taskBase + $taskOptions) -WindowStyle Hidden -PassThru
    $taskProcess.WaitForExit()
    if ($taskProcess.ExitCode -ne 0) { throw "$taskLabel failed with exit code $($taskProcess.ExitCode)" }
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
Invoke-AppearanceStage 'Updated visual captures' @('-quit','-executeMethod','Joseon.Editor.PlayerAppearanceAuditBuilder.CaptureAfterFromCommandLine','-logFile',"$taskReport\CaptureAfter.log")
Invoke-AppearanceStage 'EditMode regression' @('-runTests','-testPlatform','EditMode','-testResults',"$taskReport\EditMode.xml",'-logFile',"$taskReport\EditMode.log") "$taskReport\EditMode.xml"
Invoke-AppearanceStage 'PlayMode regression' @('-runTests','-testPlatform','PlayMode','-testResults',"$taskReport\PlayMode.xml",'-logFile',"$taskReport\PlayMode.log") "$taskReport\PlayMode.xml"
Invoke-AppearanceStage 'Native character UI' @('-runTests','-testPlatform','PlayMode','-testFilter','Joseon.Gameplay.PlayModeTests.PlayerAppearanceAuditPlayModeTests.NativeCharacterAndSkinSelectionPortraitsRenderWithoutMutatingTheProfile','-testResults',"$taskReport\Native.xml",'-logFile',"$taskReport\Native.log") "$taskReport\Native.xml" $true
Invoke-AppearanceStage 'Windows build' @('-quit','-executeMethod','Joseon.Editor.PrototypeWindowsBuild.BuildFromCommandLine','-logFile',"$taskReport\Build.log")
Write-Output 'Player appearance audit verification and Windows build complete.'
