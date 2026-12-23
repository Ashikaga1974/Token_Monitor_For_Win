#Requires -Version 5.1
<#
.SYNOPSIS
    Generates the application icon (app.ico) from code.
.DESCRIPTION
    Draws a usage gauge (green/amber/red arc with a white needle) on a dark rounded tile that
    matches the widget's dark theme. Writes a multi-resolution ICO
    (16/20/24/32/40/48/64/128/256 px) with PNG-compressed frames.
    To change the design, edit the drawing code and run the script again.
.PARAMETER OutPath
    Target path of the ICO. Default: src\TokenMonitorForCcInWin.App\app.ico
#>
[CmdletBinding()]
param(
    [string]$OutPath
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

if (-not $OutPath) {
    $repoRoot = Split-Path -Parent $PSScriptRoot
    $OutPath = Join-Path $repoRoot 'src\TokenMonitorForCcInWin.App\app.ico'
}
# .NET resolves relative paths against the process directory, not the PowerShell location
$OutPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutPath)

$tileColor   = [System.Drawing.ColorTranslator]::FromHtml('#1E1E24')
$borderColor = [System.Drawing.ColorTranslator]::FromHtml('#5A5A68')
$needleColor = [System.Drawing.ColorTranslator]::FromHtml('#F2F2F5')

# Gauge segments in GDI+ degrees (clockwise, 0 = 3 o'clock): 240 degrees, open at the bottom
$segments = @(
    @{ Color = '#3DD68C'; Start = 150; Sweep = 120 }
    @{ Color = '#E0A23A'; Start = 270; Sweep = 65 }
    @{ Color = '#E5484D'; Start = 335; Sweep = 55 }
)
$needleAngle = 305

function New-RoundedPath([single]$inset, [single]$edge, [single]$radius) {
    $dia = $radius * 2
    $far = $inset + $edge - $dia
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.AddArc($inset, $inset, $dia, $dia, 180, 90)
    $path.AddArc($far, $inset, $dia, $dia, 270, 90)
    $path.AddArc($far, $far, $dia, $dia, 0, 90)
    $path.AddArc($inset, $far, $dia, $dia, 90, 90)
    $path.CloseFigure()
    return $path
}

function Write-Tile($graphics, [int]$size) {
    # The border keeps the dark tile visible on a dark taskbar
    $borderWidth = [math]::Max(1.0, $size * 0.02)
    $path = New-RoundedPath ($borderWidth / 2) ($size - $borderWidth) ($size * 0.22)
    $brush = New-Object System.Drawing.SolidBrush($tileColor)
    $pen = New-Object System.Drawing.Pen($borderColor, $borderWidth)
    $graphics.FillPath($brush, $path)
    $graphics.DrawPath($pen, $path)
    $pen.Dispose(); $brush.Dispose(); $path.Dispose()
}

function Write-Gauge($graphics, [int]$size) {
    $small = $size -le 24
    # Small frames get thicker strokes and no gaps, otherwise the arc blurs
    $stroke = $size * $(if ($small) { 0.16 } else { 0.125 })
    $gap = if ($small) { 0 } else { 5 }
    $center = $size * 0.5
    $centerY = $size * 0.56
    $radius = $size * 0.325

    foreach ($segment in $segments) {
        $color = [System.Drawing.ColorTranslator]::FromHtml($segment.Color)
        $pen = New-Object System.Drawing.Pen($color, $stroke)
        $graphics.DrawArc($pen, [single]($center - $radius), [single]($centerY - $radius),
            [single]($radius * 2), [single]($radius * 2),
            [single]($segment.Start + $gap / 2), [single]($segment.Sweep - $gap))
        $pen.Dispose()
    }

    $angle = $needleAngle * [math]::PI / 180
    $length = $radius * 0.72
    $pen = New-Object System.Drawing.Pen($needleColor, [single]($size * $(if ($small) { 0.1 } else { 0.065 })))
    $pen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $pen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $graphics.DrawLine($pen, [single]$center, [single]$centerY,
        [single]($center + $length * [math]::Cos($angle)), [single]($centerY + $length * [math]::Sin($angle)))
    $pen.Dispose()

    $hub = $size * 0.075
    $brush = New-Object System.Drawing.SolidBrush($needleColor)
    $graphics.FillEllipse($brush, [single]($center - $hub), [single]($centerY - $hub), [single]($hub * 2), [single]($hub * 2))
    $brush.Dispose()
}

# Renders one frame and returns it as PNG bytes
function New-IconFrame([int]$size) {
    $bitmap = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $stream = New-Object System.IO.MemoryStream
    try {
        $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $graphics.Clear([System.Drawing.Color]::Transparent)
        Write-Tile $graphics $size
        Write-Gauge $graphics $size
        $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
        return , $stream.ToArray()
    }
    finally {
        $stream.Dispose(); $graphics.Dispose(); $bitmap.Dispose()
    }
}

# ICO layout: 6-byte header, one 16-byte directory entry per frame, then the PNG data
function Write-IcoFile([string]$path, [int[]]$sizes) {
    $frames = @($sizes | ForEach-Object { , (New-IconFrame $_) })
    $writer = New-Object System.IO.BinaryWriter([System.IO.File]::Create($path))
    try {
        $writer.Write([uint16]0)              # reserved
        $writer.Write([uint16]1)              # type: icon
        $writer.Write([uint16]$sizes.Count)

        $offset = 6 + 16 * $sizes.Count
        for ($i = 0; $i -lt $sizes.Count; $i++) {
            $dimension = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }  # 0 means 256 px
            $writer.Write([byte]$dimension)   # width
            $writer.Write([byte]$dimension)   # height
            $writer.Write([byte]0)            # palette
            $writer.Write([byte]0)            # reserved
            $writer.Write([uint16]1)          # color planes
            $writer.Write([uint16]32)         # bits per pixel
            $writer.Write([uint32]$frames[$i].Length)
            $writer.Write([uint32]$offset)
            $offset += $frames[$i].Length
        }
        foreach ($frame in $frames) { $writer.Write([byte[]]$frame) }
    }
    finally {
        $writer.Dispose()
    }
}

$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
Write-IcoFile $OutPath $sizes
Write-Host "Icon written: $OutPath ($($sizes.Count) sizes)"
