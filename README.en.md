# Lumen Player

[Wersja polska](README.md)

[![Build and test](https://github.com/Kubowy123/lumen-player/actions/workflows/build.yml/badge.svg)](https://github.com/Kubowy123/lumen-player/actions/workflows/build.yml)
[![Latest release](https://img.shields.io/github/v/release/Kubowy123/lumen-player?label=release)](https://github.com/Kubowy123/lumen-player/releases/latest)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

Lumen Player is a media player for Windows built with C# / .NET 10 / WPF,
powered by the **mpv** engine (a separate process with JSON IPC) and FFmpeg.
The interface is available in Polish and English, with an experimental system
language mode. Everything runs locally — no cloud, and no media is sent over
the network.

> **Version 26.4.0** · Windows 10/11 x64 · C# / .NET 10 / WPF · mpv
>
> Status: active development. Release history: [CHANGELOG.md](CHANGELOG.md).

![Lumen Player side panel](docs/screenshots/main-window.png)

## Key features

- Playback of popular video and audio formats through mpv.
- Playlists, library, M3U/M3U8 import and playback history.
- Embedded subtitles plus SRT/VTT files, matched by file name.
- **Live Transcription** — local speech transcription of a selected audio track.
- **Subtitles before playback** — a one-time analysis of the whole media with caching.
- Shared model and language selection for both transcription modes.
- Equalizer, audio and subtitle delay, image adjustment, zoom and aspect ratio.
- A-B loop with markers on the timeline.
- Screenshots, mini player, always-on-top and fullscreen.
- Themes, accent colour, interface font and a separate icon style.
- Configurable keyboard shortcuts.
- Automatic update checks, which can be disabled in Settings.
- Self-contained installer: no .NET Runtime or administrator rights required.

## Download

The latest installer is available in the
[Releases section](../../releases/latest). The file name looks like:

```text
LumenPlayer-26.4.0-<label>-Setup.exe
```

A `SHA256.txt` checksum is published next to the installer. The installer:

- installs the app for the current user in
  `%LOCALAPPDATA%\Programs\Lumen Player`,
- bundles mpv, FFmpeg, whisper.cpp and the `ggml-base` model,
- creates Start menu and desktop shortcuts,
- registers Lumen Player in “Open with” and in Default Apps,
- registers video thumbnail previews in File Explorer,
- adds an entry to “Apps & features”.

The installer is bilingual (PL/EN) — switch the language in the header; by
default it follows the app or Windows language. Its look matches the theme and
accent colour chosen in Lumen Player.

The installer is not code-signed — SmartScreen may show a warning
(More info → Run anyway).

Silent mode:

```powershell
LumenPlayer-26.4.0-<label>-Setup.exe /S /DIR="D:\Apps\Lumen Player"
```

Install log: `%TEMP%\LumenPlayer-Setup.log`.

## Requirements

- Windows 10/11 x64.
- .NET SDK 10.0.404 or newer in the same family (`global.json`) — only for
  building from source. The installed app is self-contained.
- mpv x86_64 — downloaded by `scripts/fetch-mpv.ps1` into `runtime/mpv/`.
- Optionally, for transcription: `ffmpeg.exe` in `runtime/ffmpeg/`, a built
  `lumen-whisper.exe` process and a `ggml-*.bin` model.

## Quick start

After cloning the repository:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\fetch-mpv.ps1
dotnet build .\LumenPlayer.sln
dotnet run --project .\src\LumenPlayer.App
```

## Building the installer

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build-installer.ps1 -Label change-description
```

Output: `dist\LumenPlayer-<version>-<label>-Setup.exe` and an entry in
`dist\SHA256.txt`. The `-Label` parameter is optional; without it you get
`LumenPlayer-<version>-Setup.exe`. The label may contain only letters, digits,
periods, underscores and hyphens.

Versioning: **YEAR.UPDATE.FIX** (e.g. `26.4.0` = year 2026, fourth update,
no fixes). The change description appears only in the installer file name and
in [CHANGELOG.md](CHANGELOG.md); the in-app version stays clean.

## Features

### Playback and picture

- Video and audio playback through mpv, hardware decoding when available.
- Play/pause, seeking, next/previous file, playback speed.
- Image correction: brightness, contrast, saturation, gamma and sharpness.
- Zoom, aspect ratio and deinterlacing.
- Graphic equalizer and audio delay adjustment.
- A-B loop with A/B labels on the timeline.
- Mini player, always-on-top and fullscreen.

### Playlists and library

- Playlists saved as `.lumenplaylist`.
- Playlist library in `%APPDATA%\LumenPlayer\playlists`.
- M3U/M3U8 import and refresh of folder playlists.
- Playback position history resumed after reloading a playlist.
- Recently played media and quick playlist switching.

### Subtitles

- Subtitles embedded in the file and external SRT/VTT.
- Automatic subtitle matching by media file name.
- Subtitle track selection, size, position, colour and delay.
- A separate subtitle track for Live Transcription.
- Export of transcriptions to SRT, VTT and TXT.

### Transcription

Two modes using the same model, language and audio track:

- **Live Transcription** — continuous transcription during playback.
- **Subtitles before playback** — analysis of the whole media before start,
  with cancellation and caching (`<name>.<hash8>.pre.srt`).

Engine: whisper.cpp run as a separate `lumen-whisper.exe` process, computed on
the CPU. Audio is decoded by `ffmpeg.exe` to 16 kHz mono. Only the media itself
is transcribed — no microphone or system sound.

Model and language selection is shared by both modes. After a fresh install,
subtitles, automatic subtitle loading and subtitle preparation before playback
are **disabled** by default. User changes are remembered.

![Transcription settings](docs/screenshots/transcription-settings.png)

#### Preparing the engine and model

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\fetch-whisper.ps1 -Models base
```

The script downloads the whisper.cpp sources, builds `lumen-whisper.exe`
(requires git, cmake and a C/C++ compiler, e.g. MinGW or MSVC) and saves the
model in `%APPDATA%\LumenPlayer\models`. The model can also be downloaded from
the Subtitles panel.

`ffmpeg.exe` is not downloaded automatically — place it in `runtime/ffmpeg/`.
The build copies `runtime/ffmpeg` and `runtime/whisper` next to the app.

### Appearance and interface

- Colour themes and an accent colour with a visual HSV picker.
- Rounded controls and cards.
- Interface font: family, size, bold and italic.
- **Separate icon style** — icon boldness and italics do not depend on the text
  style, so glyphs are not distorted.
- Configurable keyboard shortcuts with conflict detection.
- Live preview of appearance changes.

![Appearance settings](docs/screenshots/appearance-settings.png)

## Keyboard shortcuts

The full list can be changed in Settings → Shortcuts. Key defaults:

| Action | Shortcut |
| --- | --- |
| Open file | `Ctrl+O` |
| Play / pause | `Space` |
| Stop | `Ctrl+.` |
| Next / previous file | `Ctrl+→` / `Ctrl+←` |
| Seek ±5 s | `→` / `←` |
| Seek ±30 s | `Shift+→` / `Shift+←` |
| Volume up / down | `↑` / `↓` |
| Mute | `M` |
| Fullscreen | `F11` |
| Mini player | `Ctrl+M` |
| Always on top | `Ctrl+T` |
| Side panel | `Ctrl+B` |
| Subtitles | `V` |
| Set A / B / clear | `A` / `B` / `C` |
| Screenshot | `F12` |
| Settings | `Ctrl+,` |

## Privacy and data

Lumen Player does not send media, audio or transcriptions over the network.
Transcription runs locally. Only the whisper model is downloaded, and only if
the user chooses to.

Application data:

| Path | Contents |
| --- | --- |
| `%APPDATA%\LumenPlayer\settings.json` | settings |
| `%APPDATA%\LumenPlayer\history.db` | playback history |
| `%APPDATA%\LumenPlayer\playlists` | playlist library |
| `%APPDATA%\LumenPlayer\models` | whisper models |
| `%APPDATA%\LumenPlayer\transcription` | transcriptions and cache |
| `%APPDATA%\LumenPlayer\logs` | logs |
| `%USERPROFILE%\Pictures\Lumen Player` | default screenshot folder |

Uninstalling the app keeps the data in `%APPDATA%\LumenPlayer`.

## Tests

```powershell
dotnet test .\tests\LumenPlayer.Tests\LumenPlayer.Tests.csproj
```

Unit tests cover, among others, settings, playlists, subtitles, transcription,
colours and interface behaviour. CI builds the solution and runs the tests on
Windows through GitHub Actions.

## Project structure

```text
src/
  LumenPlayer.App/          WPF application, views and view models
  LumenPlayer.Core/         models, settings and UI-independent logic
  LumenPlayer.Engine/       mpv (JSON IPC) and transcription
  LumenPlayer.Integration/  system registration, thumbnails, uninstaller
  LumenPlayer.Setup/        installer
native/lumen-whisper/       whisper.cpp worker process
scripts/                    dependency download and installer build
tests/                      unit tests and smoke tests
```

## Contributing

Bug reports and feature proposals are welcome. Before opening a pull request,
read [CONTRIBUTING.md](CONTRIBUTING.md). Report security issues privately as
described in [SECURITY.md](SECURITY.md).

## License

Lumen Player's code is released under the [MIT license](LICENSE).

The app uses mpv (GPLv2+/LGPLv2.1+ depending on the build), FFmpeg
(LGPL/GPL) and whisper.cpp (MIT). whisper.cpp models are distributed under the
MIT license. Third-party components are not covered by the project license —
their own terms apply. Details and links: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
