Add-Type -AssemblyName System.Drawing

function New-RoundedRectPath([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

function Render-IconBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    $g.Clear([System.Drawing.Color]::Transparent)

    $pad = [float]([Math]::Max(1, $size * 0.05))
    $outerW = $size - $pad * 2
    $rad = [float]($size * 0.22)

    # Outer dark slate key base (#111317)
    $bgBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 17, 19, 23))
    $outerPath = New-RoundedRectPath $pad $pad $outerW $outerW $rad
    $g.FillPath($bgBrush, $outerPath)

    # Inner matte accent blue keycap (#3B5CCC) with 1px crisp border (#4A6CE0)
    $inPad = [float]([Math]::Max(2, $size * 0.12))
    $inW = $size - $inPad * 2
    $inRad = [float]($size * 0.17)
    $blueBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 59, 92, 204))
    $borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 74, 108, 224), [Math]::Max(1.0, $size * 0.035))
    $inPath = New-RoundedRectPath $inPad $inPad $inW $inW $inRad
    $g.FillPath($blueBrush, $inPath)
    $g.DrawPath($borderPen, $inPath)

    # Geometric command/key symbol in crisp white
    $strokeW = [float]([Math]::Max(1.6, $size * 0.085))
    $whitePen = New-Object System.Drawing.Pen([System.Drawing.Color]::White, $strokeW)
    $whitePen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $whitePen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $whitePen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round

    $cx = $size / 2.0
    $cy = $size / 2.0
    $s = $size * 0.18

    # Draw clean 'K' glyph with precision vector lines
    $lx = $cx - $s * 0.85
    $rx = $cx + $s * 0.85
    $ty = $cy - $s * 1.05
    $by = $cy + $s * 1.05
    $g.DrawLine($whitePen, $lx, $ty, $lx, $by)
    $g.DrawLine($whitePen, $lx + $s * 0.15, $cy + $s * 0.05, $rx, $ty)
    $g.DrawLine($whitePen, $lx + $s * 0.35, $cy - $s * 0.1, $rx, $by)

    $whitePen.Dispose()
    $borderPen.Dispose()
    $blueBrush.Dispose()
    $bgBrush.Dispose()
    $inPath.Dispose()
    $outerPath.Dispose()
    $g.Dispose()
    return $bmp
}

$sizes = @(16, 32, 48, 256)
$pngBuffers = @()
foreach ($sz in $sizes) {
    $bmp = Render-IconBitmap $sz
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngBuffers += ,($ms.ToArray())
    $ms.Dispose()
    $bmp.Dispose()
}

$outPath = "D:\KeyBindStudio\assets\app.ico"
$fs = [System.IO.File]::Create($outPath)
$bw = New-Object System.IO.BinaryWriter($fs)

# ICO Header
$bw.Write([uint16]0)
$bw.Write([uint16]1)
$bw.Write([uint16]$sizes.Count)

$offset = 6 + (16 * $sizes.Count)
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $sz = $sizes[$i]
    $bVal = if ($sz -ge 256) { [byte]0 } else { [byte]$sz }
    $data = $pngBuffers[$i]
    $bw.Write($bVal)
    $bw.Write($bVal)
    $bw.Write([byte]0)
    $bw.Write([byte]0)
    $bw.Write([uint16]1)
    $bw.Write([uint16]32)
    $bw.Write([uint32]$data.Length)
    $bw.Write([uint32]$offset)
    $offset += $data.Length
}

for ($i = 0; $i -lt $sizes.Count; $i++) {
    $bw.Write($pngBuffers[$i])
}

$bw.Flush()
$bw.Dispose()
$fs.Dispose()
Write-Host "Generated multi-size ICO at $outPath"
