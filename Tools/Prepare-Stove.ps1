param(
    [ValidatePattern('^[a-zA-Z0-9-]+$')][string]$Label = (Get-Date -Format 'yyyyMMdd-HHmmss'),
    [switch]$VerifyOnly
)
# Offline staging only. Never starts an uploader or reads store credentials.
$ErrorActionPreference='Stop'
$project=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$raw=Join-Path $project 'Build/STOVE/Raw-Joseon'
$report=Join-Path $project 'Reports/STOVE'
$dest=Join-Path $project "Build/STOVE/Upload/$Label"
$manifest=Join-Path $report "$Label-files.csv"
$stamp=Join-Path $report "$Label-build.txt"
$build=if ($VerifyOnly) { Get-Content -LiteralPath $stamp -Encoding utf8 } else { Get-Content -LiteralPath (Join-Path $report 'Build.txt') -Encoding utf8 }
if ($build[0] -ne 'STOVE' -or $build[1] -ne 'StandaloneWindows64' -or $build[2] -ne 'None') { throw 'Unexpected build profile' }
$data='Joseon_Data'
$required=@('Joseon.exe','UnityPlayer.dll','UnityCrashHandler64.exe',"$data/app.info","$data/boot.config",
    "$data/level0","$data/level1","$data/Managed/Joseon.Gameplay.dll","$data/Managed/Joseon.Core.dll",
    "$data/StreamingAssets/aa/settings.json","$data/StreamingAssets/ThirdPartyNotices/Art-Audio-Credits.txt",
    "$data/StreamingAssets/ThirdPartyNotices/RobotoMono-LICENSE.txt","$data/StreamingAssets/ThirdPartyNotices/Unity-Package-Notices.txt",
    'MonoBleedingEdge/EmbedRuntime/mono-2.0-bdwgc.dll')
function Test-StoveFiles([string]$folder) {
    foreach ($name in $required) {
        $item=Get-Item -LiteralPath (Join-Path $folder $name)
        if (!$item.Length) { throw "Empty file $name" }
    }
    $dll=Join-Path $folder "$data/Managed/Joseon.Gameplay.dll"
    $identifiers=[Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($dll))
    if ($identifiers -cmatch '(EntryRoundTripProbe|StartDenseReleaseSample|RunFieldTrial)\x00') { throw 'Diagnostics present' }
    $app=Get-Content -LiteralPath (Join-Path $folder "$data/app.info") -Encoding utf8
    if ($app[0] -cne $build[3] -or $app[1] -cne $build[4]) { throw 'Player identity mismatch' }
    if (Select-String -LiteralPath (Join-Path $folder "$data/boot.config") -Pattern 'wait-for-native-debugger=1|player-connection-debug=1' -Quiet) { throw 'Debug player' }
    if (!(Select-String -LiteralPath (Join-Path $folder "$data/boot.config") -Pattern "^build-guid=$($build[7])$" -Quiet)) { throw 'Player build GUID mismatch' }
    $file=[IO.File]::OpenRead((Join-Path $folder 'Joseon.exe'))
    try {
        $reader=[IO.BinaryReader]::new($file)
        $file.Position=60
        $file.Position=$reader.ReadUInt32()
        if ($reader.ReadUInt32() -ne 17744 -or $reader.ReadUInt16() -ne 34404) { throw 'Expected Windows x64 PE' }
    } finally { $file.Dispose() }
}
function Get-StoveManifest([string]$folder) {
    foreach ($file in Get-ChildItem -LiteralPath $folder -Recurse -Force -File | Sort-Object FullName) {
        $name=$file.FullName.Substring($folder.Length+1).Replace('\','/')
        if ($folder -eq $raw -and ($name -split '/')[0] -notin $items) { continue }
        if ($name -match 'DoNotShip|\.pdb$|\.dmp$|\.log$|\.bak$|\.tmp$|\.key$|\.pfx$|\.pem$|steam_appid|steam_api|steamworks|/profile[^/]*\.json$|/Editor/|/\.git/|DrmCheckerV3|OwnershipSDK|BaseSDK\.dll') { throw "Review unexpected file $name" }
        if ($name -match '\.exe$' -and $name -notin 'Joseon.exe','UnityCrashHandler64.exe') { throw "Unexpected executable $name" }
        [pscustomobject]@{Path=$name;Bytes=$file.Length;SHA256=(Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash}
    }
}
if (!$VerifyOnly) {
    if ((Test-Path -LiteralPath $dest) -or (Test-Path -LiteralPath $manifest) -or (Test-Path -LiteralPath $stamp)) { throw 'Use a new label or -VerifyOnly' }
    Test-StoveFiles $raw
    $items='Joseon.exe','UnityCrashHandler64.exe','UnityPlayer.dll','MonoBleedingEdge','D3D12',$data
    $source=Get-StoveManifest $raw | Where-Object {($_.Path -split '/')[0] -in $items}
    [void][IO.Directory]::CreateDirectory($dest)
    foreach ($entry in $source) {
        $target=Join-Path $dest $entry.Path
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
        [IO.File]::Copy((Join-Path $raw $entry.Path),$target,$false)
    }
    $source | Export-Csv -LiteralPath $manifest -Encoding UTF8 -NoTypeInformation
    $build | Set-Content -LiteralPath $stamp -Encoding UTF8
}
Test-StoveFiles $dest
$expected=Import-Csv -LiteralPath $manifest -Encoding utf8
$actual=Get-StoveManifest $dest
if (Compare-Object $expected $actual -Property Path,SHA256 -CaseSensitive) { throw 'Payload differs from manifest' }
$bytes=($actual|Measure-Object Bytes -Sum).Sum
Write-Output "Verified $($actual.Count) files, $bytes bytes in $dest"
