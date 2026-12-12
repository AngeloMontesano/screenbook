# Screenbook

Portable screenshot tool for Windows: capture, annotate, search and organise screenshots. One exe, no installation, user interface in German or English.

**Dokumentation (Deutsch):** [Anleitung](docs/ANLEITUNG.md) · [Funktionsliste](docs/FUNKTIONEN.md)

## Features

- **Capture:** region, window, full screen, scrolling window (panorama), delayed, text only (OCR to clipboard), click sequences for step-by-step guides, screen recording as animated GIF. Esc cancels every capture.
- **Library:** tiles with adjustable size or a detail list, search across titles, notes, tags and recognised text (Windows OCR, German and English detected automatically), favourites, tags, notes, duplicate finder, any number of watched folders as sources.
- **Editor:** arrow, rectangle, ellipse, line, text, numbered steps, highlighter, magnifier, pixelate/blur, crop, automatic redaction of e-mail addresses, phone numbers, IPs and IBANs, copy text from an area, colour picker, frame effects (shadow, rounded corners, border, torn edge). Edits stay editable; the original is kept and can be restored.
- **Sharing and output:** export guides as Word or PDF, combine several screenshots into one image, Outlook mail, drag and drop into Outlook, Teams or Explorer, pin as a floating window.
- **Housekeeping:** daily backup, optional archiving of old screenshots, tray icon with global hotkeys, autostart.

## Download and updates

- **GitHub:** the latest `ScreenshotDashboard.exe` is on the [Releases page](https://github.com/AngeloMontesano/screenshot-dashboard/releases/latest), together with its SHA-256 checksum. About a minute after start, and then once a day, the app asks the GitHub API whether a newer release exists; this can be switched off in the settings, where "Check for updates now" does the same on demand. A newer release is offered in the tray menu and in the settings. After a confirmation the app downloads the exe, compares it with the SHA-256 checksum published with the release, replaces itself and restarts. Nothing is installed without that confirmation, and no data other than the requests themselves is sent. The exe is not code-signed yet.
- **Microsoft Store:** the Store version is updated by the Store and does not run its own update check. Start with Windows is switched in Settings > Apps > Startup.

## Releasing

1. Push a tag such as `v1.2.3`. The [Build workflow](.github/workflows/build.yml) builds the exe with that version and publishes a GitHub release.
2. For the Store, set the repository variables `STORE_IDENTITY_NAME`, `STORE_PUBLISHER` and `STORE_PUBLISHER_DISPLAY_NAME` (Partner Center > Product identity). The workflow then also builds `ScreenshotDashboard-<version>.msix` as a workflow artifact; upload it in Partner Center. Locally: `.\packaging\make-msix.ps1` (needs the Windows SDK).

## Build

Requires only Windows 10/11 with the .NET Framework 4.x that ships with it. No Visual Studio, SDK or NuGet packages.

```powershell
.\build.ps1
```

The script compiles `src\*.cs` with the in-box `csc.exe`, embeds the files from `web\` as resources and writes `ScreenshotDashboard.exe`. A running exe is renamed first, so the build also works while the app is open.

## Run

Start `ScreenshotDashboard.exe`. It lives in the tray; the dashboard opens as an Edge app window. Settings, OCR index, notes and backups are stored per user under `%APPDATA%\ScreenshotDashboard` and `%LOCALAPPDATA%\ScreenshotDashboard`.

## Structure

| Path | Content |
|---|---|
| `src\App.cs` | Application, tray menu, settings, window handling |
| `src\Server.cs` | Local HTTP API (localhost, random port, token) for the web UI |
| `src\Capture.cs`, `SelectionOverlay.cs`, `ScrollCapture.cs`, `GifRecorder.cs`, `ClickRecorder.cs` | Capture modes |
| `src\Library.cs`, `Ocr.cs`, `Edits.cs`, `Notes.cs`, `Duplicates.cs` | Library, OCR, edit store, notes and tags, duplicate finder |
| `src\Guide.cs`, `Share.cs`, `Backup.cs`, `Cleanup.cs` | Word/PDF export, mail and pin, backup, archiving |
| `web\` | Dashboard and editor (HTML, CSS, JavaScript) |

## Author and licence

Angelo Montesano. Released under the [MIT licence](LICENSE).
