$ErrorActionPreference = 'Stop'
$taskProject = 'C:\josun'
$taskUnity = 'C:\josun\UnityEditor\6000.3.13f1\Editor\Unity.exe'
$taskReports = 'C:\josun\Reports\StageMusic_20261023'
function Invoke-MusicStage([string]$taskLabel, [string[]]$taskOptions, [string]$taskResult = '', [bool]$taskNative = $false) {
    Write-Output "Starting $taskLabel"
    $taskStarted = [DateTime]::UtcNow
    $taskBase = @('-projectPath', $taskProject)
    if (-not $taskNative) { $taskBase += '-batchmode' }
    $taskRun = Start-Process -FilePath $taskUnity -ArgumentList ($taskBase + $taskOptions) -WindowStyle Hidden -PassThru
    $taskRun.WaitForExit()
    if ($taskRun.ExitCode -ne 0) { throw "$taskLabel failed with exit code $($taskRun.ExitCode)" }
    if ($taskResult) {
        $taskFile = Get-Item -LiteralPath $taskResult
        if ($taskFile.LastWriteTimeUtc -lt $taskStarted.AddSeconds(-2)) { throw "$taskLabel produced no fresh results" }
        [xml]$taskXml = Get-Content -LiteralPath $taskResult -Raw
        $taskSuite = $taskXml.'test-run'
        if ([int]$taskSuite.failed -ne 0 -or [int]$taskSuite.passed -lt 1) { throw "$taskLabel has failures: $($taskSuite.failed)" }
        Write-Output "$taskLabel passed=$($taskSuite.passed) skipped=$($taskSuite.skipped)"
    }
    Write-Output "Completed $taskLabel"
}
Invoke-MusicStage 'Apply' @('-quit','-executeMethod','Joseon.Editor.StageMusicRevisionBuilder.ApplyFromCommandLine','-logFile',"$taskReports\Apply.log")
Invoke-MusicStage 'EditMode' @('-runTests','-testPlatform','EditMode','-testResults',"$taskReports\EditMode.xml",'-logFile',"$taskReports\EditMode.log") "$taskReports\EditMode.xml"
Invoke-MusicStage 'PlayMode' @('-runTests','-testPlatform','PlayMode','-testResults',"$taskReports\PlayMode.xml",'-logFile',"$taskReports\PlayMode.log") "$taskReports\PlayMode.xml"
Invoke-MusicStage 'Native music playback' @('-runTests','-testPlatform','PlayMode','-testFilter','Joseon.Core.Tests.CombatMusicPlayModeTests.NativeAudioClockTransitionsFromIntroAndKeepsBodyLoopingWhilePaused','-testResults',"$taskReports\Native.xml",'-logFile',"$taskReports\Native.log") "$taskReports\Native.xml" $true
Invoke-MusicStage 'Windows build' @('-quit','-executeMethod','Joseon.Editor.StageMusicRevisionBuilder.BuildFromCommandLine','-logFile',"$taskReports\Build.log")
Write-Output 'Stage music verification and Windows build complete.'
