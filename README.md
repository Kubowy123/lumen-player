# Lumen Player

Zaawansowany odtwarzacz multimedialny dla Windows zbudowany w C# / .NET 10 / WPF,
wykorzystujący silnik **mpv** (osobny proces + JSON IPC) oraz FFmpeg wbudowany w mpv.

> Status: projekt w aktywnym rozwoju. Pełna dokumentacja, instrukcja budowania i lista
> funkcji znajdują się w tym pliku i będą aktualizowane wraz z kolejnymi commitami.

## Wymagania

- Windows 10/11 x64
- .NET SDK 10.0 (do budowania) lub .NET Desktop Runtime 10.0 (do uruchomienia wersji framework-dependent)
- mpv x86_64 — pobierany skryptem `scripts/fetch-mpv.ps1` do `runtime/mpv/`

## Szybki start

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\fetch-mpv.ps1
dotnet build .\LumenPlayer.sln
dotnet run --project .\src\LumenPlayer.App
```

## Licencje

Aplikacja korzysta z mpv (GPLv2+/LGPLv2.1+ w zależności od builda) i FFmpeg
(LGPL/GPL). Szczegóły: `THIRD-PARTY-NOTICES.md`.
