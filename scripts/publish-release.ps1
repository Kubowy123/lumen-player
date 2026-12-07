#requires -Version 5.1
<#
.SYNOPSIS
    Publikuje wydanie Lumen Playera na GitHubie.

.DESCRIPTION
    Wymaga:
      - zalogowanego GitHub CLI (`gh auth login`),
      - czystego drzewa roboczego na gałęzi `main`,
      - wcześniej podniesionej wersji i wpisu w CHANGELOG.md.

    Kroki:
      1. sprawdza logowanie, gałąź i czystość repo,
      2. uruchamia testy jednostkowe (można pominąć przez -SkipTests),
      3. buduje instalator z podaną etykietą,
      4. tworzy tag v<wersja>, wypycha main i tag,
      5. tworzy GitHub Release i wgrywa instalator oraz SHA256.txt.

.PARAMETER Label
    Krótki opis zmian w nazwie instalatora, np. `model-jezyk-ikony`.

.PARAMETER Notes
    Treść opisu wydania. Bez tego GitHub wygeneruje notatki z commitów.

.PARAMETER Draft
    Tworzy szkic wydania zamiast publikować od razu.

.PARAMETER SkipTests
    Pomija testy jednostkowe (niezalecane).

.PARAMETER DryRun
    Buduje instalator i pokazuje plan wydania, ale nie tworzy tagu, nie
    wypycha zmian i nie publikuje GitHub Release.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\publish-release.ps1 -Label model-jezyk-ikony
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$Label,
    [string]$Notes = '',
    [switch]$Draft,
    [switch]$SkipTests,
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

function Find-Tool([string]$Name, [string[]]$Fallbacks = @()) {
    $command = Get-Command $Name -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }
    foreach ($candidate in $Fallbacks) {
        if ($candidate -and (Test-Path $candidate)) { return $candidate }
    }
    return $null
}

$git = Find-Tool 'git' @('C:\Program Files\Git\cmd\git.exe')
$dotnet = Find-Tool 'dotnet' @('C:\Program Files\dotnet\dotnet.exe')
$gh = Find-Tool 'gh' @((Join-Path $env:ProgramFiles 'GitHub CLI\gh.exe'))
if (-not $git) { throw 'Nie znaleziono git.exe.' }
if (-not $dotnet) { throw 'Nie znaleziono dotnet.exe. Zainstaluj .NET SDK 10.' }
if (-not $gh) { throw 'Nie znaleziono gh.exe. Zainstaluj GitHub CLI i uruchom `gh auth login`.' }

if (-not $DryRun) {
    & $gh auth status *> $null
    if ($LASTEXITCODE -ne 0) {
        throw 'Nie jesteś zalogowany do GitHub CLI. Uruchom `gh auth login` i spróbuj ponownie.'
    }
}

$branch = (& $git rev-parse --abbrev-ref HEAD).Trim()
if ($branch -ne 'main') {
    throw "Publikacja jest dozwolona tylko z gałęzi main (obecnie: $branch)."
}

$dirty = @(& $git status --porcelain)
if ($dirty.Count -gt 0) {
    throw "Drzewo robocze nie jest czyste. Zacommituj lub cofnij zmiany:`n$($dirty -join "`n")"
}

$version = [regex]::Match(
    (Get-Content 'src\LumenPlayer.App\LumenPlayer.App.csproj' -Raw),
    '<Version>([^<]+)</Version>').Groups[1].Value
if (-not $version) { throw 'Nie można odczytać wersji z LumenPlayer.App.csproj.' }

$releaseNotesFile = Join-Path $root "docs\releases\$version.md"
if (-not $Notes -and (Test-Path $releaseNotesFile)) {
    # Wymuszamy UTF-8: Windows PowerShell 5.1 domyślnie czyta pliki bez BOM
    # jako ANSI, co psuło polskie znaki w opisie wydania.
    $Notes = [System.IO.File]::ReadAllText($releaseNotesFile, [System.Text.Encoding]::UTF8)
}

$tag = "v$version"
& $git rev-parse -q --verify "refs/tags/$tag" *> $null
if ($LASTEXITCODE -eq 0) {
    throw "Tag $tag już istnieje. Podnieś wersję przed publikacją."
}

$changelog = Get-Content 'CHANGELOG.md' -Raw
if ($changelog -notmatch [regex]::Escape("## $version")) {
    Write-Warning "CHANGELOG.md nie zawiera sekcji '## $version'. Uzupełnij historię zmian."
}
$readme = Get-Content 'README.md' -Raw
if ($readme -notmatch [regex]::Escape("**Wersja $version**")) {
    Write-Warning "README.md nie zawiera wersji $version. Uruchom scripts\bump-version.ps1."
}

if (-not $SkipTests) {
    Write-Host 'Uruchamianie testów...' -ForegroundColor Yellow
    & $dotnet test 'tests\LumenPlayer.Tests\LumenPlayer.Tests.csproj' -c Release
    if ($LASTEXITCODE -ne 0) {
        throw 'Testy nie przeszły — wydanie nie zostało opublikowane.'
    }
}

Write-Host "Budowanie instalatora $version..." -ForegroundColor Yellow
& (Join-Path $PSScriptRoot 'build-installer.ps1') -Label $Label
if ($LASTEXITCODE -ne 0) {
    throw 'Budowanie instalatora nie powiodło się.'
}

$installerName = "LumenPlayer-$version-$Label-Setup.exe"
$installerPath = Join-Path $root "dist\$installerName"
$hashFile = Join-Path $root 'dist\SHA256.txt'
if (-not (Test-Path $installerPath)) {
    throw "Brak instalatora: $installerPath"
}
if (-not (Test-Path $hashFile)) {
    throw "Brak pliku sum: $hashFile"
}

if ($DryRun) {
    Write-Host ''
    Write-Host 'DRY RUN — nic nie zostało opublikowane.' -ForegroundColor Cyan
    Write-Host "Instalator: $installerPath"
    Write-Host "Tag:        $tag"
    Write-Host "Push:       git push origin main; git push origin $tag"
    Write-Host "Release:    gh release create $tag <instalator> <SHA256.txt>"
    return
}

& $git tag -a $tag -m "Lumen Player $version"
if ($LASTEXITCODE -ne 0) { throw "Nie udało się utworzyć tagu $tag." }

Write-Host 'Wypychanie main i tagu...' -ForegroundColor Yellow
& $git push origin main
if ($LASTEXITCODE -ne 0) { throw 'Nie udało się wypchnąć gałęzi main.' }
& $git push origin $tag
if ($LASTEXITCODE -ne 0) { throw "Nie udało się wypchnąć tagu $tag." }

$releaseArgs = @(
    'release', 'create', $tag,
    $installerPath,
    $hashFile,
    '--title', "Lumen Player $version"
)
if ($Notes) {
    $releaseArgs += @('--notes', $Notes)
} else {
    $releaseArgs += '--generate-notes'
}
if ($Draft) {
    $releaseArgs += '--draft'
}

Write-Host 'Tworzenie GitHub Release...' -ForegroundColor Yellow
& $gh @releaseArgs
if ($LASTEXITCODE -ne 0) {
    throw 'Nie udało się utworzyć GitHub Release.'
}

Write-Host ''
Write-Host "Gotowe: Lumen Player $version" -ForegroundColor Green
Write-Host "Instalator: $installerPath"
Write-Host "Tag: $tag"
