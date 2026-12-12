# Makes all pictures of the documentation again: German and English, into docs\img.
# Build the app first (.\build.ps1). Takes a few minutes; the normal Screenbook can stay open.
param(
    [string]$Work = (Join-Path $env:TEMP 'screenbook-doc-shots'),
    [string[]]$Languages = @('de', 'en')
)
$ErrorActionPreference = 'Stop'
try {
    foreach ($lang in $Languages) {
        & (Join-Path $PSScriptRoot 'start-demo.ps1') -Work $Work -Lang $lang
        & (Join-Path $PSScriptRoot 'shoot.ps1') -Work $Work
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
