$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationCore,WindowsBase
function New-IlamaGradient([string]$start,[string]$end,[double]$angle) {
    [Windows.Media.LinearGradientBrush]::new([Windows.Media.ColorConverter]::ConvertFromString($start),[Windows.Media.ColorConverter]::ConvertFromString($end),$angle)
}
function New-IlamaFrame([int]$size) {
    $v=[Windows.Media.DrawingVisual]::new()
    $g=$v.RenderOpen()
    $g.PushTransform([Windows.Media.ScaleTransform]::new($size/256.0,$size/256.0))
    # A continuous ribbon, with a solid silhouette at taskbar sizes.
    $shape=[Windows.Media.Geometry]::Parse('M128 63 C85 8 12 32 12 95 C12 141 59 183 112 222 Q128 234 144 222 C197 183 244 141 244 95 C244 32 171 8 128 63Z')
    $ink=New-IlamaGradient '#FFBC8C' '#D82783' 64
    $ink.GradientStops.Add([Windows.Media.GradientStop]::new([Windows.Media.ColorConverter]::ConvertFromString('#FF5877'),0.46))
    $g.DrawGeometry($ink,$null,$shape)
    $g.PushClip($shape)
    $g.DrawGeometry((New-IlamaGradient '#FFA098' '#F4387A' 77),$null,[Windows.Media.Geometry]::Parse('M128 63 C162 90 201 107 252 60 L246 14 L142 15 Z'))
    $g.DrawGeometry((New-IlamaGradient '#C755FF' '#742BE0' 46),$null,[Windows.Media.Geometry]::Parse('M8 58 C38 173 157 130 178 205 L139 242 L82 227 L-2 125 Z'))
    $wave=New-IlamaGradient '#FF92B6' '#8656FF' 56
    $wave.GradientStops.Add([Windows.Media.GradientStop]::new([Windows.Media.ColorConverter]::ConvertFromString('#FA57AC'),0.48))
    $g.DrawGeometry($wave,$null,[Windows.Media.Geometry]::Parse('M63 205 C88 140 230 160 245 67 L258 185 L127 253 Z'))
    $g.Pop()
    if($size -le 32){$g.PushTransform([Windows.Media.ScaleTransform]::new(1.13,1.13,128,123))}
    $play=[Windows.Media.Geometry]::Parse('M103 92 Q103 80 114 86 L170 117 Q181 123 170 130 L114 162 Q103 168 103 155 Z')
    $g.DrawGeometry([Windows.Media.Brushes]::White,$null,$play)
    if($size -le 32){$g.Pop()}
    $g.Pop()
    $g.Close()
    $bmp=[Windows.Media.Imaging.RenderTargetBitmap]::new($size,$size,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bmp.Render($v)
    $encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
    $memory=[IO.MemoryStream]::new()
    $encoder.Save($memory)
    return ,$memory.ToArray()
}
$sizes=@(16,20,24,28,32,36,40,44,48,60,64,72,80,96,128,256)
$stream=[IO.MemoryStream]::new()
$writer=[IO.BinaryWriter]::new($stream)
$writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]$sizes.Count)
$offset=6+16*$sizes.Count
$frames=@{}
foreach($size in $sizes){
    $frames[$size]=New-IlamaFrame $size
    $writer.Write([byte]($size%256));$writer.Write([byte]($size%256))
    $writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]32)
    $writer.Write([int]$frames[$size].Length);$writer.Write([int]$offset)
    $offset+=$frames[$size].Length
}
foreach($size in $sizes){$writer.Write([byte[]]$frames[$size])}
[IO.File]::WriteAllBytes("$PSScriptRoot/../ui/ilama.ico",$stream.ToArray())
[IO.File]::WriteAllBytes("$PSScriptRoot/../ui/ilama.png",$frames[256])
$writer.Dispose()
