Add-Type -AssemblyName System.Drawing
$img = [Drawing.Bitmap]::new(256,256)
$gfx = [Drawing.Graphics]::FromImage($img)
$gfx.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
$brush = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#c1fa67'))
$gfx.ScaleTransform(8,8)
foreach($shape in @('7 5 14 5 7 27 0 27','17 5 28 5 32 10 29 18 23 20 28 27 19 27 14 18 15 15 23 15 24 11 15 11')){
 $pts=$shape.Split(' ')
 $poly=for($n=0;$n -lt $pts.Length;$n+=2){[Drawing.Point]::new([int]$pts[$n],[int]$pts[$n+1])}
 $gfx.FillPolygon($brush,[Drawing.Point[]]$poly)
}
$stream=[IO.MemoryStream]::new()
$img.Save($stream,[Drawing.Imaging.ImageFormat]::Png)
$output=[IO.BinaryWriter]::new([IO.File]::Create((Join-Path $PSScriptRoot '..\ui\relay.ico')))
$output.Write([byte[]](0,0,1,0,1,0,0,0,0,0,1,0,32,0))
$output.Write([int]$stream.Length)
$output.Write([int]22)
$output.Write($stream.ToArray())
$output.Dispose()
$stream.Dispose()
$gfx.Dispose()
$img.Dispose()
