param([int]$Offset=0, [int]$Count=12, [switch]$Generated, [string]$Batch='')
$ErrorActionPreference='Stop'
$taskRoot=Split-Path $PSScriptRoot -Parent
Add-Type -AssemblyName System.Drawing
$manifest=Get-Content -Raw (Join-Path $taskRoot 'Assets/_Project/Resources/Collectibles/NationalTreasureArtManifest.json') | ConvertFrom-Json
$entries=@($manifest.entries | Where-Object status -eq 'awaiting_reference_review' | Select-Object -Skip $Offset -First $Count)
if($Batch){$entries=@((Get-Content -Raw (Join-Path $taskRoot $Batch) | ConvertFrom-Json).entries | Select-Object -Skip $Offset -First $Count)}
$bitmap=[Drawing.Bitmap]::new(1600, [int](420*[Math]::Ceiling($entries.Count/4.0)))
$graphics=[Drawing.Graphics]::FromImage($bitmap)
$font=[Drawing.Font]::new('Malgun Gothic',12)
$graphics.Clear([Drawing.Color]::FromArgb(45,49,54))
$queue=@()
try {
 for($i=0;$i -lt $entries.Count;$i++) {
  $entry=$entries[$i]
  $name=if($entry.PSObject.Properties['officialName']){$entry.officialName}else{$entry.name}
  $source=Get-Content -Raw (Join-Path $taskRoot ('SourceArt/NationalTreasures_v1/'+$entry.id+'.json')) | ConvertFrom-Json
  $relative=if($source.selected.localReference){$source.selected.localReference}else{'SourceArt/NationalTreasures_v1/'+$entry.id+'.jpg'}
  $path=Join-Path $taskRoot $relative
  if($Generated){$path=Join-Path $taskRoot ('SourceArt/NationalTreasuresDrafts/'+$entry.id+'_v1.png')}
  $x=400*($i%4);$y=420*[Math]::Floor($i/4)
  if(Test-Path -LiteralPath $path){
   $photo=[Drawing.Image]::FromFile($path)
   try {
    $scale=[Math]::Min(380.0/$photo.Width,340.0/$photo.Height)
    $w=[int]($scale*$photo.Width);$h=[int]($scale*$photo.Height)
    $graphics.DrawImage($photo,[int]($x+(400-$w)/2),[int]($y+(340-$h)/2),$w,$h)
   }finally{$photo.Dispose()}
  }
  $graphics.DrawString(($Offset+$i).ToString()+' '+$entry.id+"`n"+$name,$font,[Drawing.Brushes]::White,[Drawing.RectangleF]::new($x+10,$y+345,380,75))
  $queue += [ordered]@{index=$Offset+$i;id=$entry.id;name=$name;referencePath=(Join-Path $taskRoot $relative);description=$source.selected.description}
 }
 $kind=if($Generated){'generated'}else{'references'}
 $output=Join-Path $taskRoot ('Reports/NationalTreasure_'+$kind+'_'+$Offset+'.png')
 $bitmap.Save($output,[Drawing.Imaging.ImageFormat]::Png)
 $queue | ConvertTo-Json -Depth 5
 Write-Output $output
}finally{$font.Dispose();$graphics.Dispose();$bitmap.Dispose()}
