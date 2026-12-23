param([ValidateSet('Import','Edit','Native','Build','All')][string]$Stage='All')
$ErrorActionPreference='Stop'
$portraitRoot='C:\josun\Reports\FrontendPortraits_20261103'
New-Item -ItemType Directory -Path $portraitRoot -Force | Out-Null
function Invoke-PortraitUnity([string]$Name,[string[]]$Options,[bool]$Native=$false,[bool]$Test=$false) {
    $portraitStarted=[DateTime]::UtcNow
    $portraitArgs=@('-projectPath','C:\josun','-logFile',"$portraitRoot\$Name.log")
    if(-not $Native){$portraitArgs+='-batchmode'}
    if($Test){$portraitArgs+=@('-testResults',"$portraitRoot\$Name.xml")}
    $portraitProcess=Start-Process -FilePath 'C:\josun\UnityEditor\6000.3.13f1\Editor\Unity.exe' -ArgumentList ($portraitArgs+$Options) -WindowStyle Hidden -PassThru
    $portraitProcess.WaitForExit()
    if($portraitProcess.ExitCode -ne 0){throw "$Name failed with $($portraitProcess.ExitCode)"}
    if($Test){
        $portraitFile=Get-Item -LiteralPath "$portraitRoot\$Name.xml"
        if($portraitFile.LastWriteTimeUtc -lt $portraitStarted.AddSeconds(-2)){throw "Stale $Name result"}
        [xml]$portraitResult=Get-Content -LiteralPath $portraitFile.FullName -Raw
        if([int]$portraitResult.'test-run'.failed -ne 0 -or [int]$portraitResult.'test-run'.passed -lt 1){throw "$Name tests failed"}
        Write-Output "$Name passed=$($portraitResult.'test-run'.passed) failed=$($portraitResult.'test-run'.failed)"
    }
    Write-Output "Completed $Name"
}
if($Stage -in 'All','Import'){Invoke-PortraitUnity 'Import' @('-quit','-executeMethod','Joseon.Editor.FrontendArtImportPolicy.ApplyFromCommandLine')}
if($Stage -in 'All','Edit'){Invoke-PortraitUnity 'Edit' @('-runTests','-testPlatform','EditMode','-testFilter','FrontendPortraitTests;FrontendPresentationTests;PlayerAppearanceAuditTests;CollectionFrontendRevisionTests') $false $true}
if($Stage -in 'All','Native'){Invoke-PortraitUnity 'Native' @('-runTests','-testPlatform','PlayMode','-testFilter','FrontendPortraitPlayModeTests;FrontendPresentationPlayModeTests;PlayerAppearanceAuditPlayModeTests;SkinIntegrationPlayModeTests') $true $true}
if($Stage -in 'All','Build'){Invoke-PortraitUnity 'Build' @('-quit','-executeMethod','Joseon.Editor.PrototypeWindowsBuild.BuildFromCommandLine')}
