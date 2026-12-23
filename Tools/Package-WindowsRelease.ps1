param([ValidatePattern('^[a-zA-Z0-9-]+$')][string]$Label = (Get-Date -Format 'yyyyMMdd-HHmmss'))
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root = (Resolve-Path (Join-Path $PSScriptRoot '../Build/Release')).Path
$assembly = Join-Path $root 'Joseon_Data/Managed/Joseon.Gameplay.dll'
# EntryTiming shares the .cs file. Check CLR identifiers, not embedded source filenames.
if ([Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($assembly)) -cmatch '(EntryRoundTripProbe|StartDenseReleaseSample|RunFieldTrial)\x00') {
    throw 'Diagnostic build detected. Rebuild with -Mode Build -Shipping before packaging.'
}
$archive = Join-Path (Split-Path $root) "Joseon-Win64-$Label.zip"
$items = 'Joseon.exe','UnityPlayer.dll','UnityCrashHandler64.exe','D3D12','MonoBleedingEdge','Joseon_Data'
$files = foreach ($item in $items) {
    $path = Get-Item -LiteralPath (Join-Path $root $item)
    if ($path.PSIsContainer) { Get-ChildItem -LiteralPath $path.FullName -File -Recurse } else { $path }
}
$hashes = @{}
$zip = [IO.Compression.ZipFile]::Open($archive,[IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($file in $files) {
        $name = $file.FullName.Substring($root.Length+1).Replace('\','/')
        if ($name -match 'DoNotShip|\.pdb$|profile[^/]*\.json(\.bak|\.tmp)?$|\.log$|steam_appid\.txt$|\.dmp$') { throw "Unexpected runtime file $name" }
        $hashes[$name] = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$file.FullName,$name,[IO.Compression.CompressionLevel]::Fastest)
    }
} finally { $zip.Dispose() }
$zip = [IO.Compression.ZipFile]::OpenRead($archive)
try {
    if ($zip.Entries.Count -ne $hashes.Count) { throw 'File count mismatch' }
    foreach ($entry in $zip.Entries) {
        $stream = $entry.Open()
        try {
            $digest = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash
            if ($digest -ne $hashes[$entry.FullName]) { throw "Corrupted file $($entry.FullName)" }
        } finally { $stream.Dispose() }
    }
} finally { $zip.Dispose() }
$digest = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash
Set-Content -LiteralPath "$archive.sha256" -Value "$digest  $(Split-Path $archive -Leaf)" -Encoding ascii
Write-Output "Verified $($hashes.Count) files in $archive"
