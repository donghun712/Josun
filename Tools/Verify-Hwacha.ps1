param([ValidateSet('Apply','Tests','Native','Build','All')][string]$Stage = 'All')
$ErrorActionPreference = 'Stop'
$taskRoot = 'C:\josun\Reports\Hwacha_20261024'
New-Item -ItemType Directory -Path $taskRoot -Force | Out-Null
function Invoke-HwachaStage([string]$Name, [string[]]$Options, [bool]$Native = $false, [bool]$Test = $false) {
    $taskStarted = [DateTime]::UtcNow
    $taskArgs = @('-projectPath','C:\josun','-logFile',"$taskRoot\$Name.log")
    if (-not $Native) { $taskArgs += '-batchmode' }
    if ($Test) { $taskArgs += @('-testResults',"$taskRoot\$Name.xml") }
    Write-Output "Starting $Name"
    $taskProcess = Start-Process -FilePath 'C:\josun\UnityEditor\6000.3.13f1\Editor\Unity.exe' -ArgumentList ($taskArgs + $Options) -WindowStyle Hidden -PassThru
    $taskProcess.WaitForExit()
    if ($taskProcess.ExitCode -ne 0) { throw "$Name failed: $($taskProcess.ExitCode)" }
    if ($Test) {
        $taskFile = Get-Item -LiteralPath "$taskRoot\$Name.xml"
        if ($taskFile.LastWriteTimeUtc -lt $taskStarted.AddSeconds(-2)) { throw 'Stale test result' }
        [xml]$taskResult = Get-Content -LiteralPath $taskFile.FullName -Raw
        if ([int]$taskResult.'test-run'.failed -gt 0 -or [int]$taskResult.'test-run'.passed -lt 1) { throw "$Name test failure" }
        Write-Output "$Name passed=$($taskResult.'test-run'.passed)"
    }
    Write-Output "Completed $Name"
}
if ($Stage -in 'All','Apply') { Invoke-HwachaStage 'Apply' @('-quit','-executeMethod','Joseon.Editor.JoseonRelicExpansionBuilder.ApplyHwachaFromCommandLine') }
if ($Stage -in 'All','Tests') {
    Invoke-HwachaStage 'EditMode' @('-runTests','-testPlatform','EditMode','-testFilter','Joseon.Core.Tests.HistoricalItemIconRevisionTests;Joseon.Core.Tests.InterfaceMotionRevisionTests;Joseon.Core.Tests.JoseonRelicExpansionTests;Joseon.Core.Tests.WeaponCollectionTests;Joseon.Core.Tests.MotionSkinTemplateTests;Joseon.Core.Tests.SkinIntegrationTests;Joseon.Core.Tests.UpgradeCardPresentationTests') $false $true
}
if ($Stage -in 'All','Native') {
    Invoke-HwachaStage 'Native' @('-runTests','-testPlatform','PlayMode','-testFilter','Joseon.Gameplay.PlayModeTests.ContentCollectionVisualPlayModeTests.NativeCollectionPagesFitAndPreserveProgress;Joseon.Gameplay.PlayModeTests.JoseonRelicVisualPlayModeTests.NativeRelicCardsAndEffectsVisualSmoke') $true $true
}
if ($Stage -in 'All','Build') { Invoke-HwachaStage 'Build' @('-quit','-executeMethod','Joseon.Editor.PrototypeWindowsBuild.BuildFromCommandLine') }
