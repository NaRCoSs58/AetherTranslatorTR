param($Fonts,$Out)
Add-Type -AssemblyName PresentationCore,PresentationFramework,WindowsBase
function C($h){[Windows.Media.ColorConverter]::ConvertFromString($h)}
function B($h){New-Object Windows.Media.SolidColorBrush (C $h)}
function Rad($a,$b,$cx=0.5,$cy=0.42,$r=0.75){$g=New-Object Windows.Media.RadialGradientBrush (C $a),(C $b);$g.Center="$cx,$cy";$g.GradientOrigin="$cx,$cy";$g.RadiusX=$r;$g.RadiusY=$r;$g}
function Lin($a,$b){New-Object Windows.Media.LinearGradientBrush (C $a),(C $b),90}
function Gear($cx,$cy,$ro,$ri,$teeth){
  $pts=@(); $st=360/$teeth
  for($i=0;$i -lt $teeth;$i++){ $m=$i*$st-90
    foreach($p in @(@(-0.29,$ri),@(-0.19,$ro),@(0.19,$ro),@(0.29,$ri))){ $a=($m+$p[0]*$st)*[Math]::PI/180; $pts+=New-Object Windows.Point ($cx+$p[1]*[Math]::Cos($a)),($cy+$p[1]*[Math]::Sin($a)) } }
  $s=New-Object Windows.Media.StreamGeometry; $c=$s.Open(); $c.BeginFigure($pts[0],$true,$true)
  for($i=1;$i -lt $pts.Count;$i++){ if($i%4 -eq 0){$c.ArcTo($pts[$i],(New-Object Windows.Size $ri,$ri),0,$false,'Clockwise',$true,$true)}else{$c.LineTo($pts[$i],$true,$true)} }
  $c.ArcTo($pts[0],(New-Object Windows.Size $ri,$ri),0,$false,'Clockwise',$true,$true); $c.Close(); $s }
function Txt($t,$size,$cx,$cy,$skew,$track=1){
  $tf=New-Object Windows.Media.Typeface (New-Object Windows.Media.FontFamily "file:///$($Fonts -replace '\\','/')/#Oswald"),([Windows.FontStyles]::Normal),([Windows.FontWeights]::SemiBold),([Windows.FontStretches]::Normal)
  $f=New-Object Windows.Media.FormattedText $t,([Globalization.CultureInfo]::InvariantCulture),'LeftToRight',$tf,$size,([Windows.Media.Brushes]::White),1.0
  $g=$f.BuildGeometry('0,0'); $b=$g.Bounds
  $m=[Windows.Media.Matrix]::Identity; $m.Translate(-$b.X-$b.Width/2,-$b.Y-$b.Height/2); $m.Scale($track,1); $m.Skew($skew,0); $m.Translate($cx,$cy)
  $x=$g.Clone(); $x.Transform=New-Object Windows.Media.MatrixTransform $m; $x }
function Save($name,[scriptblock]$draw){
  $v=New-Object Windows.Media.DrawingVisual; $dc=$v.RenderOpen(); & $draw $dc; $dc.Close()
  $r=New-Object Windows.Media.Imaging.RenderTargetBitmap 960,960,96,96,([Windows.Media.PixelFormats]::Pbgra32); $r.Render($v)
  $e=New-Object Windows.Media.Imaging.JpegBitmapEncoder; $e.QualityLevel=94; $e.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($r)); $f=[IO.File]::Create("$Out\$name"); $e.Save($f); $f.Close() }
function Rays($dc,$col,$n){ for($i=0;$i -lt $n;$i++){ $a=360/$n*$i; $dc.PushTransform((New-Object Windows.Media.RotateTransform $a,480,410)); $w=360/$n*0.25*[Math]::PI/180*900; $dc.DrawGeometry((B $col),$null,[Windows.Media.Geometry]::Parse([string]::Format([Globalization.CultureInfo]::InvariantCulture,"M480,410 L{0},-500 L{1},-500 Z",480-$w,480+$w))); $dc.Pop() } }
Save 'kutu_fallout76.jpg' { param($dc)
  $dc.DrawRectangle((Rad '#2F6CB8' '#0B1D3C'),$null,'0,0,960,960'); Rays $dc '#12FFFFFF' 16
  $dc.DrawGeometry((B '#70040A16'),$null,(Gear 480 424 372 306 8))
  $g=Gear 480 410 372 306 8
  $dc.DrawGeometry((Lin '#FFE27A' '#EDB21C'),(New-Object Windows.Media.Pen (B '#0B1D3C'),10),$g)
  $dc.DrawEllipse($null,(New-Object Windows.Media.Pen (B '#0B1D3C'),9),'480,410',268,268)
  $dc.DrawGeometry((B '#0B1D3C'),$null,(Txt '76' 400 478 412 -10 1.0)) }
Save 'kutu_fallout3.jpg' { param($dc)
  $dc.DrawRectangle((Rad '#4E7A52' '#0C1A12'),$null,'0,0,960,960'); Rays $dc '#0EFFFFFF' 16
  $dc.DrawGeometry((B '#80030805'),$null,(Gear 480 424 372 306 10))
  $dc.DrawGeometry((Lin '#DCE6D2' '#8FA58A'),(New-Object Windows.Media.Pen (B '#0C1A12'),10),(Gear 480 410 372 306 10))
  $dc.DrawEllipse((Lin '#1E3A28' '#10241A'),(New-Object Windows.Media.Pen (B '#0C1A12'),9),'480,410',262,262)
  $dc.DrawGeometry((Lin '#C9F5A8' '#7FC96B'),$null,(Txt '3' 400 480 412 -10 1.25)) }
