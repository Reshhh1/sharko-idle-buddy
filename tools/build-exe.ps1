# build-exe.ps1 - turns Sharko into one double-clickable dist\SharkoIdleBuddy.exe for sharing.
#
# WHAT it does:
#   1. compiles desktop\*.cs in memory (Add-Type) just to DRAW Sharko, and saves that drawing as the
#      app icon (dist\sharko.ico) - so the icon always matches the current art, no image files to keep.
#   2. compiles desktop\*.cs into a real .exe with csc.exe, the C# compiler that ships with Windows
#      (.NET Framework 4.x), so nothing has to be installed. The .exe starts at Program.Main.
# WHY csc.exe and not dotnet: every Windows 10/11 PC already has .NET Framework 4.8, so friends can
#   just double-click the .exe; no runtime download, no installer.
# HOW to use:  powershell -NoProfile -ExecutionPolicy Bypass -File tools\build-exe.ps1
#   Output: dist\SharkoIdleBuddy.exe (dist\ is git-ignored; ship it as a GitHub Release asset).
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$desk = Join-Path $root 'desktop'
$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force -Path $dist | Out-Null
$src = @(Get-ChildItem -Path $desk -Filter *.cs | ForEach-Object { $_.FullName })

# ---------- 1. icon: draw Sharko at a few sizes and pack the PNGs into an .ico ----------
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
Add-Type -ReferencedAssemblies PresentationFramework, PresentationCore, WindowsBase, System.Xaml -Path $src

function Get-SharkoPng([int]$size) {
    # Sharko spans about 160 x 160 DIPs (snout to back plates, feet to plate tips); fit that into $size.
    $k = $size / 165.0
    $pose = New-Object Sharko.Pose
    $pose.Reset(1); $pose.ShadowA = 0
    $dv = New-Object System.Windows.Media.DrawingVisual
    $dc = $dv.RenderOpen()
    $dc.PushTransform((New-Object System.Windows.Media.ScaleTransform($k, $k)))
    [Sharko.SharkoArt]::Draw($dc, $pose, 90, 150)   # feet point inside the 165x165 box
    $dc.Pop(); $dc.Close()
    $rtb = New-Object System.Windows.Media.Imaging.RenderTargetBitmap($size, $size, 96, 96, [System.Windows.Media.PixelFormats]::Pbgra32)
    $rtb.Render($dv)
    $enc = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
    $enc.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($rtb))
    $ms = New-Object System.IO.MemoryStream
    $enc.Save($ms)
    return , $ms.ToArray()
}

# ICO file = 6-byte header + one 16-byte entry per image + the PNG bytes (PNG icons work on Windows Vista+).
$sizes = 16, 32, 48, 256
$pngs = @($sizes | ForEach-Object { , (Get-SharkoPng $_) })
$ico = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter($ico)
$w.Write([UInt16]0); $w.Write([UInt16]1); $w.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $dim = if ($s -ge 256) { 0 } else { $s }   # 0 means 256 in the ICO format
    $w.Write([byte]$dim); $w.Write([byte]$dim); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([UInt16]1); $w.Write([UInt16]32)
    $w.Write([UInt32]$pngs[$i].Length); $w.Write([UInt32]$offset)
    $offset += $pngs[$i].Length
}
foreach ($p in $pngs) { $w.Write($p) }
$w.Flush()
$iconPath = Join-Path $dist 'sharko.ico'
[System.IO.File]::WriteAllBytes($iconPath, $ico.ToArray())
[System.IO.File]::WriteAllBytes((Join-Path $dist 'sharko-256.png'), $pngs[3])   # handy for the README/release page
Write-Output "icon   -> $iconPath"

# ---------- 2. compile the .exe ----------
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fw 'csc.exe'
if (-not (Test-Path $csc)) { throw "csc.exe not found at $csc (.NET Framework 4.x is missing?)" }
$exe = Join-Path $dist 'SharkoIdleBuddy.exe'
# Windows locks a running .exe, so csc can't overwrite it. Say so plainly instead of a cryptic CS0016.
if (Get-Process -Name SharkoIdleBuddy -ErrorAction SilentlyContinue) {
    throw "SharkoIdleBuddy.exe is running. Quit it first (right-click Sharko -> Bye Sharko), then build again."
}
$cscArgs = @('/nologo', '/target:winexe', '/optimize+', '/platform:anycpu',
    "/out:$exe", "/win32icon:$iconPath",
    "/r:$fw\WPF\PresentationFramework.dll", "/r:$fw\WPF\PresentationCore.dll",
    "/r:$fw\WPF\WindowsBase.dll", "/r:$fw\System.Xaml.dll") + $src
& $csc @cscArgs
if ($LASTEXITCODE -ne 0) { throw "csc.exe failed (exit $LASTEXITCODE)" }
$kb = [math]::Round((Get-Item $exe).Length / 1KB)
Write-Output "exe    -> $exe ($kb KB)"
