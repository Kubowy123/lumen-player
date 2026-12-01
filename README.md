# Lumen Player

Zaawansowany odtwarzacz multimedialny dla Windows zbudowany w C# / .NET 10 / WPF,
wykorzystujący silnik **mpv** (osobny proces + JSON IPC) oraz FFmpeg wbudowany w mpv.

> Status: projekt w aktywnym rozwoju. Pełna dokumentacja, instrukcja budowania i lista
> funkcji znajdują się w tym pliku i będą aktualizowane wraz z kolejnymi commitami.

## Wymagania

- Windows 10/11 x64
- .NET SDK 10.0 (do budowania). Zainstalowana aplikacja jest **self-contained**
  i nie wymaga .NET Runtime.
- mpv x86_64 — pobierany skryptem `scripts/fetch-mpv.ps1` do `runtime/mpv/`
- Opcjonalnie, dla Live Transcription: `ffmpeg.exe` w `runtime/ffmpeg/` (lub `tools/ffmpeg.exe`)
  oraz proces roboczy whisper.cpp i model `ggml-*.bin` — patrz sekcja poniżej

## Szybki start

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\fetch-mpv.ps1
dotnet build .\LumenPlayer.sln
dotnet run --project .\src\LumenPlayer.App
```

## Instalator

Jednoplikowy instalator buduje się lokalnie:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build-installer.ps1 -Label poprawki-zrzutu-ekranu-i-cpu
```

Wynik: `dist\LumenPlayer-26.1.5-poprawki-zrzutu-ekranu-i-cpu-Setup.exe` (SHA-256 w `dist\SHA256.txt`).
Parametr `-Label` dodaje do nazwy pliku krótki opis zmian; bez niego powstaje
`LumenPlayer-<wersja>-Setup.exe`. Wersja w aplikacji i instalatorze to zawsze
samo `26.1.5` (opis występuje wyłącznie w nazwie pliku).
Instalator jest self-contained (`win-x64`) i zawiera mpv, FFmpeg, whisper.cpp
oraz model `ggml-base`, więc po instalacji nie wymaga .NET Runtime ani
pobierania zależności. Instalacja odbywa się dla bieżącego użytkownika
(`%LOCALAPPDATA%\Programs\Lumen Player`) i nie wymaga uprawnień administratora.

Instalator:

- rozpakowuje aplikację i komponenty (mpv, FFmpeg, whisper, model),
- tworzy skróty w menu Start i na pulpicie,
- rejestruje Lumen Player w oknie „Otwórz za pomocą” i w Ustawieniach →
  Aplikacje domyślne,
- rejestruje obsługę miniatur dla plików wideo — po ustawieniu Lumen Player
  jako domyślnego odtwarzacza pliki `.mp4`, `.mkv` itp. pokazują w Eksploratorze
  klatkę z filmu (podgląd) zamiast ikony aplikacji,
- dodaje wpis w „Aplikacje i funkcje” wraz z odinstalowaniem.

### Wersje

Numeracja: **ROK.UPDATE.FIX** (np. `26.1.5` = rok 2026, pierwsza aktualizacja, piąta poprawka).
Wcześniejsze wydania używały schematu `1.x.y`:

- **1.0.0** — pierwsze wydanie: odtwarzacz, playlisty i biblioteka.
- **1.1.0** — Live Transcription (whisper.cpp).
- **1.1.1** — poprawki instalatora (zamykanie okna) oraz przycisk czyszczenia pętli A-B.
- **1.1.2** — kursor w polu wyszukiwania playlisty nie nachodzi już na podpowiedź.
- **26.1.3** — nowa numeracja (ROK.UPDATE.FIX).
- **26.1.4** — „Odtwórz” po końcu materiału wznawia odtwarzanie (także po restarcie i z historii), przewijanie po końcu startuje od wybranego punktu, naprawiona ikona zamykania Ustawień.
- **26.1.5** — przycisk zrzutu ekranu działa (wcześniej tylko skrót F12), wskaźnik CPU/RAM pokazuje łączne zużycie Lumen Playera z mpv i transkrypcją.

Tryb cichy: `LumenPlayer-26.1.5-poprawki-zrzutu-ekranu-i-cpu-Setup.exe /S /DIR="D:\Apps\Lumen Player"`.
Log instalacji: `%TEMP%\LumenPlayer-Setup.log`. Instalator nie jest podpisany
certyfikatem — SmartScreen może pokazać ostrzeżenie (Więcej informacji →
Uruchom mimo to).

### Miniatury i domyślny odtwarzacz

Windows 10/11 blokuje bezinteraktywne ustawianie domyślnej aplikacji (ochrona
`UserChoice`), dlatego instalator rejestruje Lumen Player w systemie, a domyślny
odtwarzacz wybiera się w Ustawieniach — przycisk „Ustaw domyślne aplikacje” na
końcu instalacji otwiera właściwą stronę. Po wybraniu Lumen Player pliki
`.mp4`, `.m4v`, `.mov`, `.mkv`, `.webm`, `.avi` itd. otrzymują miniaturę
z pierwszej klatki.

Miniatury korzystają z kodeków dostępnych w Windows: H.264/AVC jest wbudowany,
HEVC wymaga rozszerzenia „HEVC Video Extensions”, a Windows N — pakietu Media
Feature Pack. Dla formatów bez odpowiedniego kodeka Eksplorator pokaże ikonę
aplikacji.

### Odinstalowanie

Panel sterowania → Aplikacje → Lumen Player, albo
`LumenPlayer.exe --uninstall` (tryb cichy: `--uninstall --silent`).
Ustawienia, historia i pobrane modele w `%APPDATA%\LumenPlayer` są zachowywane.


## Playlisty

Panel playlisty pozwala szybko przełączać się między zapisanymi listami oraz
odświeżać playlisty utworzone z folderów:

- lista rozwijana u góry panelu przełącza playlisty z biblioteki
  (`%APPDATA%\LumenPlayer\playlists`),
- przycisk **Zapisz w bibliotece** dodaje bieżącą listę do biblioteki;
  playlista utworzona od zera z folderu trafia tam automatycznie,
- przycisk **Odśwież** ponownie skanuje foldery źródłowe: dodaje nowe pliki
  multimedialne i usuwa pozycje, których pliki już nie istnieją,
- pozycja odtwarzania każdego materiału jest zapisywana w historii (co kilka
  sekund oraz przy zmianie/zatrzymaniu pliku). Po wczytaniu playlisty Lumen
  wraca do ostatnio odtwarzanego materiału i miejsca, w którym przerwano,
- przy starcie Lumen **nie wczytuje** automatycznie playlisty ani ostatniego
  materiału. Dzieje się to dopiero po ręcznym wczytaniu playlisty. Zachowanie
  można zmienić opcją „Przywracaj playlistę przy starcie” w Ustawieniach.

Pliki biblioteki to zwykłe playlisty `.lumenplaylist` — można je kopiować,
edytować lub otwierać ręcznie. Playlisty M3U/M3U8 są importowane do biblioteki;
jeżeli wszystkie pozycje leżą w jednym folderze, folder ten staje się źródłem
dla odświeżania.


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
