param(
    [Parameter(Mandatory)][ValidatePattern('^[a-zA-Z0-9-]+$')][string]$Label,
    [uint32]$AppId=0,[uint32]$DepotId=0
)
$ErrorActionPreference='Stop'
if (($AppId -eq 0) -ne ($DepotId -eq 0) -or $AppId -eq 480) { throw 'Supply both assigned IDs, or neither for a template.' }
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$zip=Join-Path $root "Build/Joseon-Win64-$Label.zip"
if ((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash -ne ((Get-Content -LiteralPath "$zip.sha256" -Raw) -split '\s+')[0]) {throw 'Package hash mismatch'}
$dest=Join-Path $root "Build/SteamPreview/$Label"
if(Test-Path -LiteralPath $dest){throw "Choose a fresh label. Already exists $dest"}
$null=New-Item -ItemType Directory -Path $dest
$null=New-Item -ItemType Directory -Path (Join-Path $dest 'output')
Expand-Archive -LiteralPath $zip -DestinationPath (Join-Path $dest 'content')
if(!(Test-Path -LiteralPath (Join-Path $dest 'content/Joseon.exe'))){throw 'Missing game'}
$app=if($AppId){"$AppId"}else{'APP_ID'}
$depot=if($DepotId){"$DepotId"}else{'DEPOT_ID'}
$ext=if($AppId){'vdf'}else{'vdf.template'}
@"
"AppBuild"
{
    "AppID" "$app"
    "Desc" "Joseon Windows $Label"
    "Preview" "1"
    "ContentRoot" "./content"
    "BuildOutput" "./output"
    "Depots"
    {
        "$depot" "depot_windows.vdf"
    }
}
"@ | Set-Content (Join-Path $dest "app_build.$ext") -Encoding ascii
@"
"DepotBuild"
{
    "DepotID" "$depot"
    "FileMapping"
    {
        "LocalPath" "*"
        "DepotPath" "."
        "Recursive" "1"
    }
}
"@ | Set-Content (Join-Path $dest "depot_windows.$ext") -Encoding ascii
function Read-QuotedValues([string]$path,[string]$pattern){
    $line=(Select-String -LiteralPath (Join-Path $root $path) -Pattern $pattern).Line
    [regex]::Matches($line,'"([^"]+)"') | ForEach-Object {$_.Groups[1].Value}
}
$camp='Assets/_Project/Scripts/Gameplay/Prototype/PrototypeFrontendController.Camp.cs'
$ko=Read-QuotedValues $camp 'string\[\] goalsKo ='
$en=Read-QuotedValues $camp 'string\[\] goalsEn ='
$ids=Read-QuotedValues 'Assets/_Project/Scripts/Gameplay/Persistence/HonourSync.cs' '"JS_'
if($ids.Count -ne 10 -or $ko.Count -ne $ids.Count -or $en.Count -ne $ids.Count){throw 'Incomplete achievement translations'}
0..($ids.Count-1)|ForEach-Object {[pscustomobject]@{ApiName=$ids[$_];Korean=$ko[$_];English=$en[$_]}}|Export-Csv (Join-Path $dest 'achievements.csv') -NoTypeInformation -Encoding utf8BOM
Write-Output "Local preview only. No Steam connection. $dest"
