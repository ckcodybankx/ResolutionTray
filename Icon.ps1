Add-Type -AssemblyName System.Drawing
$writer=[IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot\ResolutionTray.ico"))
$sizes=16,20,24,32,48,64,128,256
$writer.Write([int]65536)
$writer.Write([uint16]$sizes.Count)
$offset=6+16*$sizes.Count
$images=@()
foreach($s in $sizes){
 $b=[Drawing.Bitmap]::new($s,$s)
 $g=[Drawing.Graphics]::FromImage($b)
 $g.SmoothingMode='AntiAlias'
 $g.ScaleTransform($s/32,$s/32)
 $g.TranslateTransform(-0.5,-0.5)
 $g.FillRectangle([Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(14,35,69)),1,3,30,22)
 $g.DrawRectangle([Drawing.Pen]::new([Drawing.Color]::White,2),2,4,28,20)
 $g.FillRectangle([Drawing.Brushes]::White,14,25,4,3)
 $g.FillRectangle([Drawing.Brushes]::White,9,28,14,2)
 $g.FillPolygon([Drawing.Brushes]::Turquoise,[Drawing.Point[]]@('4,14','11,7','11,12','21,12','21,7','28,14','21,21','21,16','11,16','11,21'))
 $ms=[IO.MemoryStream]::new()
 $b.Save($ms,[Drawing.Imaging.ImageFormat]::Png)
 $images+=,($ms.ToArray())
 $writer.Write([int](($s%256)*257))
 $writer.Write([int]2097153)
 $writer.Write([int]$ms.Length)
 $writer.Write([int]$offset)
 $offset+=$ms.Length
 $g.Dispose();$b.Dispose();$ms.Dispose()
}
foreach($bytes in $images){$writer.Write([byte[]]$bytes)}
$writer.Dispose()
