# Builds the Store package (MSIX) from an already built ScreenshotDashboard.exe.
# The Store signs the package itself, so the .msix for Partner Center stays unsigned.
#
#   .\packaging\make-msix.ps1 -Version 1.2.3 -IdentityName 12345AngeloMontesano.ScreenshotDashboard `
#       -Publisher "CN=XXXXXXXX-XXXX-XXXX-XXXX-XXXXXXXXXXXX" -PublisherDisplayName "Angelo Montesano"
#
# The three identity values are shown in Partner Center under Product management > Product identity.
param(
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][string]$IdentityName,
    [Parameter(Mandatory)][string]$Publisher,
    [Parameter(Mandatory)][string]$PublisherDisplayName
)
$ErrorActionPreference = 'Stop'

$root = Split-Path $PSScriptRoot
$exe  = Join-Path $root 'ScreenshotDashboard.exe'
if (-not (Test-Path $exe)) { throw "Build first: .\build.ps1 -Version $Version" }
$Version = $Version.TrimStart('v')
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "Version must look like 1.2.3 (got '$Version')" }

$makeappx = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\makeappx.exe" -ErrorAction SilentlyContinue |
    Sort-Object FullName -Descending | Select-Object -First 1
if (-not $makeappx) { throw 'makeappx.exe not found. Install the Windows SDK (winget install Microsoft.WindowsSDK.10.0.26100).' }

$stage = Join-Path $env:TEMP 'ScreenshotDashboard-msix'
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Path $stage | Out-Null
Copy-Item $exe $stage
Copy-Item (Join-Path $root 'LICENSE') $stage

$assets = Join-Path $stage 'Assets'
Start-Process -FilePath $exe -ArgumentList @('--export-logos', "`"$assets`"") -Wait
if (-not (Test-Path (Join-Path $assets 'StoreLogo.png'))) { throw 'Logo export failed' }

function ConvertTo-XmlText([string]$s) { [Security.SecurityElement]::Escape($s) }
$manifest = Get-Content (Join-Path $PSScriptRoot 'AppxManifest.xml') -Raw
$manifest = $manifest.Replace('{IDENTITY_NAME}', (ConvertTo-XmlText $IdentityName)).
                      Replace('{PUBLISHER}', (ConvertTo-XmlText $Publisher)).
                      Replace('{PUBLISHER_DISPLAY_NAME}', (ConvertTo-XmlText $PublisherDisplayName)).
                      Replace('{VERSION}', $Version)
[IO.File]::WriteAllText((Join-Path $stage 'AppxManifest.xml'), $manifest, (New-Object Text.UTF8Encoding $false))

$out = Join-Path $root "ScreenshotDashboard-$Version.msix"
& $makeappx.FullName pack /d $stage /p $out /o
if ($LASTEXITCODE -ne 0) { throw "makeappx failed (exit code $LASTEXITCODE)" }
Remove-Item $stage -Recurse -Force
Get-Item $out | Select-Object Name, @{ n = 'SizeKB'; e = { [math]::Round($_.Length / 1KB) } }
