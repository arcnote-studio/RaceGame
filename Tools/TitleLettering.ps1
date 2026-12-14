# Typeset two editable lines of standard Windows type. Only the letters are exported.
using namespace System.Drawing
using namespace System.Drawing.Drawing2D

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$folder = Join-Path $PSScriptRoot '../Assets/Resources/Title'
$lines = @(Get-Content -LiteralPath "$folder/Name.txt" -Encoding utf8)
if ($lines.Count -ne 2 -or !$lines[0].Trim() -or !$lines[1].Trim()) {
    throw 'Name.txt should contain two lines.'
}
$font = [FontFamily]::new('Arial Black')
$logo = [Bitmap]::new(1536,768)
$g = [Graphics]::FromImage($logo)
$g.SmoothingMode = 'AntiAlias'
$g.TranslateTransform(768,384)
$g.RotateTransform(-3.5)
$g.TranslateTransform(-768,-384)

function Get-TitleGlyphs([string]$Line, $X, $Y, $Width, $Height) {
    $path = [GraphicsPath]::new()
    $path.AddString($Line,$font,0,320,[PointF]::Empty,[StringFormat]::GenericTypographic)
    $bounds = $path.GetBounds()
    $sx = $Width / $bounds.Width
    $sy = $Height / $bounds.Height
    $slant = 0.29 * $sy
    $transform = [Matrix]::new($sx,0,-$slant,$sy,
        ($X - $sx*$bounds.Left + $slant*$bounds.Bottom),($Y - $sy*$bounds.Top))
    $path.Transform($transform)
    $transform.Dispose()
    return $path
}
function Write-TitleStroke($Path,$Ink,$Width) {
    $pen = [Pen]::new([ColorTranslator]::FromHtml($Ink),[single]$Width)
    $pen.LineJoin = 'Round'
    $g.DrawPath($pen,$Path)
    $pen.Dispose()
}
function Write-TitleFace($Path,$Colors,$Edge) {
    $bounds = $Path.GetBounds()
    $bounds.Inflate(2,2)
    $paint = [LinearGradientBrush]::new($bounds,[Color]::White,[Color]::Black,[single]90)
    $blend = [ColorBlend]::new()
    $blend.Colors = [Color[]]@($Colors | ForEach-Object { [ColorTranslator]::FromHtml($_) })
    $blend.Positions = [single[]]@(0,.11,.48,.5,.55,.94,1)
    $paint.InterpolationColors = $blend
    Write-TitleStroke $Path $Edge 16
    $g.FillPath($paint,$Path)
    Write-TitleStroke $Path '#FFFEF0' 4
    $paint.Dispose()
}
$upper = Get-TitleGlyphs $lines[0] 130 90 1290 229
$lower = Get-TitleGlyphs $lines[1] 42 348 1290 303
# A narrow rim keeps the wordmark readable on all three backgrounds.
foreach ($layer in @(@(32,61,'#031432'),@(25,56,'#86EEFF'),@(21,51,'#06183B'),@(0,51,'#06183B'),@(10,26,'#225380'))) {
    $g.TranslateTransform(0,$layer[0])
    Write-TitleStroke $upper $layer[2] $layer[1]
    Write-TitleStroke $lower $layer[2] $layer[1]
    $g.TranslateTransform(0,(-$layer[0]))
}
Write-TitleFace $upper @('#B7F2FF','#FFFFFF','#F1FCFF','#ADEAFF','#ADF0FF','#FFFFFF','#90CDED') '#399AC9'
Write-TitleFace $lower @('#FFF8BE','#FFE953','#FFCE1A','#FFAE04','#FFAA02','#FF6E03','#FFBF21') '#B23504'
$logo.Save("$folder/Wordmark.png",[Imaging.ImageFormat]::Png)
$upper.Dispose()
$lower.Dispose()
$font.Dispose()
$g.Dispose()
$logo.Dispose()
