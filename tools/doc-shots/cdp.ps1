# Drives a headless Microsoft Edge over the DevTools protocol: load a page, run script in it, click, type
# and save what it shows as PNG. Dot-source this file; nothing is installed, Edge ships with Windows.
$ErrorActionPreference = 'Stop'
$script:cdpId = 0
$script:ct = [Threading.CancellationToken]::None
$script:buf = New-Object byte[] 1048576
$script:seg = New-Object 'System.ArraySegment[byte]' -ArgumentList @(, $script:buf)

# With -App the page opens in a visible window of its own (x, y, width, height) instead of a headless browser.
# The profile is a fresh one that stays empty: Edge is started without sign-in, sync and extensions, otherwise it
# would sign the new profile in with the Windows account and fetch that account's bookmarks and extensions.
function Start-Cdp([string]$ProfileDir, [int]$Port = 9377, [string]$App, [int[]]$Window) {
    $script:cdpPort = $Port
    $edge = @("${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe", "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe") |
        Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $edge) { throw 'Microsoft Edge was not found.' }
    $arguments = @('--headless=new', "--remote-debugging-port=$Port", '--remote-allow-origins=*', "--user-data-dir=`"$ProfileDir`"",
        '--no-first-run', '--disable-sync', '--disable-extensions', '--disable-features=msImplicitSignin', '--hide-scrollbars', '--disable-background-timer-throttling', '--disable-renderer-backgrounding',
        '--disable-backgrounding-occluded-windows', '--force-color-profile=srgb', '--window-size=1400,900', 'about:blank')
    if ($App) {
        $arguments = @("--app=$App", "--remote-debugging-port=$Port", '--remote-allow-origins=*', "--user-data-dir=`"$ProfileDir`"", '--no-first-run',
            '--no-default-browser-check', '--disable-sync', '--disable-extensions', '--disable-features=Translate,msImplicitSignin', '--disable-background-timer-throttling', '--disable-renderer-backgrounding', '--disable-backgrounding-occluded-windows',
            '--force-color-profile=srgb', "--window-position=$($Window[0]),$($Window[1])", "--window-size=$($Window[2]),$($Window[3])")
    }
    $script:edge = Start-Process $edge -ArgumentList $arguments -PassThru
    $target = $null
    foreach ($try in 1..50) {
        # Windows PowerShell hands the JSON array on as one object, so it is unrolled first.
        try { $target = Invoke-RestMethod "http://127.0.0.1:$Port/json/list" -TimeoutSec 2 | ForEach-Object { $_ } | Where-Object { $_.type -eq 'page' -and (-not $App -or $_.url -like (($App -split '#')[0] + '*')) } | Select-Object -First 1 } catch { }
        if ($target) { break }
        Start-Sleep -Milliseconds 200
    }
    if (-not $target) { Stop-Process -Id $script:edge.Id -Force; throw 'Edge did not open its DevTools port.' }
    $script:ws = New-Object Net.WebSockets.ClientWebSocket
    [void]$script:ws.ConnectAsync([Uri]$target.webSocketDebuggerUrl, $script:ct).GetAwaiter().GetResult()
    Invoke-Cdp 'Page.enable' | Out-Null
    Invoke-Cdp 'Runtime.enable' | Out-Null
}

# Number of pages the browser has open. More than one means something opened by itself.
function Get-CdpPageCount { @(Invoke-RestMethod "http://127.0.0.1:$script:cdpPort/json/list" -TimeoutSec 5 | ForEach-Object { $_ } | Where-Object { $_.type -eq 'page' }).Count }

function Stop-Cdp {
    try { Invoke-Cdp 'Browser.close' | Out-Null } catch { }
    try { if ($script:edge -and -not $script:edge.WaitForExit(5000)) { Stop-Process -Id $script:edge.Id -Force } } catch { }
}

function Receive-Cdp {
    $ms = New-Object IO.MemoryStream
    do {
        $r = $script:ws.ReceiveAsync($script:seg, $script:ct).GetAwaiter().GetResult()
        $ms.Write($script:buf, 0, $r.Count)
    } while (-not $r.EndOfMessage)
    [Text.Encoding]::UTF8.GetString($ms.ToArray())
}

# Sends one command and waits for its answer; events that arrive in between are dropped.
function Invoke-Cdp([string]$Method, [hashtable]$Params = @{}, [switch]$Raw) {
    $script:cdpId++
    $id = $script:cdpId
    $json = ConvertTo-Json @{ id = $id; method = $Method; params = $Params } -Depth 12 -Compress
    $bytes = [Text.Encoding]::UTF8.GetBytes($json)
    $out = New-Object 'System.ArraySegment[byte]' -ArgumentList @(, $bytes)
    [void]$script:ws.SendAsync($out, [Net.WebSockets.WebSocketMessageType]::Text, $true, $script:ct).GetAwaiter().GetResult()
    $prefix = '{"id":' + $id + ','
    do { $text = Receive-Cdp } until ($text.StartsWith($prefix))
    if ($text.StartsWith($prefix + '"error"')) { throw "$Method failed: $text" }
    if ($Raw) { return $text }
    (ConvertFrom-Json $text).result
}

# Runs the body of an async function in the page and returns its value.
function Invoke-Js([string]$Body) {
    $r = Invoke-Cdp 'Runtime.evaluate' @{ expression = "(async () => { $Body })()"; awaitPromise = $true; returnByValue = $true }
    if ($r.exceptionDetails) { throw "Script failed: $($r.exceptionDetails.exception.description) in: $Body" }
    $r.result.value
}

function Set-Viewport([int]$Width, [int]$Height, [double]$Scale = 1) {
    Invoke-Cdp 'Emulation.setDeviceMetricsOverride' @{ width = $Width; height = $Height; deviceScaleFactor = $Scale; mobile = $false } | Out-Null
}

function Open-Page([string]$Url, [int]$WaitMs = 800) {
    Invoke-Cdp 'Page.navigate' @{ url = $Url } | Out-Null
    foreach ($try in 1..100) {
        Start-Sleep -Milliseconds 100
        if ((Invoke-Js 'return document.readyState') -eq 'complete') { break }
    }
    Start-Sleep -Milliseconds $WaitMs
}

# Saves the viewport, or the rectangle @{x;y;width;height} in page pixels, as PNG.
function Save-Shot([string]$Path, [hashtable]$Clip) {
    $p = @{ format = 'png' }
    if ($Clip) { $p.clip = @{ x = $Clip.x; y = $Clip.y; width = $Clip.width; height = $Clip.height; scale = 1 } }
    $text = Invoke-Cdp 'Page.captureScreenshot' $p -Raw
    $i = $text.IndexOf('"data":"') + 8
    $j = $text.IndexOf('"', $i)
    [IO.File]::WriteAllBytes($Path, [Convert]::FromBase64String($text.Substring($i, $j - $i)))
}

function Send-Mouse([string]$Type, [double]$X, [double]$Y, [int]$Buttons = 0) {
    $p = @{ type = $Type; x = $X; y = $Y; button = 'none'; buttons = $Buttons }
    if ($Type -ne 'mouseMoved') { $p.button = 'left'; $p.clickCount = 1 }
    Invoke-Cdp 'Input.dispatchMouseEvent' $p | Out-Null
}

function Invoke-Click([double]$X, [double]$Y) {
    Send-Mouse 'mouseMoved' $X $Y
    Send-Mouse 'mousePressed' $X $Y 1
    Send-Mouse 'mouseReleased' $X $Y
}

function Invoke-Drag([double]$X1, [double]$Y1, [double]$X2, [double]$Y2, [int]$Steps = 8) {
    Send-Mouse 'mouseMoved' $X1 $Y1
    Send-Mouse 'mousePressed' $X1 $Y1 1
    foreach ($i in 1..$Steps) { Send-Mouse 'mouseMoved' ($X1 + ($X2 - $X1) * $i / $Steps) ($Y1 + ($Y2 - $Y1) * $i / $Steps) 1 }
    Send-Mouse 'mouseReleased' $X2 $Y2
}

function Send-Text([string]$Text) { Invoke-Cdp 'Input.insertText' @{ text = $Text } | Out-Null }

function Send-Key([string]$Key, [int]$Code) {
    foreach ($type in 'rawKeyDown', 'keyUp') {
        Invoke-Cdp 'Input.dispatchKeyEvent' @{ type = $type; key = $Key; code = $Key; windowsVirtualKeyCode = $Code } | Out-Null
    }
}
