# 店名だけを組版。ネオン原画と別のテクスチャにして、建物側で光の色を付ける。
using namespace System.Drawing
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$words = '飛龍酒家','蓮花茶樓','維港渡輪','金魚市場','香港點心','燈火夜市','生猛海鮮','高山茶莊','鳳凰戲院','星光旅店','海風冰室','彩雲商場'
$out = Join-Path $PSScriptRoot '../Assets/Resources/HarbourType.png'
$image = [Bitmap]::new(1024,512)
$context = [Graphics]::FromImage($image)
$font = [Font]::new('Microsoft JhengHei',74,[FontStyle]::Bold,[GraphicsUnit]::Pixel)
$layout = [StringFormat]::new()
$layout.Alignment = $layout.LineAlignment = [StringAlignment]::Center
try {
    $context.Clear([Color]::Black)
    $context.TextRenderingHint = [Text.TextRenderingHint]::AntiAliasGridFit
    for ($i=0; $i -lt $words.Length; $i++) {
        for ($j=0; $j -lt 4; $j++) {
            $p = [PointF]::new(($i+.5)*1024/12, ($j+.52)*128)
            $context.DrawString($words[$i].Substring($j,1),$font,[Brushes]::White,$p,$layout)
        }
    }
    $image.Save($out,[Imaging.ImageFormat]::Png)
} finally {
    $layout.Dispose()
    $font.Dispose()
    $context.Dispose()
    $image.Dispose()
}
