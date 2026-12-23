$ErrorActionPreference = 'Stop'
$taskProject = 'C:\josun'
$taskUnity = 'C:\josun\UnityEditor\6000.3.13f1\Editor\Unity.exe'

function Invoke-UnityStage([string]$taskLabel, [string[]]$taskOptions, [string]$taskResult = '') {
    Write-Output "Starting $taskLabel"
    $taskStarted = [DateTime]::UtcNow
    $taskRun = Start-Process -FilePath $taskUnity -ArgumentList (@('-batchmode', '-projectPath', $taskProject) + $taskOptions) -WindowStyle Hidden -PassThru -Wait
    if ($taskRun.ExitCode -ne 0) { throw "$taskLabel failed with exit code $($taskRun.ExitCode)" }
    if ($taskResult) {
        $taskFile = Get-Item -LiteralPath $taskResult
        if ($taskFile.LastWriteTimeUtc -lt $taskStarted.AddSeconds(-2)) { throw "$taskLabel did not produce fresh test results" }
        [xml]$taskXml = Get-Content -LiteralPath $taskResult -Raw
        $taskSuite = $taskXml.'test-run'
        if ([int]$taskSuite.failed -ne 0 -or [int]$taskSuite.passed -lt 1) { throw "$taskLabel has test failures: $($taskSuite.failed)" }
        Write-Output "$taskLabel passed=$($taskSuite.passed) skipped=$($taskSuite.skipped)"
    }
    Write-Output "Completed $taskLabel"
}

Invoke-UnityStage 'Apply' @('-quit', '-executeMethod', 'Joseon.Editor.StandardCampaignBalanceBuilder.ApplyFromCommandLine', '-logFile', 'C:\josun\Reports\Standard_Balance_Apply_Final.log')
Invoke-UnityStage 'EditMode' @('-runTests', '-testPlatform', 'EditMode', '-testResults', 'C:\josun\Reports\Standard_Balance_EditMode_Final.xml', '-logFile', 'C:\josun\Reports\Standard_Balance_EditMode_Final.log') 'C:\josun\Reports\Standard_Balance_EditMode_Final.xml'
Invoke-UnityStage 'PlayMode' @('-runTests', '-testPlatform', 'PlayMode', '-testResults', 'C:\josun\Reports\Standard_Balance_PlayMode_Final.xml', '-logFile', 'C:\josun\Reports\Standard_Balance_PlayMode_Final.log') 'C:\josun\Reports\Standard_Balance_PlayMode_Final.xml'
Invoke-UnityStage 'Windows build' @('-quit', '-executeMethod', 'Joseon.Editor.StandardCampaignBalanceBuilder.BuildFromCommandLine', '-logFile', 'C:\josun\Reports\Standard_Balance_Windows_Build.log')
Write-Output 'Standard campaign balance verification and build complete.'
