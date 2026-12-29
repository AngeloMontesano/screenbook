<h1 align="center">Screenbook</h1>

<p align="center">
  <b>Capture it. Explain it. Find it again.</b><br>
  A screenshot tool for Windows 10 and 11 that keeps everything you capture in a searchable library.<br>
  One exe, no installation, no account. Your pictures stay on your PC.
</p>

<p align="center">
  <a href="https://github.com/AngeloMontesano/screenbook/releases/latest"><img alt="Latest release" src="https://img.shields.io/github/v/release/AngeloMontesano/screenbook?label=download&color=2563eb"></a>
  <img alt="Windows 10 and 11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-0f766e">
  <a href="LICENSE"><img alt="MIT licence" src="https://img.shields.io/badge/licence-MIT-64748b"></a>
</p>

<p align="center">
  <a href="docs/ANLEITUNG.md"><b>Deutsche Anleitung</b></a> ·
  <a href="docs/FUNKTIONEN.md">Funktionsliste</a> ·
  <a href="https://github.com/AngeloMontesano/screenbook/releases/latest">Download</a>
</p>

<p align="center">
  <img src="docs/img/en/demo.gif" alt="Screenbook in action: search inside pictures, hide sensitive data, annotate" width="900">
</p>

## Get started in a minute

1. Download **`Screenbook.exe`** from the [latest release](https://github.com/AngeloMontesano/screenbook/releases/latest) and put it in a folder of its own.
2. Start it. Screenbook sits in the notification area and opens its window.
3. Press **PrtSc**, drag a frame, done. The picture is saved, on the clipboard and in the library.

Windows may warn about an unknown publisher, because the exe is not code-signed yet: choose *More info* and *Run anyway*. The release also carries a SHA-256 checksum to compare.

## What it does

### Find a screenshot by what is in it

Screenbook reads the text in every picture with the text recognition that is built into Windows. Type a word and you get every screenshot that shows it, whatever the file is called. Titles, tags and your own notes are searched as well.

<p align="center"><img src="docs/img/en/search.png" alt="Searching for a word that only appears inside the pictures" width="860"></p>

### Explain instead of describing

Arrows, frames, text, numbered steps, highlighter, magnifier, crop. Everything you draw stays an object that you can move or change later, even after saving. The original is kept and can be restored.

<p align="center"><img src="docs/img/en/editor.png" alt="The editor with frame, arrow, text, numbered steps and highlighter" width="860"></p>

### Hide what nobody should see

One click finds e-mail addresses, phone numbers, IP addresses and IBANs in the picture and pixelates them. You check the result and cover the rest by hand.

<p align="center"><img src="docs/img/en/redact.png" alt="E-mail addresses, phone number and IP addresses pixelated automatically" width="860"></p>

### Turn screenshots into a guide

Select a few screenshots, write a sentence for each step and export the lot as Word or PDF. Or let the click recorder do it: it takes a picture at every click, marks the spot and writes the step for you.

<p align="center"><img src="docs/img/en/guide.png" alt="Exporting three screenshots as a step-by-step guide" width="640"></p>

### Keep order without effort

Tags, notes, favourites, a timeline, a list view, any number of folders as sources. The duplicate finder shows pictures that are identical or nearly so, and old screenshots can move to an archive on their own.

<p align="center"><img src="docs/img/en/duplicates.png" alt="The duplicate finder with two groups" width="860"></p>

## Eight ways to capture

<img align="right" src="docs/img/en/capture-menu.png" alt="The capture menu" width="330">

| Capture | Default shortcut |
|---|---|
| Region | PrtSc |
| Window | Alt + PrtSc |
| Screen | Ctrl + PrtSc |
| Scrolling window, for long pages | Ctrl + Shift + PrtSc |
| Delayed, for menus and tooltips | Shift + PrtSc |
| Text only, straight to the clipboard | Ctrl + Alt + PrtSc |
| Click sequence for guides | free to choose |
| Screen video as GIF | free to choose |

Every shortcut can be changed, **Esc** cancels any capture. The film at the top of this page is a GIF written by Screenbook's own encoder.

<br clear="right">

Drag a frame for a **region**. The label shows the size, the magnifier the exact spot:

<p align="center"><img src="docs/img/en/capture-region.png" alt="The selection frame over a chart, with size label and magnifier" width="760"></p>

A **screen video** records the framed area as a GIF until you click Done:

<p align="center"><img src="docs/img/en/capture-gif.png" alt="A GIF recording in progress: red frame around the area, the bar with the running time above" width="760"></p>

And this is the GIF that recording produced, exactly as Screenbook saved it:

<p align="center"><img src="docs/img/en/capture-gif-film.gif" alt="The recorded GIF: the bars of the chart grow" width="560"></p>

**Text only** reads the words in the frame and puts them on the clipboard, no picture is saved:

<p align="center"><img src="docs/img/en/capture-text.png" alt="After framing three lines Screenbook reports: text copied, 130 characters" width="760"></p>

A **scrolling window** is scrolled for you and joined into one long picture:

<p align="center"><img src="docs/img/en/capture-scroll-done.png" alt="The preview card shows the finished long picture of a whole web page" width="760"></p>

The **click sequence** takes a picture at every click and counts the steps, ready to export as a guide:

<p align="center"><img src="docs/img/en/capture-clicks.png" alt="The click recorder bar at the top of the screen counts three steps" width="760"></p>

## Also on board

- **Share:** copy, drag into Outlook, Teams or Explorer, new Outlook mail, pin a screenshot as a floating window, combine several pictures into one.
- **Frame effects:** shadow, rounded corners, border, torn edge.
- **Backup:** settings, recognised text, notes and tags as a daily ZIP file.
- **German or English:** switch the language in the settings.
- **Updates:** checked automatically or by hand. After your confirmation the app downloads the new version, compares it with the published SHA-256 checksum, replaces itself and restarts.

<p align="center"><img src="docs/img/en/settings-updates.png" alt="Settings: language and updates" width="520"></p>

## Privacy

Everything stays on your PC: pictures, recognised text, notes. There is no account and no telemetry. The only connections to the internet are the update check and the update download from GitHub, and the check can be switched off. The Microsoft Store version leaves updates to the Store. Details: [PRIVACY.md](PRIVACY.md).

## Documentation

- [Anleitung](docs/ANLEITUNG.md): the illustrated manual, step by step (German)
- [Funktionsliste](docs/FUNKTIONEN.md): every function at a glance (German)

The pictures on this page show invented example data.

## For developers

<details>
<summary><b>Build</b></summary>

Requires only Windows 10 or 11 with the .NET Framework 4.x that ships with it. No Visual Studio, no SDK, no NuGet packages.

```powershell
.\build.ps1
```

The script compiles `src\*.cs` with the in-box `csc.exe`, embeds the files from `web\` as resources and writes `Screenbook.exe`. A running exe is renamed first, so the build also works while the app is open.

Start `Screenbook.exe`. It lives in the tray; the window is an Edge app window served from localhost. Settings, recognised text, notes and backups are stored per user under `%APPDATA%\Screenbook` and `%LOCALAPPDATA%\Screenbook`. Up to version 1.2 the app was called Screenshot Dashboard (`ScreenshotDashboard.exe`, data folders of the same name); version 1.3 moves the folders and renames the exe on its first start (`src\Rename.cs`). Versions up to 1.2.1 look for `ScreenshotDashboard.exe` when they update themselves; releases after 1.4.0 no longer carry it, so update those by hand.

</details>

<details>
<summary><b>Structure</b></summary>

| Path | Content |
|---|---|
| `src\App.cs` | Application, tray menu, settings, window handling |
| `src\Server.cs` | Local HTTP API (localhost, random port, token) for the web UI |
| `src\Capture.cs`, `SelectionOverlay.cs`, `ScrollCapture.cs`, `GifRecorder.cs`, `ClickRecorder.cs` | Capture modes |
| `src\Library.cs`, `Ocr.cs`, `Edits.cs`, `Notes.cs`, `Duplicates.cs` | Library, text recognition, edit store, notes and tags, duplicate finder |
| `src\Guide.cs`, `Share.cs`, `Backup.cs`, `Cleanup.cs` | Word and PDF export, mail and pin, backup, archiving |
| `src\Lang.cs`, `web\i18n.js` | English texts; German is the source language |
| `src\Updates.cs` | Update check and installation |
| `web\` | Library and editor (HTML, CSS, JavaScript) |
| `tools\doc-shots\` | Makes the pictures of this documentation |

The app uses no third-party packages: only the .NET Framework, Windows APIs and the Windows text recognition.

</details>

<details>
<summary><b>Releasing</b></summary>

1. Push a tag such as `v1.2.3`. The [Build workflow](.github/workflows/build.yml) builds the exe with that version and publishes a GitHub release.
2. For the Store, set the repository variables `STORE_IDENTITY_NAME`, `STORE_PUBLISHER` and `STORE_PUBLISHER_DISPLAY_NAME` (Partner Center > Product identity). The workflow then also builds `Screenbook-<version>.msix` as a workflow artifact; upload it in Partner Center. Locally: `.\packaging\make-msix.ps1` (needs the Windows SDK).

</details>

<details>
<summary><b>Making the pictures again</b></summary>

```powershell
.\build.ps1
.\tools\doc-shots\make.ps1
```

The script starts a second Screenbook with its own data (environment variable `SCREENBOOK_DATA`) and a library of invented example screenshots, drives it in a headless Microsoft Edge and writes the pictures and the film to `docs\img`. Your own Screenbook and its data are not touched.

The pictures of the capture windows (selection frame, preview card, recording bars) are taken on the real desktop:

```powershell
.\tools\doc-shots\make.ps1 -Desktop
```

For about a minute per language this covers the main screen with a backdrop, opens a window with an example page and moves the mouse by itself, so keep your hands off meanwhile. The backdrop hides what is open, but a notification from another program can still land in a picture: look through the `capture-*.png` files before you commit them. The example browser runs with an empty profile, without sign-in, sync and extensions.

</details>

## Author and licence

A. Montesano. Released under the [MIT licence](LICENSE).
