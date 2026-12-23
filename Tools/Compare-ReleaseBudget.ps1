param([Parameter(Mandatory)][string]$Limited,[Parameter(Mandatory)][string]$Normal)
$ErrorActionPreference='Stop'
if($Limited -eq $Normal){throw 'Two distinct measurements required'}
$root=Join-Path $PSScriptRoot '../Reports/ReleaseDenseTrips'
$rows=foreach($id in $Limited,$Normal){
    if($id -notmatch '^\d{8}-\d{6}-\d{3}$'){throw "Invalid trial ID $id"}
    $data=Get-Content -LiteralPath (Join-Path $root "$id/measurements.json") -Raw|ConvertFrom-Json
    if(!$data.complete -or $data.development -or $data.errors.Count -or $data.expectedRuns -ne 2 -or $data.savedRuns -ne 2 -or ($data.visits.stage -join ',') -ne '2,21'){ throw "Incomplete trial $id" }
    $view="$($data.width)x$($data.height) $($data.graphics)"
    if($id -eq $Limited){$reference=$view}elseif($reference -ne $view){throw 'Mismatched resolution or adapter'}
    foreach($v in $data.visits){
        $frames=$v.denseFrames-$v.limitedFrames-1
        if($frames -lt 1 -or $v.unrestrictedSeconds -lt 8 -or $v.denseMean -lt 0.8*$v.denseCap){throw "Insufficient dense sampling $id"}
        [pscustomobject]@{
            Trial=$id
            CPU=if($id -eq $Limited){'2 logical'}else{'default'}
            View=$view
            Stage=if($v.stage -eq 2){'1-1'}else{'4-5'}
            MeanEnemies=[math]::Round($v.denseMean,1)
            Seconds=[math]::Round($v.unrestrictedSeconds,2)
            Intervals=$frames
            FPS=[math]::Round($frames/$v.unrestrictedSeconds,1)
            Over33ms=$v.over33ms
            Over50ms=$v.over50ms
            MaxMs=[math]::Round($v.maxUnrestrictedMs,1)
            ReducedFrames=$v.reducedFrames
            RecoveredFrames=$v.recoveredFrames
            ReadyMs=[math]::Round($v.readyMs,1)
        }
    }
}
$rows
