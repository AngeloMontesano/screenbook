# Makes all pictures of the documentation again: German and English, into docs\img.
# Build the app first (.\build.ps1). Takes a few minutes; the normal Screenbook can stay open.
#   -Desktop  also takes the pictures of the capture windows on the real desktop (desk.ps1). For about a minute
#             per language the main screen is covered and the mouse moves by itself: hands off meanwhile.
#   -DesktopOnly  only those.
param(
    [string]$Work = (Join-Path $env:TEMP 'screenbook-doc-shots'),
    [string[]]$Languages = @('de', 'en'),
    [switch]$Desktop,
    [switch]$DesktopOnly
)
$ErrorActionPreference = 'Stop'
try {
    foreach ($lang in $Languages) {
        if (-not $DesktopOnly) {
            & (Join-Path $PSScriptRoot 'start-demo.ps1') -Work $Work -Lang $lang
            & (Join-Path $PSScriptRoot 'shoot.ps1') -Work $Work
        }
        if ($Desktop -or $DesktopOnly) {
            & (Join-Path $PSScriptRoot 'start-demo.ps1') -Work $Work -Lang $lang -Desktop
            # In a process of its own: it has to switch to real screen pixels before anything else has touched the screen.
            & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'desk.ps1') -Work $Work
            if ($LASTEXITCODE) { throw 'The desktop pictures failed.' }
        }
    }
} finally {
    # Stop the demo instance again; it is the one start-demo.ps1 started.
    $state = Join-Path $Work 'state.json'
    if (Test-Path $state) {
        $demo = Get-Content $state -Raw | ConvertFrom-Json
        $p = Get-Process -Id $demo.pid -ErrorAction SilentlyContinue
        if ($p -and $p.Path -eq (Join-Path $Work 'app\ScreenshotDashboard.exe')) { Stop-Process -Id $demo.pid -Force }
        Remove-Item $state
    }
}
Write-Host 'Done.'
