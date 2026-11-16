# Lumen Player

Zaawansowany odtwarzacz multimedialny dla Windows zbudowany w C# / .NET 10 / WPF,
wykorzystujący silnik **mpv** (osobny proces + JSON IPC) oraz FFmpeg wbudowany w mpv.

> Status: projekt w aktywnym rozwoju. Pełna dokumentacja, instrukcja budowania i lista
> funkcji znajdują się w tym pliku i będą aktualizowane wraz z kolejnymi commitami.

## Wymagania

- Windows 10/11 x64
- .NET SDK 10.0 (do budowania) lub .NET Desktop Runtime 10.0 (do uruchomienia wersji framework-dependent)
- mpv x86_64 — pobierany skryptem `scripts/fetch-mpv.ps1` do `runtime/mpv/`
- Opcjonalnie, dla Live Transcription: `ffmpeg.exe` w `runtime/ffmpeg/` (lub `tools/ffmpeg.exe`)
  oraz proces roboczy whisper.cpp i model `ggml-*.bin` — patrz sekcja poniżej

## Szybki start

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\fetch-mpv.ps1
dotnet build .\LumenPlayer.sln
dotnet run --project .\src\LumenPlayer.App
```

## Live Transcription

Lokalna, ciągła transkrypcja mowy z odtwarzanego materiału. Tekst jest pokazywany
jako **osobna ścieżka napisów „Live Transcription”** i nie zastępuje napisów
wbudowanych w plik ani plików SRT/VTT użytkownika.

- Silnik: whisper.cpp v1.9.5 uruchamiany jako osobny proces `lumen-whisper.exe`,
  model wielojęzyczny `ggml-base` (domyślnie), obliczenia na CPU.
- Audio: `ffmpeg.exe` dekoduje **wybraną ścieżkę dźwiękową materiału** do
  16 kHz mono. Wybór ścieżki jest niezależny od miksu odtwarzania.
- Transkrybowany jest wyłącznie materiał — bez mikrofonu i dźwięku systemowego.
- Synchronizacja z pauzą, przewijaniem, prędkością i końcem pliku. Po seeku
  nieaktualne bufory i spóźnione wyniki są odrzucane.
- VAD, stabilne wyniki częściowe, deduplikacja, ograniczona kolejka i wskaźnik
  opóźnienia. Transkrypcja działa poza wątkiem interfejsu, a jej błąd nie
  zatrzymuje odtwarzacza.
- Zapis transkrypcji do SRT, VTT i TXT z panelu Napisy.

### Przygotowanie silnika i modelu

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\fetch-whisper.ps1 -Models base
```

Skrypt pobiera źródła whisper.cpp, buduje `lumen-whisper.exe` (wymaga git, cmake
i kompilatora C/C++, np. MinGW lub MSVC) i zapisuje model w
`%APPDATA%\LumenPlayer\models`. Model można też pobrać z poziomu panelu Napisy.

`ffmpeg.exe` nie jest pobierany automatycznie — umieść go w `runtime/ffmpeg/`
lub `tools/ffmpeg.exe`. Build kopiuje `runtime/ffmpeg` i `runtime/whisper` obok
aplikacji.

### Ograniczenia

- Rozpoznawanie działa na CPU — na starszych procesorach opóźnienie może rosnąć;
  liczbę wątków i priorytet procesu można ustawić w oknie Ustawienia.
- Jakość zależy od modelu (domyślny `base` to kompromis między szybkością
  a dokładnością) oraz od jakości ścieżki dźwiękowej.
- Pierwsze uruchomienie wczytuje model (kilka sekund), więc początek materiału
  może nie mieć napisów.
- Transkrypcja jest lokalna; żadne audio ani tekst nie są wysyłane do sieci.

## Testy

```powershell
dotnet test .\tests\LumenPlayer.Tests\LumenPlayer.Tests.csproj
```

## Licencje

Aplikacja korzysta z mpv (GPLv2+/LGPLv2.1+ w zależności od builda), FFmpeg
(LGPL/GPL) oraz whisper.cpp (MIT). Modele whisper.cpp są udostępniane na
licencji MIT. Szczegóły: `THIRD-PARTY-NOTICES.md`.
