param([ValidateSet('Apply','Tests','Native','Build','All')][string]$Stage = 'All')
$ErrorActionPreference = 'Stop'
$taskRoot = 'C:\josun\Reports\JoseonRelics_20261023'
New-Item -ItemType Directory -Path $taskRoot -Force | Out-Null
function Invoke-RelicStage([string]$Name, [string[]]$Options, [bool]$Native = $false, [bool]$Test = $false) {
    Write-Output "Starting $Name"
    $taskStarted = [DateTime]::UtcNow
    $taskArgs = @('-projectPath','C:\josun','-logFile',"$taskRoot\$Name.log")
    if (-not $Native) { $taskArgs += '-batchmode' }
    if ($Test) { $taskArgs += @('-testResults',"$taskRoot\$Name.xml") }
    $taskProcess = Start-Process -FilePath 'C:\josun\UnityEditor\6000.3.13f1\Editor\Unity.exe' -ArgumentList ($taskArgs + $Options) -WindowStyle Hidden -PassThru
    $taskProcess.WaitForExit()
    if ($taskProcess.ExitCode -ne 0) { throw "$Name failed: $($taskProcess.ExitCode)" }
    if ($Test) {
        $taskFile = Get-Item -LiteralPath "$taskRoot\$Name.xml"
        if ($taskFile.LastWriteTimeUtc -lt $taskStarted.AddSeconds(-2)) { throw 'Stale test result' }
        [xml]$taskResult = Get-Content -LiteralPath $taskFile.FullName -Raw
        if ([int]$taskResult.'test-run'.failed -gt 0 -or [int]$taskResult.'test-run'.passed -lt 1) { throw "$Name test failure" }
        Write-Output "$Name passed=$($taskResult.'test-run'.passed) skipped=$($taskResult.'test-run'.skipped)"
    }
    Write-Output "Completed $Name"
}
if ($Stage -in 'All','Apply') {
    Invoke-RelicStage 'Apply' @('-quit','-executeMethod','Joseon.Editor.JoseonRelicExpansionBuilder.ApplyFromCommandLine')
    Invoke-RelicStage 'Balance' @('-quit','-executeMethod','Joseon.Editor.ZeroExternalBalanceRevisionBuilder.ApplyFromCommandLine')
}
if ($Stage -in 'All','Tests') {
    Invoke-RelicStage 'EditMode' @('-runTests','-testPlatform','EditMode') $false $true
    Invoke-RelicStage 'PlayMode' @('-runTests','-testPlatform','PlayMode') $false $true
}
if ($Stage -in 'All','Native') {
    Invoke-RelicStage 'Native' @('-runTests','-testPlatform','PlayMode','-testFilter','Joseon.Gameplay.PlayModeTests.ContentCollectionVisualPlayModeTests.NativeCollectionPagesFitAndPreserveProgress;Joseon.Gameplay.PlayModeTests.JoseonRelicVisualPlayModeTests.NativeRelicCardsAndEffectsVisualSmoke') $true $true
}
if ($Stage -in 'All','Build') { Invoke-RelicStage 'Build' @('-quit','-executeMethod','Joseon.Editor.PrototypeWindowsBuild.BuildFromCommandLine') }
