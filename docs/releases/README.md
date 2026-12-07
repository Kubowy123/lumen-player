# Opisy wydań

Pliki w tym katalogu są używane jako treść GitHub Release. Nazwa pliku musi
odpowiadać wersji z `LumenPlayer.App.csproj`, np. `26.3.0.md`.

Skrypt `scripts/publish-release.ps1` automatycznie szuka pliku
`docs/releases/<wersja>.md`, jeśli nie podano parametru `-Notes`. Gdy pliku nie
ma, GitHub wygeneruje notatki z commitów.

Przed publikacją warto uzupełnić:

- najważniejsze zmiany widoczne dla użytkownika,
- nazwę instalatora,
- informacje o testach lub znanych ograniczeniach.
