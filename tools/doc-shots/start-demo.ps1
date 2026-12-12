# Starts a second Screenbook with its own data and a library of invented example screenshots. The pictures
# in the documentation are taken from it (shoot.ps1). The normal Screenbook and its data are not touched.
#   -Work   folder for the instance's data, a copy of the exe and the results
#   -Lang   interface language of the instance, de or en
#   -Desktop  for desk.ps1: capture shortcuts on keys no keyboard has, and captures do not go to the clipboard
param(
    [string]$Work = (Join-Path $env:TEMP 'screenbook-doc-shots'),
    [ValidateSet('de', 'en')][string]$Lang = 'de',
    [switch]$Desktop
)
. (Join-Path $PSScriptRoot 'cdp.ps1')

$repo = Split-Path (Split-Path $PSScriptRoot)
$exe = Join-Path $repo 'ScreenshotDashboard.exe'
if (-not (Test-Path $exe)) { throw 'Build the app first: .\build.ps1' }
$demo = Join-Path $env:PUBLIC 'Pictures\Screenbook-Demo\Screenshots'
$data = Join-Path $Work 'profile'
$state = Join-Path $Work 'state.json'
$utf8 = New-Object Text.UTF8Encoding $false

# A demo instance that is still running is stopped first; it is the one this script started.
if (Test-Path $state) {
    $old = Get-Content $state -Raw | ConvertFrom-Json
    $p = Get-Process -Id $old.pid -ErrorAction SilentlyContinue
    if ($p -and $p.Path -eq (Join-Path $Work 'app\ScreenshotDashboard.exe')) { Stop-Process -Id $old.pid -Force; [void]$p.WaitForExit(5000) }
}
foreach ($dir in $data, (Join-Path $Work 'app'), (Join-Path $Work 'edge'), (Split-Path $demo)) {
    if (Test-Path $dir) { Remove-Item $dir -Recurse -Force }
}
New-Item -ItemType Directory -Force $demo, (Join-Path $data 'Roaming'), (Join-Path $Work 'app') | Out-Null

# The example screenshots: scene in demo.html, size, time taken and what Screenbook would have noted.
$shots = @(
    @{ scene = 'monitor';  w = 1280; h = 560; time = '2026-10-28 14:05:12'; title = 'Server Monitor – web-staging'; mode = 'Window'; app = 'Microsoft Edge'; process = 'msedge'; tags = @('ops') }
    @{ scene = 'notes';    w = 760;  h = 560; time = '2026-11-19 11:40:03'; title = 'Release notes 2.4.1'; mode = 'Region'; app = 'Microsoft Edge'; process = 'msedge'; tags = @('release') }
    @{ scene = 'landing';  w = 1200; h = 0;   time = '2026-11-26 15:22:47'; title = 'Morning Roast – Landing page'; mode = 'Scrolling'; app = 'Microsoft Edge'; process = 'msedge'; tags = @('design'); note = 'Design review: hero and pricing section.' }
    @{ scene = 'acct1';    w = 1100; h = 560; time = '2026-12-04 10:02:10'; title = 'Nordwind Portal – Dashboard'; mode = 'Region'; app = 'Microsoft Edge'; process = 'msedge'; tags = @('portal'); note = 'Open the menu at the top right and choose “Account settings”.' }
    @{ scene = 'acct2';    w = 1100; h = 560; time = '2026-12-04 10:02:31'; title = 'Nordwind Portal – Notifications'; mode = 'Region'; app = 'Microsoft Edge'; process = 'msedge'; tags = @('portal'); note = 'Switch to “Notifications” in the menu on the left.' }
    @{ scene = 'acct3';    w = 1100; h = 560; time = '2026-12-04 10:02:55'; title = 'Nordwind Portal – Settings saved'; mode = 'Region'; app = 'Microsoft Edge'; process = 'msedge'; tags = @('portal'); note = 'Turn on “Weekly summary” and click “Save changes”.' }
    @{ scene = 'code';     w = 1000; h = 560; time = '2026-12-07 17:48:20'; title = 'deploy.ps1 – Visual Studio Code'; mode = 'Window'; app = 'Visual Studio Code'; process = 'Code'; tags = @('dev') }
    @{ scene = 'error';    w = 620;  h = 330; time = '2026-12-08 08:15:09'; title = 'Cloud Sync'; mode = 'Region'; app = 'Cloud Sync'; process = 'cloudsync'; tags = @('bug'); fav = $true; note = 'Appears after every restart. Ask IT.' }
    @{ scene = 'invoice';  w = 860;  h = 760; time = '2026-12-09 13:30:41'; title = 'Invoice 2026-1184.pdf'; mode = 'Region'; app = 'Microsoft Edge'; process = 'msedge'; tags = @('finance') }
    @{ scene = 'calendar'; w = 1600; h = 560; time = '2026-12-10 08:01:36'; title = 'Team Calendar – Week 50'; mode = 'Full screen'; app = 'Microsoft Edge'; process = 'msedge'; tags = @() }
    @{ scene = 'router';   w = 1180; h = 470; time = '2026-12-10 16:20:15'; title = 'Gateway GW-200 – Connected devices'; mode = 'Region'; app = 'Microsoft Edge'; process = 'msedge'; tags = @('network') }
    @{ scene = 'ticket';   w = 1280; h = 640; time = '2026-12-11 09:31:27'; title = 'Ticket #4812 – VPN connection drops'; mode = 'Window'; app = 'Microsoft Edge'; process = 'msedge'; tags = @('support', 'vpn'); note = 'VPN problem after the update on Monday.' }
    @{ scene = 'sales';    w = 1280; h = 720; time = '2026-12-11 09:12:44'; title = 'Sales Dashboard – Nordwind Analytics'; mode = 'Window'; app = 'Microsoft Edge'; process = 'msedge'; tags = @('report', 'q3'); fav = $true; note = 'Figures for the board meeting on Monday.' }
)

Write-Host 'Drawing the example screenshots...'
Start-Cdp (Join-Path $Work 'edge')
$captures = @{}
try {
    $page = 'file:///' + (Join-Path $PSScriptRoot 'demo.html').Replace('\', '/').Replace(' ', '%20')
    foreach ($s in $shots) {
        $time = [datetime]::ParseExact($s.time, 'yyyy-MM-dd HH:mm:ss', $null)
        $s.file = Join-Path $demo ('Screenshot ' + $time.ToString('yyyy-MM-dd HHmmss') + '.png')
        Set-Viewport $s.w $(if ($s.h) { $s.h } else { 700 })
        Open-Page ($page + '#' + $s.scene) 250
        if (-not $s.h) { Set-Viewport $s.w ([int](Invoke-Js 'return document.documentElement.scrollHeight')); Start-Sleep -Milliseconds 250 }
        Save-Shot $s.file
        (Get-Item $s.file).LastWriteTime = $time
        $captures[$s.file.ToLowerInvariant()] = @{ mode = $s.mode; 'window title' = $s.title; app = $s.app; process = $s.process }
    }
} finally { Stop-Cdp }
# Two copies, so the duplicate search has something to find.
foreach ($copy in @(@{ of = 'sales'; time = '2026-12-11 09:13:02' }, @{ of = 'error'; time = '2026-12-08 08:15:31' })) {
    $time = [datetime]::ParseExact($copy.time, 'yyyy-MM-dd HH:mm:ss', $null)
    $target = Join-Path $demo ('Screenshot ' + $time.ToString('yyyy-MM-dd HHmmss') + '.png')
    Copy-Item ($shots | Where-Object { $_.scene -eq $copy.of }).file $target
    (Get-Item $target).LastWriteTime = $time
}

$settings = @{
    Folders = @(@{ Id = 'demo'; Path = $demo; Recursive = $true; Enabled = $true })
    AutoOcr = $true; OcrLanguage = 'auto'; OpenWindowOnStart = $false
    BackupEnabled = $false; BackupFolder = (Join-Path $data 'Roaming\backups'); BackupKeep = 10
    CaptureFolder = $demo; CaptureFormat = 'png'; CaptureToClipboard = $true; CapturePreview = $true; CaptureDelay = 5
    Hotkeys = @{ region = ''; window = ''; fullscreen = ''; scrolling = ''; delayed = ''; text = ''; clicks = ''; gif = '' }
    CleanupEnabled = $false; CleanupDays = 90; CleanupFolder = (Join-Path (Split-Path $demo) 'Screenshots-Archiv')
    Language = $Lang; AutoUpdateCheck = $true
}
if ($Desktop) {
    $settings.CaptureToClipboard = $false
    $settings.AutoUpdateCheck = $false   # no "update available" notification in the pictures
    $settings.Hotkeys = @{ region = 'Ctrl+Alt+Shift+F13'; text = 'Ctrl+Alt+Shift+F14'; scrolling = 'Ctrl+Alt+Shift+F15'; gif = 'Ctrl+Alt+Shift+F16'; clicks = 'Ctrl+Alt+Shift+F17'; window = ''; fullscreen = ''; delayed = '' }
}
[IO.File]::WriteAllText((Join-Path $data 'Roaming\settings.json'), (ConvertTo-Json $settings -Depth 5), $utf8)
[IO.File]::WriteAllText((Join-Path $data 'Roaming\captures.json'), (ConvertTo-Json $captures -Depth 5), $utf8)

Write-Host 'Starting the demo instance...'
Copy-Item $exe (Join-Path $Work 'app\ScreenshotDashboard.exe')
$env:SCREENBOOK_DATA = $data
$proc = Start-Process (Join-Path $Work 'app\ScreenshotDashboard.exe') -ArgumentList '--tray' -PassThru
$env:SCREENBOOK_DATA = $null
$instanceFile = Join-Path $data 'Local\instance.json'
foreach ($try in 1..60) { if (Test-Path $instanceFile) { break }; Start-Sleep -Milliseconds 250 }
$instance = Get-Content $instanceFile -Raw | ConvertFrom-Json
$api = "http://localhost:$($instance.port)/api/"
function Invoke-Api([string]$Command, $Body = @{}) {
    $bytes = [Text.Encoding]::UTF8.GetBytes((ConvertTo-Json $Body -Depth 6 -Compress))
    Invoke-RestMethod ($api + $Command) -Method Post -Headers @{ 'X-Token' = $instance.token } -ContentType 'application/json' -Body $bytes -TimeoutSec 120
}

# Wait until the folder is read and the text in the pictures is recognised.
$ocr = $null
foreach ($try in 1..240) {
    Start-Sleep -Milliseconds 500
    $st = Invoke-Api 'state'
    $ocr = Invoke-Api 'ocr_index'
    $count = @($ocr.PSObject.Properties).Count
    if (-not $st.scanning -and -not $st.ocr.running -and ($count -ge $shots.Count + 2 -or -not $st.ocr.available)) { break }
}
$library = Invoke-Api 'library'
foreach ($s in $shots) {
    $entry = $library.entries | Where-Object { $_.filePath -eq $s.file }
    if (-not $entry) { Write-Warning "Not in the library: $($s.file)"; continue }
    if ($s.tags.Count) { Invoke-Api 'tags_set' @{ id = $entry.id; tags = @($s.tags) } | Out-Null }
    if ($s.note) { Invoke-Api 'note_set' @{ id = $entry.id; text = $s.note } | Out-Null }
    if ($s.fav) { Invoke-Api 'fav_set' @{ ids = @($entry.id); fav = $true } | Out-Null }
}

$url = "http://localhost:$($instance.port)/?t=$($instance.token)"
[IO.File]::WriteAllText($state, (ConvertTo-Json @{ pid = $proc.Id; url = $url; lang = $Lang; demo = $demo; desktop = [bool]$Desktop }), $utf8)
$summary = "pid=$($proc.Id) entries=$($library.entries.Count) ocrTexts=$(@($ocr.PSObject.Properties).Count) ocrAvailable=$($st.ocr.available) ocrError=$($st.ocr.error) lang=$Lang`r`nurl=$url"
[IO.File]::WriteAllText((Join-Path $Work 'start.log'), $summary, $utf8)
Write-Host $summary
