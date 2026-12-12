# Builds Screenbook.exe with the C# compiler that ships with Windows (.NET Framework 4.x).
# No SDK, Visual Studio or internet connection needed.
#   .\build.ps1                    local build, version from src\Version.cs
#   .\build.ps1 -Version 1.2.3     release build, version stamped into the exe
param([string]$Version)
$ErrorActionPreference = 'Stop'

$root = $PSScriptRoot
$csc  = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$out  = Join-Path $root 'Screenbook.exe'
$ico  = Join-Path $root 'src\app.ico'

$sources = @(Get-ChildItem (Join-Path $root 'src') -Filter *.cs | ForEach-Object { $_.FullName })
if ($Version) {
    $Version = $Version.TrimStart('v')
    if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "Version must look like 1.2.3 (got '$Version')" }
    $stamp = Join-Path $env:TEMP 'Screenbook-Version.cs'
    Set-Content -Path $stamp -Encoding UTF8 -Value @(
        "[assembly: System.Reflection.AssemblyVersion(""$Version.0"")]"
        "[assembly: System.Reflection.AssemblyFileVersion(""$Version.0"")]"
        "[assembly: System.Reflection.AssemblyInformationalVersion(""$Version"")]"
    )
    $sources = @($sources | Where-Object { (Split-Path $_ -Leaf) -ne 'Version.cs' }) + $stamp
}
$resources = @(Get-ChildItem (Join-Path $root 'web') -File | ForEach-Object { "/resource:$($_.FullName),web/$($_.Name)" })
$common = @(
    '/nologo', '/target:winexe', '/platform:anycpu', '/optimize+', '/codepage:65001',
    "/win32manifest:$(Join-Path $root 'src\app.manifest')",
    '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll',
    '/r:System.Windows.Forms.dll', '/r:System.Web.Extensions.dll',
    '/r:System.IO.Compression.dll', '/r:System.IO.Compression.FileSystem.dll', '/r:Microsoft.VisualBasic.dll',
    "/lib:$(Join-Path (Split-Path $csc) 'WPF')", '/r:UIAutomationClient.dll', '/r:UIAutomationTypes.dll', '/r:WindowsBase.dll'
) + $resources

function Invoke-Csc([string[]]$extra) {
    & $csc @common @extra @sources
    if ($LASTEXITCODE -ne 0) { throw "Compilation failed (exit code $LASTEXITCODE)" }
}

if (-not (Test-Path $ico)) {
    # The app draws its own icon; build once without it to export the .ico.
    $bootstrap = Join-Path $env:TEMP 'Screenbook-icon.exe'
    Invoke-Csc @("/out:$bootstrap")
    Start-Process -FilePath $bootstrap -ArgumentList @('--export-icon', "`"$ico`"") -Wait
    Remove-Item $bootstrap -ErrorAction SilentlyContinue
}

# A running exe cannot be overwritten, but it can be renamed.
Get-ChildItem $root -Filter '*.old-*.exe' | Where-Object { $_.Name -like 'Screenbook.old*' -or $_.Name -like 'ScreenshotDashboard.old*' } | Remove-Item -ErrorAction SilentlyContinue
if (Test-Path $out) {
    try { [IO.File]::OpenWrite($out).Dispose() }
    catch { Rename-Item $out ("Screenbook.old-{0:HHmmss}.exe" -f (Get-Date)) }
}

Invoke-Csc @("/out:$out", "/win32icon:$ico")
Get-Item $out | Select-Object Name, @{ n = 'SizeKB'; e = { [math]::Round($_.Length / 1KB) } }, LastWriteTime
