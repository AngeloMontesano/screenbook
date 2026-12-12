# Takes the pictures for the documentation from the demo instance (start-demo.ps1) and writes them to
# docs\img\<language>. Every picture shows the real interface, driven with real clicks in a headless Edge.
param(
    [string]$Work = (Join-Path $env:TEMP 'screenbook-doc-shots'),
    [string]$Out = (Join-Path (Split-Path (Split-Path $PSScriptRoot)) 'docs\img')
)
. (Join-Path $PSScriptRoot 'cdp.ps1')

$state = Get-Content (Join-Path $Work 'state.json') -Raw | ConvertFrom-Json
$dir = Join-Path $Out $state.lang
New-Item -ItemType Directory -Force $dir | Out-Null

# Helpers that every script in the page can use.
$helpers = @'
const W = (ms) => new Promise(r => setTimeout(r, ms));
const $id = (id) => document.getElementById(id);
const card = (title) => [...document.querySelectorAll('.thumb-card')].find(c => c.querySelector('.thumb-title').textContent.startsWith(title));
const pick = (title, ctrl) => card(title).dispatchEvent(new MouseEvent('click', { bubbles: true, ctrlKey: !!ctrl }));
const box = (el) => { const r = el.getBoundingClientRect(); return { x: r.x, y: r.y, width: r.width, height: r.height }; };
'@
function Run([string]$Body) { Invoke-Js ($helpers + "`n" + $Body) }
function Shot([string]$Name, $Clip) {
    $path = Join-Path $dir "$Name.png"
    if ($Clip) { Save-Shot $path @{ x = [Math]::Max(0, $Clip.x); y = [Math]::Max(0, $Clip.y); width = $Clip.width; height = $Clip.height } } else { Save-Shot $path }
    Write-Host ("  {0,-22} {1,5:0} s" -f "$Name.png", $script:clock.Elapsed.TotalSeconds)
}
# The dialog inside a backdrop, with a little air around it.
function DialogBox([string]$Id, [int]$Pad = 28) {
    $b = Run "return box(`$id('$Id').firstElementChild);"
    @{ x = $b.x - $Pad; y = $b.y - $Pad; width = $b.width + 2 * $Pad; height = $b.height + 2 * $Pad }
}
# A point in the picture that the editor shows, given as fractions of its width and height.
function At([double]$Fx, [double]$Fy) {
    $c = $script:canvas
    @(($c.x + $Fx * $c.width), ($c.y + $Fy * $c.height))
}
function Tool([string]$Name) { Run "document.querySelector('.ed-tool[data-tool=`"$Name`"]').click(); await W(150);" | Out-Null }
function Draw([string]$ToolName, [double]$X1, [double]$Y1, [double]$X2, [double]$Y2) {
    Tool $ToolName
    $a = At $X1 $Y1; $b = At $X2 $Y2
    Invoke-Drag $a[0] $a[1] $b[0] $b[1]
    Start-Sleep -Milliseconds 150
}
function OpenEditor([string]$Title) {
    Run "pick('$Title'); await W(400); `$id('btnEdit').click(); await W(1500);" | Out-Null
    $script:canvas = Run "return box(`$id('edCanvas'));"
}
function CloseEditor { Run "`$id('edBack').click(); await W(600);" | Out-Null }

$script:clock = [Diagnostics.Stopwatch]::StartNew()
Start-Cdp (Join-Path $Work 'edge')
try {
    Set-Viewport 1360 850 1.5
    Open-Page $state.url 1500
    # Questions such as "discard changes?" would stop a browser without a window.
    Run "window.confirm = () => true; document.querySelectorAll('.thumb-card img').forEach(i => { i.loading = 'eager'; }); await W(2500);" | Out-Null

    Write-Host "Pictures ($($state.lang)):"

    # Library with one screenshot selected.
    Run "pick('Sales Dashboard'); await W(900);" | Out-Null
    Shot 'library'

    # The menu behind the capture button.
    Run "`$id('btnCapture').click(); await W(400);" | Out-Null
    $menu = Run "return box(`$id('captureMenu'));"
    Shot 'capture-menu' @{ x = 0; y = 0; width = $menu.x + $menu.width + 40; height = $menu.y + $menu.height + 30 }
    Run "document.body.click(); await W(300);" | Out-Null

    # Search finds words that only exist inside the pictures.
    Run "const s = `$id('searchInput'); s.value = 'weekly'; s.dispatchEvent(new Event('input', { bubbles: true })); await W(700); pick('Nordwind Portal – Notifications'); await W(800); `$id('ocrText').scrollIntoView({ block: 'center' }); await W(300);" | Out-Null
    Shot 'search'
    Run "const s = `$id('searchInput'); s.value = ''; s.dispatchEvent(new Event('input', { bubbles: true })); await W(600);" | Out-Null

    # The detail panel in full: where the picture comes from, tags, note and the text recognised in it.
    Set-Viewport 1360 1500 1.5
    Run "pick('Ticket #4812'); await W(900);" | Out-Null
    $panel = Run "const b = box(`$id('detailPanel')); b.height = Math.min(b.height, `$id('detailContent').getBoundingClientRect().bottom - b.y + 16); return b;"
    Shot 'detail' $panel
    Set-Viewport 1360 850 1.5
    Run "await W(300);" | Out-Null

    # List view.
    Run "document.querySelector('[data-view=`"list`"]').click(); await W(700); pick('Ticket #4812'); await W(700);" | Out-Null
    Shot 'list'
    Run "document.querySelector('[data-view=`"grid`"]').click(); await W(700);" | Out-Null

    # Editor: explain a picture with frame, arrow, text, numbers and marker.
    OpenEditor 'Sales Dashboard'
    Draw 'rect' 0.012 0.085 0.258 0.262
    Draw 'arrow' 0.44 0.47 0.592 0.392
    Tool 'text'
    $p = At 0.285 0.455
    Invoke-Click $p[0] $p[1]
    Start-Sleep -Milliseconds 400
    Send-Text 'Best quarter so far'
    Start-Sleep -Milliseconds 200
    Tool 'step'
    foreach ($spot in @(@(0.262, 0.085), @(0.628, 0.30), @(0.985, 0.30))) { $p = At $spot[0] $spot[1]; Invoke-Click $p[0] $p[1]; Start-Sleep -Milliseconds 150 }
    Draw 'highlight' 0.677 0.615 0.868 0.648
    Tool 'select'
    $p = At 0.5 0.93
    Invoke-Click $p[0] $p[1]
    Start-Sleep -Milliseconds 400
    Shot 'editor'
    CloseEditor

    # Editor: find and pixelate sensitive data.
    OpenEditor 'Ticket #4812'
    Tool 'redact'
    Run "document.querySelector('[data-act=`"redact-run`"]').click(); await W(6000);" | Out-Null
    Shot 'redact'
    CloseEditor

    # Several screenshots become a guide.
    Run "pick('Nordwind Portal – Dashboard'); pick('Nordwind Portal – Notifications', true); pick('Nordwind Portal – Settings saved', true); await W(700);" | Out-Null
    Shot 'multi-select'
    Run "`$id('btnGuide').click(); await W(1200);" | Out-Null
    Shot 'guide' (DialogBox 'guideModal')
    Run "`$id('btnGuideCancel').click(); await W(400); `$id('btnCombine').click(); await W(1500); document.querySelector('[data-layout=`"column`"]').click(); `$id('combineNumbers').click(); await W(1200);" | Out-Null
    Shot 'combine' (DialogBox 'combineModal')
    Run "`$id('btnCombineClose').click(); await W(400); `$id('btnClearSelection').click(); await W(300);" | Out-Null

    # Duplicates.
    Run "document.querySelector('[data-filter=`"dup`"]').click(); await W(4000);" | Out-Null
    Shot 'duplicates'
    Run "document.querySelector('[data-filter=`"all`"]').click(); await W(600);" | Out-Null

    # Settings: language and updates are at the end.
    Run "`$id('btnSettings').click(); await W(1500);" | Out-Null
    Run "const b = `$id('settingsModal').querySelector('.modal-body'); b.scrollTop = b.scrollHeight; await W(500);" | Out-Null
    Run "`$id('btnUpdateCheck').click(); await W(5000);" | Out-Null
    Shot 'settings-updates' (DialogBox 'settingsModal')
    Run "`$id('btnSettingsCancel').click(); await W(400);" | Out-Null

    # Help with the shortcuts.
    Run "`$id('btnHelp').click(); await W(1200);" | Out-Null
    Shot 'help' (DialogBox 'helpModal')
    Run "`$id('btnHelpOk').click(); await W(300);" | Out-Null

    # A short film of the main steps. Each frame is a picture of the page.
    $frames = New-Object Collections.ArrayList
    function Frame([int]$Ms) {
        $path = Join-Path $Work ('frame{0:00}.png' -f $frames.Count)
        Save-Shot $path
        [void]$frames.Add(@{ path = $path; ms = $Ms })
    }
    Set-Viewport 1200 750 1
    Run "pick('Sales Dashboard'); await W(900);" | Out-Null
    Frame 1600
    foreach ($typed in 'we', 'weekly') {
        Run "const s = `$id('searchInput'); s.value = '$typed'; s.dispatchEvent(new Event('input', { bubbles: true })); await W(600);" | Out-Null
        Frame $(if ($typed -eq 'weekly') { 2200 } else { 400 })
    }
    Run "const s = `$id('searchInput'); s.value = ''; s.dispatchEvent(new Event('input', { bubbles: true })); await W(500); pick('Ticket #4812'); await W(700);" | Out-Null
    Frame 1200
    OpenEditor 'Ticket #4812'
    Tool 'redact'
    Frame 1500
    Run "document.querySelector('[data-act=`"redact-run`"]').click(); await W(6000);" | Out-Null
    Frame 2800
    CloseEditor
    OpenEditor 'Sales Dashboard'
    Frame 900
    Draw 'rect' 0.012 0.085 0.258 0.262
    Frame 700
    Draw 'arrow' 0.44 0.47 0.592 0.392
    Frame 700
    Tool 'text'
    $p = At 0.285 0.455
    Invoke-Click $p[0] $p[1]
    Start-Sleep -Milliseconds 400
    Send-Text 'Best quarter so far'
    Tool 'step'
    Frame 700
    foreach ($spot in @(@(0.262, 0.085), @(0.628, 0.30), @(0.985, 0.30))) { $p = At $spot[0] $spot[1]; Invoke-Click $p[0] $p[1]; Start-Sleep -Milliseconds 150; Frame 500 }
    Draw 'highlight' 0.677 0.615 0.868 0.648
    Tool 'select'
    $p = At 0.5 0.93
    Invoke-Click $p[0] $p[1]
    Start-Sleep -Milliseconds 300
    Frame 3000
    CloseEditor
} finally { Stop-Cdp }

# The film is written with Screenbook's own GIF encoder, taken from the exe.
Add-Type -AssemblyName System.Drawing
function Read-Pixels([string]$Path) {
    $bmp = New-Object Drawing.Bitmap $Path
    try {
        $data = $bmp.LockBits((New-Object Drawing.Rectangle 0, 0, $bmp.Width, $bmp.Height), 'ReadOnly', 'Format32bppArgb')
        $pixels = New-Object int[] ($bmp.Width * $bmp.Height)
        [Runtime.InteropServices.Marshal]::Copy($data.Scan0, $pixels, 0, $pixels.Length)
        $bmp.UnlockBits($data)
        return , $pixels
    } finally { $bmp.Dispose() }
}
# Loaded from memory, so the exe file stays free.
$writerType = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Join-Path $Work 'app\ScreenshotDashboard.exe'))).GetTypes() | Where-Object { $_.Name -eq 'GifWriter' }
$file = [IO.File]::Create((Join-Path $dir 'demo.gif'))
try {
    $writer = [Activator]::CreateInstance($writerType, [Reflection.BindingFlags]'Instance, Public, NonPublic', $null, [object[]]@($file, 1200, 750), $null)
    $writeFrame = $writerType.GetMethod('WriteFrame')
    # Typed variables keep the plain arrays the encoder expects; the first frame has no predecessor.
    [int[]]$current = $null
    [int[]]$previous = $null
    foreach ($frame in $frames) {
        $current = Read-Pixels $frame.path
        $arguments = New-Object object[] 3
        $arguments[0] = $current
        if ($frame -ne $frames[0]) { $arguments[1] = $previous }
        $arguments[2] = [int]($frame.ms / 10)
        [void]$writeFrame.Invoke($writer, $arguments)
        $previous = $current
    }
    [void]$writerType.GetMethod('Finish').Invoke($writer, @())
} finally { $file.Dispose() }
Write-Host ("  demo.gif               {0,5:0} s, {1} frames, {2:0} KB" -f $script:clock.Elapsed.TotalSeconds, $frames.Count, ((Get-Item (Join-Path $dir 'demo.gif')).Length / 1KB))
