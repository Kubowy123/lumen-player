# Publikacja i aktualizacja repozytorium

## Wymagania

- GitHub CLI (`winget install --id GitHub.cli`)
- Zalogowane konto: `gh auth login`
- Czyste drzewo robocze na gałęzi `main`
- .NET SDK 10.0.404+

## Pierwsze utworzenie repozytorium

Po zalogowaniu, z katalogu projektu:

```powershell
gh repo create lumen-player --public --source . --remote origin --push
```

Dla repozytorium prywatnego użyj `--private`. Następnie można ustawić opis
i tematy:

```powershell
gh repo edit --description "Lokalny odtwarzacz multimedialny dla Windows (WPF + mpv) z transkrypcją whisper.cpp" `
  --add-topic wpf --add-topic dotnet --add-topic csharp --add-topic mpv `
  --add-topic media-player --add-topic whisper --add-topic speech-to-text
```

## Nowe wydanie

1. Podnieś wersję:

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\scripts\bump-version.ps1 -Version 26.3.1
   ```

2. Dopisz sekcję na górze `CHANGELOG.md` i utwórz
   `docs/releases/26.3.1.md` z opisem wydania.

3. Uruchom testy i zbuduj instalator:

   ```powershell
   dotnet test .\tests\LumenPlayer.Tests\LumenPlayer.Tests.csproj -c Release
   powershell -ExecutionPolicy Bypass -File .\scripts\build-installer.ps1 -Label opis-zmian
   ```

4. Zacommituj zmiany i wypchnij `main`:

   ```powershell
   git add -A
   git commit -m "Lumen Player 26.3.1: krotki opis zmian"
   git push origin main
   ```

5. Opublikuj wydanie:

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\scripts\publish-release.ps1 -Label opis-zmian
   ```

Skrypt sam:

- sprawdza logowanie, gałąź i czystość repo,
- uruchamia testy (chyba że podano `-SkipTests`),
- buduje instalator i scala `dist\SHA256.txt`,
- tworzy tag `v<wersja>` i wypycha `main` oraz tag,
- tworzy GitHub Release i wgrywa instalator + `SHA256.txt`,
- używa `docs/releases/<wersja>.md` jako opisu, jeśli plik istnieje.

Przed publikacją można sprawdzić cały proces bez wypychania:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\publish-release.ps1 -Label opis-zmian -DryRun
```

## Zasady

- Nie commituj `dist/`, `artifacts/`, `runtime/`, `tools/` ani modeli
  `ggml-*.bin`.
- Instalator trafia wyłącznie do GitHub Release, nigdy do historii git.
- `PATCH-INSTRUCTIONS.txt` i `test lumen instalacja/` są lokalnymi plikami
  roboczymi i nie powinny być publikowane.
- Release tworzony jako szkic: dodaj `-Draft` do `publish-release.ps1`.
