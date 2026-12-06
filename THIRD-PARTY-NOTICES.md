# Third-party notices

Lumen Player korzysta z następujących komponentów zewnętrznych. Komponenty nie są
objęte licencją projektu (MIT) — obowiązują ich własne warunki.

Instalator Lumen Playera dołącza mpv, FFmpeg, whisper.cpp oraz model
`ggml-base`. Binaria nie są przechowywane w repozytorium, ale są rozpowszechniane
razem z instalatorem, dlatego ich licencje i informacje o źródle dotyczą również
gotowego wydania.

## mpv

- Strona: https://mpv.io/
- Kod: https://github.com/mpv-player/mpv
- Licencja: GPLv2+ lub LGPLv2.1+ (zależnie od użytego builda)
- Dystrybucja: `mpv.exe` jest pobierany osobno skryptem `scripts/fetch-mpv.ps1`
  i uruchamiany jako osobny proces.

## FFmpeg

- Strona: https://ffmpeg.org/
- Kod: https://github.com/FFmpeg/FFmpeg
- Licencja: LGPL2.1+ lub GPL (zależnie od konfiguracji builda)
- Dystrybucja: `ffmpeg.exe` nie jest dołączany do repozytorium. Jest używany
  opcjonalnie przez Live Transcription do dekodowania wybranej ścieżki audio.

## whisper.cpp

- Kod: https://github.com/ggml-org/whisper.cpp
- Licencja: MIT
- Dystrybucja: proces roboczy `lumen-whisper.exe` jest budowany lokalnie przez
  `scripts/fetch-whisper.ps1` i nie jest dołączany do repozytorium.

## Modele whisper.cpp

- Źródło: https://huggingface.co/ggerganov/whisper.cpp
- Licencja: MIT
- Dystrybucja: modele `ggml-*.bin` są pobierane osobno do
  `%APPDATA%\LumenPlayer\models` (skryptem albo z panelu Napisy).

## .NET / WPF

- Strona: https://dotnet.microsoft.com/
- Licencja: MIT (runtime i biblioteki .NET)
