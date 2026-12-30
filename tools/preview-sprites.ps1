# Renders every kaiju mood from the sprite sheet into one PNG, so you can check art edits
# without building the app.
#   pwsh tools/preview-sprites.ps1                 -> docs/kaiju-moods.png
#   pwsh tools/preview-sprites.ps1 -Scale 10 -OutPng my-preview.png
param(
    [string]$SpriteFile = (Join-Path $PSScriptRoot '..\src\KaijuMonitor\Kaiju\kaiju.sprites'),
    [string]$OutPng = (Join-Path $PSScriptRoot '..\docs\kaiju-moods.png'),
    [int]$Scale = 6
)
Add-Type -AssemblyName System.Drawing

$palette = @{}; $sprites = @{}; $overlays = @{}
$mode = ''; $name = ''
foreach ($raw in Get-Content $SpriteFile) {
    $line = $raw.TrimEnd()
    if ($line -eq '' -or $line.StartsWith('#')) { continue }
    if ($line -eq '!palette') { $mode = 'p'; continue }
    if ($line -match '^!sprite (\w+)') { $mode = 's'; $name = $Matches[1]; $sprites[$name] = [System.Collections.Generic.List[string]]::new(); continue }
    if ($line -match '^!overlay (\w+)') { $mode = 'o'; $name = $Matches[1]; $overlays[$name] = [System.Collections.Generic.List[string]]::new(); continue }
    switch ($mode) {
        'p' { $c, $hex = $line -split '\s+'; $palette[[char]$c] = [System.Drawing.ColorTranslator]::FromHtml("#$hex") }
        's' { $sprites[$name].Add($line) }
        'o' { $overlays[$name].Add($line) }
    }
}
foreach ($k in $sprites.Keys) {
    $w = $sprites[$k][0].Length
    $i = 0; foreach ($r in $sprites[$k]) { if ($r.Length -ne $w) { Write-Warning "$k row $i has length $($r.Length), expected $w" }; $i++ }
}

function New-Canvas { param($w, $h) ,(New-Object 'char[,]' $w, $h) }
function Draw-Sprite($canvas, $rows, $ox, $oy) {
    for ($y = 0; $y -lt $rows.Count; $y++) { for ($x = 0; $x -lt $rows[$y].Length; $x++) {
        $c = $rows[$y][$x]; if ($c -ne '.') { $canvas[($ox + $x), ($oy + $y)] = $c } } }
}
function Draw-Overlay($canvas, $lines, $ox, $oy) {
    foreach ($l in $lines) { $row, $content = $l -split '\|', 2; $row = [int]$row
        for ($x = 0; $x -lt $content.Length; $x++) { $c = $content[$x]
            if ($c -eq '_') { $canvas[($ox + $x), ($oy + $row)] = [char]0 } elseif ($c -ne '.') { $canvas[($ox + $x), ($oy + $row)] = $c } } }
}

$W = 42; $H = 32
$frames = @(
    @{ n = 'sleep';  ov = @('blink');            fx = @(@('zBig', 26, 1), @('zSmall', 22, 4)); spine = 'C8E6C9' },
    @{ n = 'chill';  ov = @();                   fx = @(); spine = 'E8F5E9' },
    @{ n = 'busy';   ov = @('lookup','stepBack'); fx = @(); spine = 'E8F5E9' },
    @{ n = 'warm';   ov = @('stepFront');        fx = @(@('sweat', 14, 9), @('sweat', 31, 11)); spine = 'FFB74D' },
    @{ n = 'hot';    ov = @('roar');             fx = @(@('breath', 30, 14), @('smoke', 17, 1), @('sweat', 14, 10)); spine = '4FC3F7' },
    @{ n = 'stuffed'; ov = @('cheeks');          fx = @(); spine = 'E8F5E9' }
)
$sheet = New-Object System.Drawing.Bitmap ($W * $Scale * $frames.Count + 10 * ($frames.Count - 1)), ($H * $Scale)
$g = [System.Drawing.Graphics]::FromImage($sheet); $g.Clear([System.Drawing.Color]::FromArgb(255, 40, 44, 52))
$fi = 0
foreach ($f in $frames) {
    $cv = New-Canvas $W $H
    Draw-Sprite $cv $sprites['kaiju'] 2 7
    foreach ($o in $f.ov) { Draw-Overlay $cv $overlays[$o] 2 7 }
    foreach ($e in $f.fx) { Draw-Sprite $cv $sprites[$e[0]] $e[1] $e[2] }
    $pal = $palette.Clone(); $pal[[char]'S'] = [System.Drawing.ColorTranslator]::FromHtml("#$($f.spine)")
    $baseX = $fi * ($W * $Scale + 10)
    for ($y = 0; $y -lt $H; $y++) { for ($x = 0; $x -lt $W; $x++) { $c = $cv[$x, $y]
        if ($c -ne [char]0) { $b = New-Object System.Drawing.SolidBrush $pal[$c]; $g.FillRectangle($b, $baseX + $x * $Scale, $y * $Scale, $Scale, $Scale); $b.Dispose() } } }
    $fi++
}
$OutPng = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutPng)
$sheet.Save($OutPng, [System.Drawing.Imaging.ImageFormat]::Png)
"saved $OutPng"
