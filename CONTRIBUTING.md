# Współpraca

Dziękuję za zainteresowanie projektem. Najprostsza droga to fork, osobna gałąź
i pull request z opisem zmiany.

## Środowisko

- Windows 10/11 x64
- .NET SDK 10.0.404 lub nowszy w tej samej rodzinie (`global.json`)
- Git oraz PowerShell 5.1+
- Do testów transkrypcji: `ffmpeg.exe`, zbudowany `lumen-whisper.exe`
  i model `ggml-*.bin`

## Budowanie i testy

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\fetch-mpv.ps1
dotnet build .\LumenPlayer.sln
dotnet test .\tests\LumenPlayer.Tests\LumenPlayer.Tests.csproj
```

## Zasady

- Nie commituj plików z `dist/`, `artifacts/`, `runtime/`, `tools/`
  ani modeli `ggml-*.bin`.
- Trzymaj zmiany w jednym logicznym zakresie; unikaj mieszania refaktoryzacji
  z poprawkami funkcji.
- Nowe zachowanie dodawaj razem z testem, jeśli da się je przetestować
  bez interfejsu graficznego.
- Interfejs jest po polsku; komunikaty błędów i etykiety też.
- Przed pull requestem uruchom build i testy w konfiguracji Release.

## Zgłaszanie błędów

Użyj szablonu issue i dołącz:

- wersję Lumen Playera (Ustawienia → O aplikacji),
- wersję Windows,
- kroki do odtworzenia,
- fragment logu z `%APPDATA%\LumenPlayer\logs`,
- zrzut ekranu, jeśli problem dotyczy wyglądu.
