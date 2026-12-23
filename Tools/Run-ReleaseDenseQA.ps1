param(
    [Parameter(Mandatory)][ValidateSet('Build','Preview','BossCapture','Measure','Natural','Fixed','FixedLong','Cold','Entry','Land','Sea','Tests','PlayTests','Flow','Bench','Regression','AllPlay','SaveTests','NativeChecks','Budget','Output')][string]$Mode,
    [Parameter(Mandatory)][ValidatePattern('^[a-zA-Z0-9-]+$')][string]$Label,
    [switch]$Candidate,
    [switch]$TwoCpu,
    [switch]$LandOnly,
    [switch]$EncounterCheck,
    [switch]$ChoiceReview,
    [switch]$ReviewCapture,
    [switch]$Finale,
    [switch]$HardwareCheck,
    [switch]$VisualSuite,
    [switch]$Shipping,
    [switch]$Stove,
    [switch]$TraceRoutes,
    [switch]$LocalTest,
    [switch]$RelicReview
)
$ErrorActionPreference = 'Stop'
if (($Finale -or $HardwareCheck) -and (!$ReviewCapture -or $Mode -ne 'Output' -or ($Finale -and $HardwareCheck))) { throw 'Choose one review scenario with -ReviewCapture -Mode Output' }
if ($Stove -and ($Mode -ne 'Build' -or $Candidate -or $LocalTest -or $Shipping)) { throw 'Stove requires a separate Build' }
if ($ChoiceReview -and $Mode -ne 'Output') { throw 'ChoiceReview requires Output' }
if ($VisualSuite -and ($Mode -ne 'NativeChecks' -or $EncounterCheck -or $RelicReview)) { throw 'VisualSuite requires a standalone NativeChecks run' }
if ($LandOnly -and $Mode -ne 'FixedLong') { throw 'LandOnly requires FixedLong' }
if ($EncounterCheck -and $Mode -ne 'NativeChecks') { throw 'EncounterCheck requires NativeChecks' }
if ($RelicReview -and $Mode -ne 'NativeChecks') { throw 'RelicReview requires NativeChecks' }
if ($LocalTest -and ($Mode -ne 'Build' -or $Candidate -or $Shipping)) {throw 'LocalTest requires a separate Build'}
if ($TraceRoutes -and $Mode -ne 'Fixed') { throw 'TraceRoutes requires Fixed' }
if ($TwoCpu -and $Mode -ne 'Budget' -and !$HardwareCheck) { throw 'TwoCpu requires Budget or HardwareCheck' }
if ($Shipping -and ($Mode -ne 'Build' -or $Candidate)) { throw 'Shipping requires a standalone Build' }
$project = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$reports = Join-Path $project 'Reports/ReleaseDenseTrips'
[void][IO.Directory]::CreateDirectory($reports)
$log = Join-Path $reports "$Mode-$Label.log"
$editor = Join-Path $project 'UnityEditor/6000.3.13f1/Editor/Unity.exe'
if ($Mode -eq 'Build') {
    $program = $editor
    $arguments = "-batchmode -nographics -quit -projectPath `"$project`" -executeMethod Joseon.Editor.PrototypeWindowsBuild.BuildRelease"
    if ($Candidate) { $arguments += ' -qa-candidate' }
    if ($ReviewCapture) { $arguments += ' -capture-store' }
    if ($Stove) { $arguments += ' -stove-release' } elseif ($LocalTest) { $arguments += ' -local-playtest' } elseif ($Shipping) { $arguments += ' -shipping' } else { $arguments += ' -diagnostics' }
} elseif ($Mode -eq 'Preview') {
    $program = $editor
    $arguments = "-batchmode -force-d3d11 -quit -projectPath `"$project`" -executeMethod Joseon.Editor.CampaignMapPolishBuilder.RenderFinalePreview"
} elseif ($Mode -eq 'NativeChecks') {
    $program=$editor
    $filter='CombatMusicPlayModeTests.NativeAudioClockTransitions;CombatMusicPlayModeTests.NativeRecordCrowded;CampaignStagesPlayModeTests.NativeAuthoredDistrict;CampaignStagesPlayModeTests.NativeCampaignIntro;ContentCollectionVisualPlayModeTests.NativeCollectionPages;FrontendPortraitPlayModeTests.NativeNewSelection;JoseonRelicVisualPlayModeTests.NativeRelicCards;PlayerAppearanceAuditPlayModeTests.NativeCharacterAndSkin;QualityPassPlayModeTests.NativeBilingual'
    if ($RelicReview) { $filter='JoseonRelicVisualPlayModeTests.NativeRelicCardsAndEffectsVisualSmoke' }
    if ($EncounterCheck) { $filter='CombatMusicPlayModeTests.NativeEncounter;CombatMusicPlayModeTests.NativeAudioClockTransitions;CombatMusicPlayModeTests.NativeRecordCrowded' }
    if ($VisualSuite) {
        $filter += ';CombatMusicPlayModeTests.NativeEncounter;CampaignStagesPlayModeTests.CaptureSixFinaleIntroductions;FrontendPresentationPlayModeTests.CompareNumberDensityInFinalWave;FrontendPresentationPlayModeTests.Native;UpgradeCardPresentationPlayModeTests.NativeCaptureSelection'
    }
    $arguments = "-force-d3d11 -projectPath `"$project`" -runTests -testPlatform PlayMode -testFilter $filter -testResults `"$reports/$Mode-$Label.xml`""
    if ($VisualSuite) { $arguments += ' --encounter-review -capture-chapter-finales --visual-suite' }
    elseif ($EncounterCheck) { $arguments += ' --encounter-review' }
    else { $arguments += ' --mix-r9' }
} elseif ($Mode -eq 'Flow') {
    $program = $editor
    $arguments = "-force-d3d11 -capture-interface-flow --capture-interface-flow -projectPath `"$project`" -runTests -testPlatform PlayMode -testFilter FrontendPresentationPlayModeTests -testResults `"$reports/$Mode-$Label.xml`""
} elseif ($Mode -eq 'BossCapture') {
    $program = $editor
    $arguments = "-force-d3d11 -capture-chapter-finales -projectPath `"$project`" -runTests -testPlatform PlayMode -testFilter CampaignStagesPlayModeTests.CaptureSixFinaleIntroductions;UpgradeCardPresentationPlayModeTests.NativeCaptureSelectionCardsInKoreanEnglishAndSixEvolutionLayout -testResults `"$reports/$Mode-$Label.xml`""
} elseif ($Mode -in 'Measure','Natural','Fixed','FixedLong','Cold','Entry','Land','Sea','Budget','Output') {
    $folder = if ($Candidate) { 'Build/Candidate' } else { 'Build/Release' }
    if ($ReviewCapture) { $folder = 'Build/ReviewPlayer' }
    $program = Join-Path $project "$folder/Joseon.exe"
    $arguments = '--entry-roundtrips --dense-release -force-d3d11 -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -nologsplash'
    if ($Mode -eq 'Cold') { $arguments += ' --cold-entry-only' }
    if ($Mode -eq 'Budget') { $arguments += ' --check-budget' }
    if ($Mode -eq 'Output') { $arguments += ' --profile-output' }
    if ($ChoiceReview) { $arguments += ' --choice-review' }
    if ($ReviewCapture) { $arguments += ' --natural-roundtrips --stove-review' }
    if ($Finale) { $arguments += ' --finale' }
    if ($HardwareCheck) { $arguments += ' --hardware-check' }
    if ($TwoCpu) { $arguments += ' -job-worker-count 2 --qa-two-cpu' }
    if ($Mode -eq 'Natural') { $arguments += ' --natural-roundtrips' }
    if ($Mode -in 'Fixed','FixedLong') { $arguments += ' --fixed-roster' }
    if ($TraceRoutes) { $arguments += ' --trace-routes' }
    if ($Mode -eq 'FixedLong') { $arguments += ' --natural-roundtrips' }
    if ($LandOnly) { $arguments += ' --land-only' }
    if ($Mode -in 'Entry','Land','Sea') { $arguments += " --field-trial --trial-$Mode" }
} else {
    $program = $editor
    $suite = 'EditMode'
    $filter = 'FullPlayerMotionTests;NavalShipVisualRevisionTests;RoyalDignityDamageNumberTests;CampaignFactionArtTests;MotionSoundPolishTests;FrontendPortraitTests;FrontendPresentationTests;CampaignStagesTests;CampaignMapPolishTests;MetaProgressionTests;AdditiveBalanceTests;BalanceTestStageTests;RoyalAuraBalanceTests;StandardCampaignBalanceTests;WaveBalanceAnalyzerTests'
    if ($Mode -eq 'PlayTests') {
        $suite = 'PlayMode'
        $filter = 'MotionSoundPolishPlayModeTests;MotionSkinTemplatePlayModeTests;FrontendPresentationPlayModeTests.SceneCoverDebouncesLaunchAndReturnsFromPausedRun;CampaignStagesPlayModeTests.AllThirtyStagesLoadDistinctDataSpawnOfficersClearAndPersistNextUnlock;CampaignStagesPlayModeTests.AllSixClimaxBossesEmitTheirConfiguredVolleyAndChangePhase;CampaignStagesPlayModeTests.AllAuthoredDistrictsKeepCollisionSpawnsAndChunkReuseStable;NavalCombatRevisionPlayModeTests;SwordEvolutionBranchPlayModeTests;FusionRevisionPlayModeTests;MeleeReachPlayModeTests;GuaranteedEvolutionPlayModeTests;OwnedFirstChoicePlayModeTests;RoyalAuraBalancePlayModeTests;SaingeomAlternatingStrikePlayModeTests;StandardCampaignBalancePlayModeTests;WeaponCollectionPlayModeTests;WihwadoTutorialPlayModeTests;AdditiveBalancePlayModeTests'
    }
    if ($Mode -eq 'PlayTests') {
        $filter += ';BalanceTestStagePlayModeTests;CombatPrototypePlayModeTests.ImjinUnlockedProfile_BothHistoricalWeaponsEnterUpgradeCatalog;CombatPrototypePlayModeTests.Tutorial_StrongBuildPreviewDoesNotPersistIntoNormalRun;CombatPrototypePlayModeTests.Campaign_ClearPersistsAndUnlocksNextStage;R4ProfileIsolationTests'
        $filter += ';CampaignStagesPlayModeTests.WaveRoster;RoyalDignityDamageNumberPlayModeTests;JoseonRelicPlayModeTests'
        $filter += ';QualityPassPlayModeTests.CrowdedVisualBudget;QualityPassPlayModeTests.AtmosphereAndSharedAudio'
    }
    if ($Mode -eq 'Regression') {
        $filter = ((Get-ChildItem -LiteralPath 'Assets/_Project/Tests/EditMode' -Filter '*Tests.cs').BaseName -join ';')
    }
    if ($Mode -eq 'SaveTests') {
        $suite='PlayMode'
        $filter='SpiritFlamePlayModeTests;R4ProfileIsolationTests;WeaponCollectionPlayModeTests'
    }
    if ($Mode -eq 'AllPlay') {
        $suite='PlayMode'
        $filter=((Get-ChildItem -LiteralPath 'Assets/_Project/Tests/PlayMode' -Filter '*Tests.cs').BaseName -join ';')
    }
    if ($Mode -eq 'Bench') { $filter = 'R4BattleBench'; $suite = 'PlayMode' }
    $arguments = "-batchmode -projectPath `"$project`" -runTests -testPlatform $suite -testFilter $filter -testResults `"$reports/$Mode-$Label.xml`""
}
if ($Mode -eq 'Bench') { $arguments += " -nographics --bench-id $Label" }
# The private Win32 desktop is never made the input desktop. SW_HIDE alone
# cannot guarantee this for a graphics player that creates its own HWND.
Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
public static class ReleaseQaDesktop {
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
    struct StartupInfo {
        public int size; public string reserved, desktop, title;
        public int x,y,width,height,xChars,yChars,fill,flags;
        public short show, reservedSize; public IntPtr reservedPtr, input, output, error;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct ProcessInfo { public IntPtr process,thread; public int pid,tid; }
    [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern IntPtr CreateDesktop(string name, IntPtr device, IntPtr mode, uint flags, uint access, IntPtr security);
    [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr handle);
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern bool CreateProcess(string path, StringBuilder command, IntPtr ps, IntPtr ts, bool inherit,
        uint flags, IntPtr environment, string cwd, ref StartupInfo startup, out ProcessInfo process);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
    [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr process, out int code);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    public static int Run(string exe, string args, string cwd) {
        var name = "JoseonReleaseQA_" + Guid.NewGuid().ToString("N");
        var desktop = CreateDesktop(name,IntPtr.Zero,IntPtr.Zero,0,0x00ff,IntPtr.Zero);
        if (desktop == IntPtr.Zero) throw new Win32Exception();
        try {
            var startup = new StartupInfo { size = Marshal.SizeOf(typeof(StartupInfo)), desktop = name };
            ProcessInfo process;
            if (!CreateProcess(exe,new StringBuilder("\"" + exe + "\" " + args),IntPtr.Zero,IntPtr.Zero,false,
                0,IntPtr.Zero,cwd,ref startup,out process)) throw new Win32Exception();
            CloseHandle(process.thread);
            try {
                Console.WriteLine("Private desktop " + name + ", process " + process.pid);
                if(args.Contains("--qa-two-cpu")) {
                    using(var child=System.Diagnostics.Process.GetProcessById((int)process.pid)) {
                        child.ProcessorAffinity=new IntPtr(3);
                        Console.WriteLine("QA child affinity mask: "+child.ProcessorAffinity);
                    }
                }
                if (WaitForSingleObject(process.process,0xffffffff) != 0) throw new Win32Exception();
                int result; if (!GetExitCodeProcess(process.process,out result)) throw new Win32Exception();
                return result;
            } finally { CloseHandle(process.process); }
        } finally { CloseDesktop(desktop); }
    }
}
'@
exit [ReleaseQaDesktop]::Run($program, "$arguments -logFile `"$log`"", $project)
