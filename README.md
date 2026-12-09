# Lumen Player

[English version](README.en.md)

[![Build and test](https://github.com/Kubowy123/lumen-player/actions/workflows/build.yml/badge.svg)](https://github.com/Kubowy123/lumen-player/actions/workflows/build.yml)
[![Latest release](https://img.shields.io/github/v/release/Kubowy123/lumen-player?label=release)](https://github.com/Kubowy123/lumen-player/releases/latest)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

Lumen Player to odtwarzacz multimedialny dla Windows zbudowany w C# / .NET 10 /
WPF, wykorzystujący silnik **mpv** (osobny proces + JSON IPC) oraz FFmpeg.
Interfejs jest dostępny po polsku i angielsku, z eksperymentalnym trybem języka
systemowego. Wszystkie funkcje działają lokalnie — bez chmury i bez wysyłania
materiałów do sieci.

> **Wersja 26.4.0** · Windows 10/11 x64 · C# / .NET 10 / WPF · mpv
>
> Status: projekt w aktywnym rozwoju. Historia wydań: [CHANGELOG.md](CHANGELOG.md).

![Panel boczny Lumen Playera](docs/screenshots/main-window.png)

## Najważniejsze funkcje

- Odtwarzanie popularnych formatów wideo i audio przez mpv.
- Playlisty, biblioteka, import M3U/M3U8 i historia odtwarzania.
- Napisy wbudowane oraz pliki SRT/VTT, dopasowywanie po nazwie pliku.
- **Live Transcription** — lokalna transkrypcja mowy z wybranej ścieżki audio.
- **Napisy przed odtwarzaniem** — jednorazowa analiza całego materiału z cache.
- Wspólny wybór modelu i języka dla obu trybów transkrypcji.
- Equalizer, opóźnienie dźwięku i napisów, regulacja obrazu, zoom i proporcje.
- Pętla A-B ze znacznikami na linii czasu.
- Zrzuty ekranu, mini player, tryb zawsze na wierzchu i pełny ekran.
- Motywy, kolor akcentu, czcionka interfejsu i osobny styl ikon.
- Konfigurowalne skróty klawiszowe.
- Automatyczne sprawdzanie aktualizacji z możliwością wyłączenia w Ustawieniach.
- Instalator self-contained: nie wymaga .NET Runtime ani uprawnień administratora.

## Pobieranie

Najnowszy instalator znajduje się w [zakładce Releases](../../releases/latest).
Plik ma postać:

```text
LumenPlayer-26.4.0-<etykieta>-Setup.exe
```

Obok instalatora publikowany jest `SHA256.txt` z sumą kontrolną. Instalator:

- instaluje aplikację dla bieżącego użytkownika w
  `%LOCALAPPDATA%\Programs\Lumen Player`,
- dołącza mpv, FFmpeg, whisper.cpp i model `ggml-base`,
- tworzy skróty w menu Start i na pulpicie,
- rejestruje Lumen Player w „Otwórz za pomocą” i w Aplikacjach domyślnych,
- rejestruje podgląd miniatur wideo w Eksploratorze,
- dodaje wpis w „Aplikacje i funkcje”.

Instalator jest dwujęzyczny (PL/EN) — język można przełączyć w nagłówku,
a domyślnie wybierany jest język aplikacji lub systemu Windows. Wygląd
instalatora dopasowuje się do motywu i koloru akcentu wybranych w Lumen Player.

Instalator nie jest podpisany certyfikatem — SmartScreen może pokazać
ostrzeżenie (Więcej informacji → Uruchom mimo to).

Tryb cichy:

```powershell
LumenPlayer-26.4.0-<etykieta>-Setup.exe /S /DIR="D:\Apps\Lumen Player"
```

Log instalacji: `%TEMP%\LumenPlayer-Setup.log`.

## Wymagania

- Windows 10/11 x64.
- .NET SDK 10.0.404 lub nowszy w tej samej rodzinie (`global.json`) — tylko
  do budowania ze źródeł. Zainstalowana aplikacja jest self-contained.
- mpv x86_64 — pobierany skryptem `scripts/fetch-mpv.ps1` do `runtime/mpv/`.
- Opcjonalnie, dla transkrypcji: `ffmpeg.exe` w `runtime/ffmpeg/` oraz
  zbudowany proces `lumen-whisper.exe` i model `ggml-*.bin`.

## Szybki start

Po sklonowaniu repozytorium:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\fetch-mpv.ps1
dotnet build .\LumenPlayer.sln
dotnet run --project .\src\LumenPlayer.App
```

## Budowanie instalatora

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build-installer.ps1 -Label opis-zmian
```

Wynik: `dist\LumenPlayer-<wersja>-<etykieta>-Setup.exe` oraz wpis w
`dist\SHA256.txt`. Parametr `-Label` jest opcjonalny; bez niego powstaje
`LumenPlayer-<wersja>-Setup.exe`. Etykieta może zawierać tylko litery, cyfry,
kropkę, podkreślenie i myślnik.

Wersjonowanie: **ROK.UPDATE.FIX** (np. `26.4.0` = rok 2026, czwarta aktualizacja,
bez poprawek). Opis zmian występuje wyłącznie w nazwie instalatora i w
[CHANGELOG.md](CHANGELOG.md); wersja w aplikacji pozostaje czysta.

## Funkcje

### Odtwarzanie i obraz

- Odtwarzanie wideo i audio przez mpv, sprzętowe dekodowanie gdy dostępne.
- Play/pauza, przewijanie, następny/poprzedni plik, prędkość odtwarzania.
- Korekcja obrazu: jasność, kontrast, nasycenie, gamma i ostrość.
- Zoom, proporcje obrazu i deinterlacing.
- Equalizer graficzny i regulacja opóźnienia dźwięku.
- Pętla A-B z etykietami A/B na linii czasu.
- Mini player, zawsze na wierzchu i pełny ekran.

### Playlisty i biblioteka

- Playlisty zapisywane jako `.lumenplaylist`.
- Biblioteka playlist w `%APPDATA%\LumenPlayer\playlists`.
- Import M3U/M3U8 i odświeżanie playlist folderowych.
- Historia pozycji odtwarzania wznawiana po ponownym wczytaniu playlisty.
- Ostatnio odtwarzane materiały i szybkie przełączanie playlist.

### Napisy

- Napisy wbudowane w plik oraz zewnętrzne SRT/VTT.
- Automatyczne dopasowywanie napisów po nazwie materiału.
- Wybór ścieżki napisów, rozmiar, położenie, kolor i opóźnienie.
- Osobna ścieżka napisów dla Live Transcription.
- Zapis transkrypcji do SRT, VTT i TXT.

### Transkrypcja

Dwa tryby korzystające z tego samego modelu, języka i ścieżki audio:

- **Live Transcription** — ciągła transkrypcja podczas odtwarzania.
- **Napisy przed odtwarzaniem** — analiza całego materiału przed startem,
  z możliwością anulowania i cache (`<nazwa>.<hash8>.pre.srt`).

Silnik: whisper.cpp uruchamiany jako osobny proces `lumen-whisper.exe`,
obliczenia na CPU. Audio jest dekodowane przez `ffmpeg.exe` do 16 kHz mono.
Transkrybowany jest wyłącznie materiał — bez mikrofonu i dźwięku systemowego.

Wybór modelu i języka jest wspólny dla obu trybów. Domyślnie po instalacji
napisy, automatyczne wczytywanie napisów i przygotowywanie napisów przed
odtwarzaniem są **wyłączone**. Zmiany użytkownika są zapamiętywane.

![Ustawienia transkrypcji](docs/screenshots/transcription-settings.png)

#### Przygotowanie silnika i modelu

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\fetch-whisper.ps1 -Models base
```

Skrypt pobiera źródła whisper.cpp, buduje `lumen-whisper.exe` (wymaga git, cmake
i kompilatora C/C++, np. MinGW lub MSVC) i zapisuje model w
`%APPDATA%\LumenPlayer\models`. Model można też pobrać z panelu Napisy.

`ffmpeg.exe` nie jest pobierany automatycznie — umieść go w `runtime/ffmpeg/`.
Build kopiuje `runtime/ffmpeg` i `runtime/whisper` obok aplikacji.

### Wygląd i interfejs

- Motywy kolorystyczne i kolor akcentu z wizualnym wyborem HSV.
- Zaokrąglenie kontrolek i karty.
- Czcionka interfejsu: rodzina, rozmiar, pogrubienie i kursywa.
- **Osobny styl ikon** — pogrubienie i kursywa ikon nie zależą od stylu tekstu,
  więc glify nie są zniekształcane.
- Konfigurowalne skróty klawiszowe z wykrywaniem konfliktów.
- Podgląd zmian wyglądu na żywo.

![Ustawienia wyglądu](docs/screenshots/appearance-settings.png)

## Skróty klawiszowe

Pełną listę można zmienić w Ustawieniach → Skróty. Najważniejsze domyślne:

| Akcja | Skrót |
| --- | --- |
| Otwórz plik | `Ctrl+O` |
| Odtwórz / pauza | `Space` |
| Zatrzymaj | `Ctrl+.` |
| Następny / poprzedni plik | `Ctrl+→` / `Ctrl+←` |
| Przewiń ±5 s | `→` / `←` |
| Przewiń ±30 s | `Shift+→` / `Shift+←` |
| Głośniej / ciszej | `↑` / `↓` |
| Wycisz | `M` |
| Pełny ekran | `F11` |
| Mini player | `Ctrl+M` |
| Zawsze na wierzchu | `Ctrl+T` |
| Panel boczny | `Ctrl+B` |
| Napisy | `V` |
| Punkt A / B / wyczyść | `A` / `B` / `C` |
| Zrzut ekranu | `F12` |
| Ustawienia | `Ctrl+,` |

## Prywatność i dane

Lumen Player nie wysyła materiałów, audio ani transkrypcji do sieci.
Transkrypcja działa lokalnie. Pobierany jest wyłącznie model whisper, jeśli
użytkownik sam go wybierze.

Dane aplikacji:

| Ścieżka | Zawartość |
| --- | --- |
| `%APPDATA%\LumenPlayer\settings.json` | ustawienia |
| `%APPDATA%\LumenPlayer\history.db` | historia odtwarzania |
| `%APPDATA%\LumenPlayer\playlists` | biblioteka playlist |
| `%APPDATA%\LumenPlayer\models` | modele whisper |
| `%APPDATA%\LumenPlayer\transcription` | transkrypcje i cache |
| `%APPDATA%\LumenPlayer\logs` | logi |
| `%USERPROFILE%\Pictures\Lumen Player` | domyślny folder zrzutów ekranu |

Odinstalowanie aplikacji zachowuje dane w `%APPDATA%\LumenPlayer`.

## Testy

```powershell
dotnet test .\tests\LumenPlayer.Tests\LumenPlayer.Tests.csproj
```

Testy jednostkowe obejmują m.in. ustawienia, playlisty, napisy, transkrypcję,
kolory i zachowanie interfejsu. CI buduje rozwiązanie i uruchamia testy na
Windows przez GitHub Actions.

## Struktura projektu

```text
src/
  LumenPlayer.App/          aplikacja WPF, widoki i modele widoków
  LumenPlayer.Core/         modele, ustawienia i logika niezależna od UI
  LumenPlayer.Engine/       mpv (JSON IPC) i transkrypcja
  LumenPlayer.Integration/  rejestracja w systemie, miniatury, odinstalowanie
  LumenPlayer.Setup/        instalator
native/lumen-whisper/       proces roboczy whisper.cpp
scripts/                    pobieranie zależności i budowanie instalatora
tests/                      testy jednostkowe i smoke testy
```

## Współpraca

Zgłoszenia błędów i propozycje funkcji są mile widziane. Przed pull requestem
przeczytaj [CONTRIBUTING.md](CONTRIBUTING.md). Problemy bezpieczeństwa zgłaszaj
prywatnie zgodnie z [SECURITY.md](SECURITY.md).

## Licencja

Kod Lumen Playera jest udostępniany na licencji [MIT](LICENSE).

Aplikacja korzysta z mpv (GPLv2+/LGPLv2.1+ w zależności od builda), FFmpeg
(LGPL/GPL) oraz whisper.cpp (MIT). Modele whisper.cpp są udostępniane na
licencji MIT. Komponenty zewnętrzne nie są objęte licencją projektu — obowiązują
ich własne warunki. Szczegóły i linki: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
