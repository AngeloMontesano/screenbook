# Takes the pictures of the capture windows on the real desktop: selection frame, preview card, text capture,
# scrolling capture, GIF recording and click recording. They are native windows, so a headless browser cannot
# show them. The demo instance must have been started with: start-demo.ps1 -Desktop
#
# For about a minute this script covers the main screen with a backdrop, opens a window with an example page
# on it and moves the mouse. Do not touch mouse or keyboard while it runs. At the end it stops the demo instance.
param(
    [string]$Work = (Join-Path $env:TEMP 'screenbook-doc-shots'),
    [string]$Out = (Join-Path (Split-Path (Split-Path $PSScriptRoot)) 'docs\img')
)
. (Join-Path $PSScriptRoot 'cdp.ps1')
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -ReferencedAssemblies System.Drawing @'
using System; using System.Drawing; using System.Runtime.InteropServices;
public static class Desk {
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool IsProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, int data, UIntPtr extra);
    [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct CURSORINFO { public int cbSize, flags; public IntPtr hCursor; public POINT pos; }
    [StructLayout(LayoutKind.Sequential)] struct ICONINFO { public bool fIcon; public int xHotspot, yHotspot; public IntPtr hbmMask, hbmColor; }
    [DllImport("user32.dll")] static extern bool GetCursorInfo(ref CURSORINFO info);
    [DllImport("user32.dll")] static extern bool GetIconInfo(IntPtr icon, out ICONINFO info);
    [DllImport("user32.dll")] static extern bool DrawIconEx(IntPtr hdc, int x, int y, IntPtr icon, int w, int h, int step, IntPtr brush, int flags);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
    // A picture of the screen has no mouse pointer in it; this draws the current one.
    public static void DrawCursor(Graphics g, int originX, int originY) {
        var ci = new CURSORINFO(); ci.cbSize = Marshal.SizeOf(typeof(CURSORINFO));
        if (!GetCursorInfo(ref ci) || ci.flags != 1) return;
        ICONINFO ii; if (!GetIconInfo(ci.hCursor, out ii)) return;
        if (ii.hbmMask != IntPtr.Zero) DeleteObject(ii.hbmMask);
        if (ii.hbmColor != IntPtr.Zero) DeleteObject(ii.hbmColor);
        IntPtr hdc = g.GetHdc();
        try { DrawIconEx(hdc, ci.pos.X - ii.xHotspot - originX, ci.pos.Y - ii.yHotspot - originY, ci.hCursor, 0, 0, 0, IntPtr.Zero, 3); }
        finally { g.ReleaseHdc(hdc); }
    }
}
'@

# Work in real screen pixels, also where Windows scales the display.
[void][Desk]::SetProcessDPIAware()
if (-not [Desk]::IsProcessDPIAware()) { throw 'Run desk.ps1 in a PowerShell of its own (make.ps1 does): this one has already settled on scaled screen coordinates.' }
$g0 = [Drawing.Graphics]::FromHwnd([IntPtr]::Zero); $k = $g0.DpiX / 96.0; $g0.Dispose()
$state = Get-Content (Join-Path $Work 'state.json') -Raw | ConvertFrom-Json
if (-not $state.desktop) { throw 'Start the demo instance with: start-demo.ps1 -Desktop' }
$dir = Join-Path $Out $state.lang
New-Item -ItemType Directory -Force $dir | Out-Null
if ($state.url -notmatch 'localhost:(\d+)/\?t=(.+)$') { throw 'state.json has no address of the demo instance.' }
$api = "http://localhost:$($Matches[1])/api/"; $token = $Matches[2]
function Get-Count { @((Invoke-RestMethod ($api + 'library') -Method Post -Headers @{ 'X-Token' = $token } -ContentType 'application/json' -Body '{}' -TimeoutSec 30).entries).Count }

$wa = [Windows.Forms.Screen]::PrimaryScreen.WorkingArea
$screen = [Windows.Forms.Screen]::PrimaryScreen.Bounds
# Sizes as they would be at 100 %, multiplied by the display scaling.
$cw = [int](1200 * $k); $ch = [int](800 * $k); $ww = [int](1040 * $k); $wh = [int](640 * $k)
if ($wa.Width -lt $cw -or $wa.Height -lt $ch) { throw "The main screen is too small for the pictures (needs $cw x $ch)." }
# Two places for the example window: bottom right, where the preview card and notifications appear, and top
# centre, where the bar of the click recording sits.
$stages = @{
    corner = @{ crop = New-Object Drawing.Rectangle ($wa.Right - $cw), ($wa.Bottom - $ch), $cw, $ch; dx = [int](50 * $k); dy = [int](72 * $k) }
    top    = @{ crop = New-Object Drawing.Rectangle ($wa.X + [int](($wa.Width - $cw) / 2)), $wa.Y, $cw, $ch; dx = [int](80 * $k); dy = [int](96 * $k) }
}
$script:stage = $stages.corner

function Wait([int]$Ms) {
    $until = [DateTime]::UtcNow.AddMilliseconds($Ms)
    do { [Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 25 } while ([DateTime]::UtcNow -lt $until)
}
function Move-To([int]$X, [int]$Y) { [void][Desk]::SetCursorPos($X, $Y) }
function Glide([int]$X, [int]$Y, [int]$Steps = 14) {
    $from = [Windows.Forms.Cursor]::Position
    foreach ($i in 1..$Steps) { Move-To ($from.X + ($X - $from.X) * $i / $Steps) ($from.Y + ($Y - $from.Y) * $i / $Steps); Wait 18 }
}
function Press { [Desk]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero) }
function Release { [Desk]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero) }
function Click-At([int]$X, [int]$Y) { Glide $X $Y; Wait 120; Press; Wait 60; Release }
function Drag([int]$X1, [int]$Y1, [int]$X2, [int]$Y2) { Glide $X1 $Y1 6; Wait 150; Press; Wait 80; Glide $X2 $Y2 20; Wait 250 }
# The demo instance listens to Ctrl+Alt+Shift+F13..F17 (start-demo.ps1 -Desktop), keys no keyboard has.
$keys = @{ region = 0x7C; text = 0x7D; scrolling = 0x7E; gif = 0x7F; clicks = 0x80 }
function Hotkey([string]$Mode) {
    $all = 0x11, 0x12, 0x10, $keys[$Mode]
    foreach ($k in $all) { [Desk]::keybd_event($k, 0, 0, [UIntPtr]::Zero) }
    Wait 60
    [array]::Reverse($all)
    foreach ($k in $all) { [Desk]::keybd_event($k, 0, 2, [UIntPtr]::Zero) }
}
function Shot([string]$Name) {
    $c = $script:stage.crop
    $bmp = New-Object Drawing.Bitmap $c.Width, $c.Height
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($c.X, $c.Y, 0, 0, $c.Size)
    [Desk]::DrawCursor($g, $c.X, $c.Y)
    $g.Dispose()
    $bmp.Save((Join-Path $dir "$Name.png"), [Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    Write-Host ("  {0,-24} {1,5:0} s" -f "$Name.png", $script:clock.Elapsed.TotalSeconds)
}
function Set-Stage([string]$Name) {
    $script:stage = $stages[$Name]
    $c = $script:stage.crop
    [void][Desk]::SetWindowPos($script:hwnd, [IntPtr]::Zero, $c.X + $script:stage.dx, $c.Y + $script:stage.dy, $ww, $wh, 0x14)
    Wait 500
}
function Show-Scene([string]$Name) { Invoke-Js "location.hash = '#$Name'; window.scrollTo(0, 0);" | Out-Null; Wait 500 }
# Screen position of a point inside the element: fractions of its width and height.
function Point-In([string]$Selector, [double]$Fx, [double]$Fy) {
    $p = Invoke-Js "const r = document.querySelector('$Selector').getBoundingClientRect(); const b = (outerWidth - innerWidth) / 2, k = devicePixelRatio; return [(screenX + b + r.x + r.width * $Fx) * k, (screenY + outerHeight - innerHeight - b + r.y + r.height * $Fy) * k];"
    @([int]$p[0], [int]$p[1])
}
function Wait-NewCapture([int]$Before, [int]$Seconds = 40) {
    foreach ($try in 1..($Seconds * 2)) { Wait 500; if ((Get-Count) -gt $Before) { return } }
    Write-Warning 'The capture did not arrive in the library.'
}

$script:clock = [Diagnostics.Stopwatch]::StartNew()
$cursorBefore = [Windows.Forms.Cursor]::Position
$clipBefore = if ([Windows.Forms.Clipboard]::ContainsText()) { [Windows.Forms.Clipboard]::GetText() } else { $null }
$backdrop = $null
try {
    # Backdrop: hides whatever is open on the main screen, so nothing private ends up in a picture.
    $paper = New-Object Drawing.Bitmap $screen.Width, $screen.Height
    $g = [Drawing.Graphics]::FromImage($paper)
    $brush = New-Object Drawing.Drawing2D.LinearGradientBrush (New-Object Drawing.Rectangle 0, 0, $screen.Width, $screen.Height), ([Drawing.Color]::FromArgb(23, 37, 84)), ([Drawing.Color]::FromArgb(13, 116, 144)), 35.0
    $g.FillRectangle($brush, 0, 0, $screen.Width, $screen.Height); $g.Dispose()
    $backdrop = New-Object Windows.Forms.Form
    $backdrop.FormBorderStyle = 'None'; $backdrop.StartPosition = 'Manual'; $backdrop.ShowInTaskbar = $false
    $backdrop.Bounds = New-Object Drawing.Rectangle $screen.X, $screen.Y, $screen.Width, $wa.Height
    $backdrop.BackgroundImage = $paper; $backdrop.TopMost = $true
    $backdrop.Show(); Wait 200
    $backdrop.TopMost = $false; Wait 100

    $stageProfile = Join-Path $Work 'edge-stage'
    if (Test-Path $stageProfile) { Remove-Item $stageProfile -Recurse -Force }
    $page = 'file:///' + (Join-Path $PSScriptRoot 'demo.html').Replace('\', '/').Replace(' ', '%20')
    $c = $script:stage.crop
    Start-Cdp $stageProfile -Port 9378 -App ($page + '#sales') -Window @([int](($c.X + $script:stage.dx) / $k), [int](($c.Y + $script:stage.dy) / $k), 1040, 640)
    foreach ($try in 1..50) { $script:edge.Refresh(); if ($script:edge.MainWindowHandle -ne [IntPtr]::Zero) { break }; Wait 200 }
    $script:hwnd = $script:edge.MainWindowHandle
    if ($script:hwnd -eq [IntPtr]::Zero) { throw 'The example window did not open.' }
    # In front of the backdrop without taking the keyboard away from the program in use.
    [void][Desk]::SetWindowPos($script:hwnd, [IntPtr](-1), 0, 0, 0, 0, 0x13)
    [void][Desk]::SetWindowPos($script:hwnd, [IntPtr](-2), 0, 0, 0, 0, 0x13)
    Set-Stage 'corner'
    Invoke-Js "document.title = 'Nordwind Analytics';" | Out-Null
    Wait 2500
    # Only the example page may be open. Anything else would be a window of its own that could get into the pictures.
    if ((Get-CdpPageCount) -ne 1) { throw 'The example browser opened a page by itself. No pictures taken.' }
    Write-Host "Desktop pictures ($($state.lang)):"

    # Region: drag a frame, let go, the preview card appears.
    $a = Point-In '#sales .chart' -0.04 -0.22; $b = Point-In '#sales .chart' 1.04 1.12
    $n = Get-Count
    Hotkey 'region'; Wait 1000
    Drag $a[0] $a[1] $b[0] $b[1]
    Shot 'capture-region'
    Release; Wait-NewCapture $n; Wait 900
    Glide ($b[0] - [int](160 * $k)) ($b[1] - [int](120 * $k))
    Shot 'capture-preview'
    Wait 8500

    # Text: the frame goes around a paragraph, the text lands in the clipboard.
    Show-Scene 'notes'
    $a = Point-In '#notes ul' -0.02 -0.06; $b = Point-In '#notes ul' 0.9 1.06
    Hotkey 'text'; Wait 1000
    Drag $a[0] $a[1] $b[0] $b[1]
    Release; Wait 3200
    Shot 'capture-text'
    if ([Windows.Forms.Clipboard]::ContainsText()) { [IO.File]::WriteAllText((Join-Path $Work "text-$($state.lang).txt"), [Windows.Forms.Clipboard]::GetText(), (New-Object Text.UTF8Encoding $false)) }
    Wait 5500

    # Scrolling window: one click, Screenbook scrolls and joins the pieces.
    Show-Scene 'landing'
    $a = Point-In 'html' 0.5 0.55
    $n = Get-Count
    Hotkey 'scrolling'; Wait 1000
    Glide $a[0] $a[1]; Wait 500
    Press; Wait 60; Release; Wait 2300
    Shot 'capture-scroll'
    Wait-NewCapture $n; Wait 900
    Shot 'capture-scroll-done'
    Wait 8500

    # GIF: frame, then the red border and the bar with the running time.
    Show-Scene 'sales'
    $a = Point-In '#sales .chart' -0.04 -0.22; $b = Point-In '#sales .chart' 1.04 1.12
    $n = Get-Count
    # Something has to move in a film: the bars of the chart start flat and grow while the recording runs.
    Invoke-Js "document.querySelectorAll('#sales .chart > div').forEach(b => { b.dataset.h = b.style.height; b.style.transition = 'none'; b.style.height = '3%'; });" | Out-Null
    Wait 300
    Hotkey 'gif'; Wait 1000
    Drag $a[0] $a[1] $b[0] $b[1]
    Release; Wait 900
    Invoke-Js "document.querySelectorAll('#sales .chart > div').forEach((b, i) => { b.style.transition = 'height 800ms ease ' + (i * 200) + 'ms'; b.style.height = b.dataset.h; });" | Out-Null
    Glide ($a[0] + [int](240 * $k)) ($a[1] + [int](60 * $k)); Wait 1100
    Shot 'capture-gif'
    Wait 2200
    Hotkey 'gif'
    Wait-NewCapture $n 30
    # The film Screenbook has just written goes into the documentation as it is.
    $film = Get-ChildItem (Join-Path $state.demo '*.gif') | Sort-Object LastWriteTime | Select-Object -Last 1
    if ($film) { Copy-Item $film.FullName (Join-Path $dir 'capture-gif-film.gif') -Force; Write-Host ("  capture-gif-film.gif      {0:0} KB" -f ($film.Length / 1KB)) }
    Wait 8500

    # Click recording: every click becomes a step, the bar at the top counts them.
    Set-Stage 'top'
    Show-Scene 'acct1'
    Hotkey 'clicks'; Wait 1200
    $p = Point-In 'html' 0.95 0.03; Click-At $p[0] $p[1]; Wait 500
    Show-Scene 'acct2'
    $p = Point-In 'html' 0.09 0.3; Click-At $p[0] $p[1]; Wait 500
    Show-Scene 'acct3'
    $p = Point-In 'html' 0.6 0.5; Click-At $p[0] $p[1]; Wait 800
    Shot 'capture-clicks'
    if ((Get-CdpPageCount) -ne 1) { $script:foreign = $true }
} catch {
    # Close a selection frame that may still be open, it covers every screen.
    Release
    [Desk]::keybd_event(0x1B, 0, 0, [UIntPtr]::Zero); [Desk]::keybd_event(0x1B, 0, 2, [UIntPtr]::Zero)
    throw
} finally {
    # Stop the demo instance right away: its click recording would otherwise go on. It is the one start-demo.ps1 started.
    $p = Get-Process -Id $state.pid -ErrorAction SilentlyContinue
    if ($p -and $p.Path -eq (Join-Path $Work 'app\ScreenshotDashboard.exe')) { Stop-Process -Id $state.pid -Force; [void]$p.WaitForExit(5000) }
    try { Stop-Cdp } catch { }
    # The browser profile is not kept.
    foreach ($try in 1..10) { try { if (Test-Path $stageProfile) { Remove-Item $stageProfile -Recurse -Force -ErrorAction Stop }; break } catch { Start-Sleep -Milliseconds 500 } }
    if ($backdrop) { $backdrop.Close(); $backdrop.Dispose() }
    Move-To $cursorBefore.X $cursorBefore.Y
    if ($clipBefore) { try { [Windows.Forms.Clipboard]::SetText($clipBefore) } catch { } }
}
if ($script:foreign) {
    Get-ChildItem (Join-Path $dir 'capture-*.png') | Where-Object { $_.Name -ne 'capture-menu.png' } | Remove-Item -Force
    throw 'The example browser opened a page by itself during the run. The pictures were deleted.'
}
