# Reproduce the launcher layers and the square Play icon from the two generated PNGs.
using namespace System.Drawing
using namespace System.Drawing.Drawing2D
using namespace System.Drawing.Imaging

param([Parameter(Mandatory)][string]$Source)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$destination = Join-Path $PSScriptRoot '../Assets/Editor'
function New-IconLayer([int]$Size) {
    [Bitmap]::new($Size, $Size, [PixelFormat]::Format32bppArgb)
}

function Add-IconLayer($Canvas, $Image, [int]$X, [int]$Y, [int]$Side, [float]$Roll = 0) {
    $graphics = [Graphics]::FromImage($Canvas)
    $options = [ImageAttributes]::new()
    try {
        $options.SetWrapMode([WrapMode]::TileFlipXY)
        $graphics.InterpolationMode = 'HighQualityBicubic'
        $graphics.PixelOffsetMode = 'HighQuality'
        if ($Roll) {
            $cx = $X + $Side / 2.0
            $cy = $Y + $Side / 2.0
            $graphics.TranslateTransform($cx, $cy)
            $graphics.RotateTransform($Roll)
            $graphics.TranslateTransform(-$cx, -$cy)
        }
        $rect = [Rectangle]::new($X, $Y, $Side, $Side)
        $graphics.DrawImage($Image, $rect, 0, 0, $Image.Width, $Image.Height, [GraphicsUnit]::Pixel, $options)
    } finally {
        $options.Dispose()
        $graphics.Dispose()
    }
}

$sky = [Bitmap]::new((Resolve-Path -LiteralPath "$Source/BoostSky.png").Path)
$jet = [Bitmap]::new((Resolve-Path -LiteralPath "$Source/Racer.png").Path)
$store = New-IconLayer 512
$back = New-IconLayer 432
$front = New-IconLayer 432
$crop = New-IconLayer 864
$round = New-IconLayer 192
try {
    if ($sky.Width -ne $sky.Height -or $jet.Width -ne $jet.Height -or $jet.GetPixel(0,0).A -ne 0) {
        throw 'Expected square PNGs with a transparent cutout in Racer.png.'
    }
    # The master is head-on. Rotate the entire foreground once so both
    # bursts stay aligned with their barrels. Keep the clouds clear of the shots.
    $roll = 38
    Add-IconLayer $store $sky 0 0 571
    Add-IconLayer $store $jet 6 37 452 $roll
    $store.Save("$destination/SkyIcon.png", [ImageFormat]::Png)

    # Android masks the inner 72dp of a 108dp canvas. Keep the ship, tracers and
    # both exhausts together on the moving layer inside the central 66dp.
    $skyX, $skyY, $skySide = -35, -35, 467
    $jetX, $jetY, $jetSide = 96, 103, 236
    Add-IconLayer $back $sky $skyX $skyY $skySide
    Add-IconLayer $front $jet $jetX $jetY $jetSide $roll
    $back.Save("$destination/SkyIconBackground.png", [ImageFormat]::Png)
    $front.Save("$destination/SkyIconForeground.png", [ImageFormat]::Png)

    # API 25 needs a flattened disk. Crop the same 72dp viewport at 3x before downsampling.
    Add-IconLayer $crop $sky (($skyX-72)*3) (($skyY-72)*3) ($skySide*3)
    Add-IconLayer $crop $jet (($jetX-72)*3) (($jetY-72)*3) ($jetSide*3) $roll
    $g = [Graphics]::FromImage($crop)
    try {
        $g.CompositingMode = 'SourceCopy'
        $mask = [GraphicsPath]::new()
        $mask.AddEllipse(0, 0, 864, 864)
        $g.SetClip($mask, [CombineMode]::Exclude)
        $g.FillRectangle([Brushes]::Transparent, 0, 0, 864, 864)
        $mask.Dispose()
    } finally { $g.Dispose() }
    Add-IconLayer $round $crop 0 0 192
    $round.Save("$destination/SkyIconRound.png", [ImageFormat]::Png)
} finally {
    foreach ($image in $sky, $jet, $store, $back, $front, $crop, $round) { $image.Dispose() }
}
