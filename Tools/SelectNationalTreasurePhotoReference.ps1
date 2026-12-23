param([Parameter(Mandatory=$true)][string]$Id, [Parameter(Mandatory=$true)][string]$ImageUrl)
$ErrorActionPreference = 'Stop'
$taskRoot = Split-Path $PSScriptRoot -Parent
if ($Id -notmatch '^heritage\.[0-9]{13}$') { throw 'Invalid collectible ID' }
$reviewFile = Join-Path $taskRoot 'Reports/NationalTreasureArtReview_v1.json'
if (Test-Path -LiteralPath $reviewFile) {
    if ($Id -in (Get-Content -LiteralPath $reviewFile -Raw | ConvertFrom-Json).reviewedIds) { throw 'Do not replace a reviewed asset reference without re-reviewing its illustration.' }
}
$recordFile = Join-Path $taskRoot ('SourceArt/NationalTreasures_v1/' + $Id + '.json')
$record = Get-Content -LiteralPath $recordFile -Raw | ConvertFrom-Json
$candidate = @($record.candidates | Where-Object { $_.url -eq $ImageUrl -and $_.licenseCode -match '^(A|E)(/F)?$' })
if ($candidate.Count -ne 1) { throw 'Select exactly one licensed official candidate from saved XML metadata.' }
$uri = [Uri]$ImageUrl
if ($uri.Host -notin @('www.khs.go.kr','khs.go.kr') -or $uri.Scheme -ne 'https') { throw 'Unexpected photo host' }
$filename = [IO.Path]::GetFileName($uri.AbsolutePath)
if ($filename -notmatch '^[a-zA-Z0-9_-]+\.(jpg|jpeg|png)$') { throw 'Unsupported photo filename' }
$relative = 'SourceArt/NationalTreasures_v1/' + $Id + '_reference_' + $filename
$photoFile = Join-Path $taskRoot $relative
if (!(Test-Path -LiteralPath $photoFile)) { Invoke-WebRequest -Uri $ImageUrl -OutFile $photoFile -TimeoutSec 40 }
$selected = $candidate[0]
$selected | Add-Member -NotePropertyName localReference -NotePropertyValue $relative -Force
$selected | Add-Member -NotePropertyName sha256 -NotePropertyValue (Get-FileHash -LiteralPath $photoFile -Algorithm SHA256).Hash.ToLowerInvariant() -Force
$history = if ($record.PSObject.Properties['selectedHistory']) { @($record.selectedHistory) } else { @() }
$record | Add-Member -NotePropertyName selectedHistory -NotePropertyValue (@($history) + @($record.selected)) -Force
$record.selected = $selected; $record.status = 'reference_ready'; $record.error = ''
[IO.File]::WriteAllText($recordFile, ($record | ConvertTo-Json -Depth 10))
Write-Output $relative
