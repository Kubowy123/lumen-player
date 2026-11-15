# Generuje Assets/lumen.ico (256x256 PNG w kontenerze ICO).
# Uruchamiane jednorazowo; wynik jest commitowany razem z projektem.
param(
    [string]$OutputPath = "$PSScriptRoot\..\src\LumenPlayer.App\Assets\lumen.ico"
)

Add-Type -AssemblyName System.Drawing

$size = 256
$bitmap = New-Object System.Drawing.Bitmap($size, $size)
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$graphics.Clear([System.Drawing.Color]::Transparent)

# Tlo: zaokraglony kwadrat z pionowym gradientem.
$rect = New-Object System.Drawing.Rectangle(8, 8, 240, 240)
$path = New-Object System.Drawing.Drawing2D.GraphicsPath
$radius = 52
$d = $radius * 2
$path.AddArc($rect.X, $rect.Y, $d, $d, 180, 90)
$path.AddArc($rect.Right - $d, $rect.Y, $d, $d, 270, 90)
$path.AddArc($rect.Right - $d, $rect.Bottom - $d, $d, $d, 0, 90)
$path.AddArc($rect.X, $rect.Bottom - $d, $d, $d, 90, 90)
$path.CloseFigure()

$top = [System.Drawing.Color]::FromArgb(255, 28, 33, 42)
$bottom = [System.Drawing.Color]::FromArgb(255, 12, 15, 20)
$brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
    (New-Object System.Drawing.Point(0, 8)),
    (New-Object System.Drawing.Point(0, 248)),
    $top, $bottom)
$graphics.FillPath($brush, $path)

# Delikatna obwodka.
$pen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(60, 255, 180, 84), 2)
$graphics.DrawPath($pen, $path)

# Symbol odtwarzania w kolorze akcentu.
$accent = [System.Drawing.Color]::FromArgb(255, 255, 180, 84)
$triangle = @(
    (New-Object System.Drawing.PointF(104, 78)),
    (New-Object System.Drawing.PointF(186, 128)),
    (New-Object System.Drawing.PointF(104, 178))
)
$accentBrush = New-Object System.Drawing.SolidBrush($accent)
$graphics.FillPolygon($accentBrush, [System.Drawing.PointF[]]$triangle)

# Pasek postepu pod symbolem.
$barBg = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 45, 52, 64))
$graphics.FillRectangle($barBg, 72, 204, 112, 8)
$graphics.FillRectangle($accentBrush, 72, 204, 68, 8)

$graphics.Dispose()

# PNG do pamieci.
$pngStream = New-Object System.IO.MemoryStream
$bitmap.Save($pngStream, [System.Drawing.Imaging.ImageFormat]::Png)
$bitmap.Dispose()
$pngBytes = $pngStream.ToArray()
$pngStream.Dispose()

# Kontener ICO z pojedynczym obrazem PNG (obslugiwany od Windows Vista).
$directory = Split-Path -Parent $OutputPath
if (-not (Test-Path $directory)) {
    New-Item -ItemType Directory -Path $directory -Force | Out-Null
}

$file = [System.IO.File]::Create($OutputPath)
$writer = New-Object System.IO.BinaryWriter($file)
$writer.Write([UInt16]0)          # reserved
$writer.Write([UInt16]1)          # type: icon
$writer.Write([UInt16]1)          # image count
$writer.Write([Byte]0)            # width 256
$writer.Write([Byte]0)            # height 256
$writer.Write([Byte]0)            # palette
$writer.Write([Byte]0)            # reserved
$writer.Write([UInt16]1)          # planes
$writer.Write([UInt16]32)         # bpp
$writer.Write([UInt32]$pngBytes.Length)
$writer.Write([UInt32]22)         # offset
$writer.Write($pngBytes)
$writer.Dispose()

Write-Host "Zapisano $OutputPath ($($pngBytes.Length) B)"
