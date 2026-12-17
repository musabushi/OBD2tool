# Generates the DiagCore AI brand raster assets from original vector-style artwork.
# Output: emblem PNGs (16-256 px), a multi-size ICO, the header mark and the splash screen.
# Requires Windows PowerShell 7+ (WPF assemblies are part of Windows).
#
# Usage: pwsh -File docs/product/assets/brand/generate-brand.ps1 -OutputDirectory src/AudiAI.App/Assets/Brand

param(
    [string]$OutputDirectory = "src/AudiAI.App/Assets/Brand"
)

Add-Type -AssemblyName PresentationCore
Add-Type -AssemblyName PresentationFramework
Add-Type -AssemblyName WindowsBase

$ErrorActionPreference = 'Stop'
$Design = 256.0

function C([string]$hex) { [System.Windows.Media.ColorConverter]::ConvertFromString($hex) }

function Brush([string]$hex) {
    $brush = New-Object System.Windows.Media.SolidColorBrush (C $hex)
    $brush.Freeze()
    $brush
}

function New-Gradient([string]$from, [string]$to, [double]$x1, [double]$y1, [double]$x2, [double]$y2) {
    $brush = New-Object System.Windows.Media.LinearGradientBrush
    $brush.StartPoint = New-Object System.Windows.Point $x1, $y1
    $brush.EndPoint = New-Object System.Windows.Point $x2, $y2
    $brush.GradientStops.Add((New-Object System.Windows.Media.GradientStop (C $from), 0.0))
    $brush.GradientStops.Add((New-Object System.Windows.Media.GradientStop (C $to), 1.0))
    $brush.Freeze()
    $brush
}

function New-Pen($brush, [double]$width) {
    $pen = New-Object System.Windows.Media.Pen -ArgumentList $brush, $width
    $pen.StartLineCap = [System.Windows.Media.PenLineCap]::Round
    $pen.EndLineCap = [System.Windows.Media.PenLineCap]::Round
    $pen.LineJoin = [System.Windows.Media.PenLineJoin]::Round
    $pen.Freeze()
    $pen
}

function Pt([double]$x, [double]$y, [double]$scale) {
    New-Object System.Windows.Point ($x * $scale), ($y * $scale)
}

# Original artwork: chamfered shield, tachometer arc and a cyan needle. No manufacturer marks.
function New-EmblemDrawing([double]$size) {
    $scale = $size / $Design
    $detailed = $size -ge 48
    $border = [Math]::Max(7.0 * $scale, 1.7)
    $arcWidth = [Math]::Max(13.0 * $scale, 1.6)
    $needleWidth = [Math]::Max(9.0 * $scale, 1.5)
    $hubRadius = [Math]::Max(15.0 * $scale, 1.9)
    $group = New-Object System.Windows.Media.DrawingGroup

    $shield = New-Object System.Windows.Media.StreamGeometry
    $ctx = $shield.Open()
    $ctx.BeginFigure((Pt 128 12 $scale), $true, $true)
    $ctx.LineTo((Pt 211 44 $scale), $true, $false)
    $ctx.QuadraticBezierTo((Pt 222 49 $scale), (Pt 222 62 $scale), $true, $false)
    $ctx.LineTo((Pt 222 145 $scale), $true, $false)
    $ctx.QuadraticBezierTo((Pt 222 165 $scale), (Pt 207 176 $scale), $true, $false)
    $ctx.LineTo((Pt 139 226 $scale), $true, $false)
    $ctx.QuadraticBezierTo((Pt 128 234 $scale), (Pt 117 226 $scale), $true, $false)
    $ctx.LineTo((Pt 49 176 $scale), $true, $false)
    $ctx.QuadraticBezierTo((Pt 34 165 $scale), (Pt 34 145 $scale), $true, $false)
    $ctx.LineTo((Pt 34 62 $scale), $true, $false)
    $ctx.QuadraticBezierTo((Pt 34 49 $scale), (Pt 45 44 $scale), $true, $false)
    $ctx.Close()
    $shield.Freeze()

    if ($detailed) {
        $glow = New-Object System.Windows.Media.GeometryDrawing
        $glow.Geometry = $shield
        $glow.Brush = [System.Windows.Media.Brushes]::Transparent
        $glow.Pen = New-Pen (Brush '#2EFF7900') (18 * $scale)
        $group.Children.Add($glow) | Out-Null
    }

    $body = New-Object System.Windows.Media.GeometryDrawing
    $body.Geometry = $shield
    $body.Brush = New-Gradient '#1A2A33' '#070C10' 0.15 0 0.85 1
    $body.Pen = New-Pen (New-Gradient '#FFB020' '#FF7900' 0 0 1 1) $border
    $group.Children.Add($body) | Out-Null

    $arc = New-Object System.Windows.Media.StreamGeometry
    $actx = $arc.Open()
    $actx.BeginFigure((Pt 69.5 118.9 $scale), $false, $false)
    $actx.ArcTo((Pt 186.5 118.9 $scale),
        (New-Object System.Windows.Size (62 * $scale), (62 * $scale)),
        0, $false, [System.Windows.Media.SweepDirection]::Clockwise, $true, $false)
    $actx.Close()
    $arc.Freeze()

    $arcDrawing = New-Object System.Windows.Media.GeometryDrawing
    $arcDrawing.Geometry = $arc
    $arcDrawing.Brush = [System.Windows.Media.Brushes]::Transparent
    $arcDrawing.Pen = New-Pen (New-Gradient '#FFB020' '#FF7900' 0 0 1 0) $arcWidth
    $group.Children.Add($arcDrawing) | Out-Null

    if ($detailed) {
        foreach ($angle in 210, 235, 260) {
            $rad = $angle * [Math]::PI / 180.0
            $tick = New-Object System.Windows.Media.StreamGeometry
            $tctx = $tick.Open()
            $tctx.BeginFigure((Pt (128 + 44 * [Math]::Cos($rad)) (140 + 44 * [Math]::Sin($rad)) $scale), $false, $false)
            $tctx.LineTo((Pt (128 + 56 * [Math]::Cos($rad)) (140 + 56 * [Math]::Sin($rad)) $scale), $true, $false)
            $tctx.Close()
            $tickDrawing = New-Object System.Windows.Media.GeometryDrawing
            $tickDrawing.Geometry = $tick
            $tickDrawing.Brush = [System.Windows.Media.Brushes]::Transparent
            $tickDrawing.Pen = New-Pen (Brush '#A894A3B8') ([Math]::Max(5.0 * $scale, 1.0))
            $group.Children.Add($tickDrawing) | Out-Null
        }
    }

    $needle = New-Object System.Windows.Media.StreamGeometry
    $nctx = $needle.Open()
    $nctx.BeginFigure((Pt 128 140 $scale), $false, $false)
    $nctx.LineTo((Pt 165.5 104.5 $scale), $true, $false)
    $nctx.Close()
    $needle.Freeze()

    $needleDrawing = New-Object System.Windows.Media.GeometryDrawing
    $needleDrawing.Geometry = $needle
    $needleDrawing.Brush = [System.Windows.Media.Brushes]::Transparent
    $needleDrawing.Pen = New-Pen (New-Gradient '#22E7FF' '#00D9F5' 0 0 1 0) $needleWidth
    $group.Children.Add($needleDrawing) | Out-Null

    if ($detailed) {
        $tip = New-Object System.Windows.Media.GeometryDrawing
        $tip.Geometry = New-Object System.Windows.Media.EllipseGeometry ((Pt 165.5 104.5 $scale), (7 * $scale), (7 * $scale))
        $tip.Brush = [System.Windows.Media.Brushes]::White
        $group.Children.Add($tip) | Out-Null
    }

    $hub = New-Object System.Windows.Media.GeometryDrawing
    $hub.Geometry = New-Object System.Windows.Media.EllipseGeometry ((Pt 128 140 $scale), $hubRadius, $hubRadius)
    $hub.Brush = New-Gradient '#1A2A33' '#070C10' 0 0 1 1
    $hub.Pen = New-Pen (New-Gradient '#FFB020' '#FF7900' 0 0 1 1) ([Math]::Max(6.0 * $scale, 1.2))
    $group.Children.Add($hub) | Out-Null

    if ($detailed) {
        $core = New-Object System.Windows.Media.GeometryDrawing
        $core.Geometry = New-Object System.Windows.Media.EllipseGeometry ((Pt 128 140 $scale), (5 * $scale), (5 * $scale))
        $core.Brush = Brush '#00D9F5'
        $group.Children.Add($core) | Out-Null
    }

    $group.Freeze()
    $group
}

function New-Bitmap([int]$width, [int]$height) {
    New-Object System.Windows.Media.Imaging.RenderTargetBitmap $width, $height, 96, 96,
        ([System.Windows.Media.PixelFormats]::Pbgra32)
}

function Save-Png([System.Windows.Media.Imaging.BitmapSource]$bitmap, [string]$path) {
    $encoder = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
    $encoder.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $stream = [System.IO.File]::Create($path)
    try { $encoder.Save($stream) } finally { $stream.Dispose() }
}

function Save-Emblem([int]$size) {
    $bitmap = New-Bitmap $size $size
    $visual = New-Object System.Windows.Media.DrawingVisual
    $dc = $visual.RenderOpen()
    $dc.DrawDrawing((New-EmblemDrawing $size))
    $dc.Close()
    $bitmap.Render($visual)
    Save-Png $bitmap (Join-Path $OutputDirectory ("emblem-{0}.png" -f $size))
}

function Save-Splash([string]$path) {
    $width = 580
    $height = 280
    $bitmap = New-Bitmap $width $height
    $visual = New-Object System.Windows.Media.DrawingVisual
    $dc = $visual.RenderOpen()

    $background = New-Gradient '#11191F' '#0B1014' 0 0 1 1
    $dc.DrawRectangle($background, $null, (New-Object System.Windows.Rect 0, 0, $width, $height))
    $glow = New-Object System.Windows.Media.RadialGradientBrush
    $glow.Center = New-Object System.Windows.Point 0.82, 0.12
    $glow.GradientOrigin = New-Object System.Windows.Point 0.82, 0.12
    $glow.RadiusX = 0.6
    $glow.RadiusY = 0.9
    $glow.GradientStops.Add((New-Object System.Windows.Media.GradientStop ([System.Windows.Media.Color]::FromArgb(70, 255, 121, 0)), 0.0))
    $glow.GradientStops.Add((New-Object System.Windows.Media.GradientStop ([System.Windows.Media.Color]::FromArgb(0, 255, 121, 0)), 1.0))
    $dc.DrawRectangle($glow, $null, (New-Object System.Windows.Rect 0, 0, $width, $height))

    # Bottom accent rule.
    $rule = New-Gradient '#FF7900' '#00D9F5' 0 0 1 0
    $dc.DrawRectangle($rule, $null, (New-Object System.Windows.Rect -ArgumentList 48, ($height - 26), 150, 3))

    # Emblem, drawn into its own visual so it can be positioned.
    $emblemVisual = New-Object System.Windows.Media.DrawingVisual
    $edc = $emblemVisual.RenderOpen()
    $edc.DrawDrawing((New-EmblemDrawing 152))
    $edc.Close()
    $emblemBitmap = New-Bitmap 152 152
    $emblemBitmap.Render($emblemVisual)
    $dc.DrawImage($emblemBitmap, (New-Object System.Windows.Rect 44, 64, 152, 152))

    $culture = [System.Globalization.CultureInfo]::InvariantCulture
    $flow = [System.Windows.FlowDirection]::LeftToRight
    $semibold = New-Object System.Windows.Media.Typeface 'Segoe UI Semibold'
    $regular = New-Object System.Windows.Media.Typeface 'Segoe UI'

    $title = New-Object System.Windows.Media.FormattedText -ArgumentList 'DiagCore', $culture, $flow, $semibold, 42, ([System.Windows.Media.Brushes]::White), 1.0
    $dc.DrawText($title, (New-Object System.Windows.Point 216, 92))

    $accent = New-Object System.Windows.Media.FormattedText -ArgumentList 'AI', $culture, $flow, $semibold, 42, (Brush '#FF7900'), 1.0
    $accentX = 216 + $title.WidthIncludingTrailingWhitespace + 4
    $dc.DrawText($accent, (New-Object System.Windows.Point $accentX, 92))

    $subtitle = New-Object System.Windows.Media.FormattedText -ArgumentList 'PROFESSIONAL AUTOMOTIVE DIAGNOSTICS', $culture, $flow, $regular, 12, (Brush '#94A3B8'), 1.0
    $dc.DrawText($subtitle, (New-Object System.Windows.Point 218, 148))

    $dc.Close()
    $bitmap.Render($visual)
    Save-Png $bitmap $path
}

function Write-Ico([string[]]$pngPaths, [string]$path) {
    $images = foreach ($png in $pngPaths) { , [System.IO.File]::ReadAllBytes($png) }
    $count = $pngPaths.Count
    $offset = 6 + 16 * $count
    $buffer = New-Object System.IO.MemoryStream
    $writer = New-Object System.IO.BinaryWriter $buffer
    $writer.Write([UInt16]0)
    $writer.Write([UInt16]1)
    $writer.Write([UInt16]$count)
    for ($i = 0; $i -lt $count; $i++) {
        $size = [int]([regex]::Match([System.IO.Path]::GetFileNameWithoutExtension($pngPaths[$i]), '\d+').Value)
        $dimension = if ($size -ge 256) { 0 } else { $size }
        $writer.Write([byte]$dimension)
        $writer.Write([byte]$dimension)
        $writer.Write([byte]0)
        $writer.Write([byte]0)
        $writer.Write([UInt16]1)
        $writer.Write([UInt16]32)
        $writer.Write([UInt32]$images[$i].Length)
        $writer.Write([UInt32]$offset)
        $offset += $images[$i].Length
    }
    foreach ($image in $images) { $writer.Write($image) }
    $writer.Flush()
    [System.IO.File]::WriteAllBytes($path, $buffer.ToArray())
    $writer.Dispose()
    $buffer.Dispose()
}

New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null

$sizes = 16, 24, 32, 48, 64, 128, 256
$pngPaths = foreach ($size in $sizes) {
    Save-Emblem $size
    Join-Path $OutputDirectory ("emblem-{0}.png" -f $size)
}

Write-Ico $pngPaths (Join-Path $OutputDirectory 'diagcore.ico')
Copy-Item (Join-Path $OutputDirectory 'emblem-256.png') (Join-Path $OutputDirectory 'diagcore-icon.png') -Force
Save-Splash (Join-Path $OutputDirectory 'diagcore-splash.png')
