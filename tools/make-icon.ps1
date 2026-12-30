# Builds the app icon (src/KaijuMonitor/Assets/kaiju.ico) from the kaiju's head in the sprite sheet,
# with crisp nearest-neighbour scaling at 16, 32, 48, 64, 128 and 256 px.
#   pwsh tools/make-icon.ps1
param(
    [string]$SpriteFile = (Join-Path $PSScriptRoot '..\src\KaijuMonitor\Kaiju\kaiju.sprites'),
    [string]$OutIco = (Join-Path $PSScriptRoot '..\src\KaijuMonitor\Assets\kaiju.ico')
)
Add-Type -AssemblyName System.Drawing

# Same crop as KaijuAnimator.HeadPixels: 16x16 starting at column 12, row 1 of the kaiju sprite.
$CropX = 12; $CropY = 1; $Size = 16
$SpineColor = 'E8F5E9'

$palette = @{}; $kaiju = [System.Collections.Generic.List[string]]::new(); $mode = ''
foreach ($raw in Get-Content $SpriteFile) {
    $line = $raw.TrimEnd()
    if ($line -eq '' -or $line.StartsWith('#')) { continue }
    if ($line.StartsWith('!')) { $mode = $line; continue }
    if ($mode -eq '!palette') { $c, $hex = $line -split '\s+'; $palette[[char]$c] = $hex }
    elseif ($mode -eq '!sprite kaiju') { $kaiju.Add($line) }
}
$palette[[char]'S'] = $SpineColor

$images = foreach ($px in 16, 32, 48, 64, 128, 256) {
    $scale = $px / $Size
    $bmp = New-Object System.Drawing.Bitmap $px, $px, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    for ($y = 0; $y -lt $Size; $y++) {
        for ($x = 0; $x -lt $Size; $x++) {
            $c = $kaiju[$CropY + $y][$CropX + $x]
            if ($c -eq '.') { continue }
            $brush = New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml('#' + $palette[$c]))
            $g.FillRectangle($brush, [int]($x * $scale), [int]($y * $scale), [int][math]::Ceiling($scale), [int][math]::Ceiling($scale))
            $brush.Dispose()
        }
    }
    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    [pscustomobject]@{ Size = $px; Bytes = $ms.ToArray() }
}

# ICO container with PNG-compressed entries (supported since Windows Vista).
$OutIco = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutIco)
New-Item -ItemType Directory -Force (Split-Path $OutIco) | Out-Null
$fs = [System.IO.File]::Create($OutIco)
$w = New-Object System.IO.BinaryWriter $fs
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$images.Count)
$offset = 6 + 16 * $images.Count
foreach ($img in $images) {
    $dim = if ($img.Size -ge 256) { 0 } else { $img.Size }
    $w.Write([byte]$dim); $w.Write([byte]$dim); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$img.Bytes.Length); $w.Write([uint32]$offset)
    $offset += $img.Bytes.Length
}
foreach ($img in $images) { $w.Write($img.Bytes) }
$w.Dispose()
"saved $OutIco"
