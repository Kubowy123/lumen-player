#requires -Version 5.1
<#
.SYNOPSIS
    Podnosi wersję Lumen Playera w plikach źródłowych, instalatorze i README.

.DESCRIPTION
    Aktualizuje wersję w:
      - Directory.Build.props,
      - LumenPlayer.App.csproj i LumenPlayer.Setup.csproj,
      - AppInfo.cs i ProductInfo.cs,
      - SettingsWindow.xaml (tekst w „O aplikacji”),
      - README.md (wersja w nagłówku).

    Nie modyfikuje historii w CHANGELOG.md — nowy wpis dopisz ręcznie.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\scripts\bump-version.ps1 -Version 26.2.3
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$Version
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

$replacements = @(
    @{ Path = 'Directory.Build.props'; Pattern = '(<Version>)[^<]+(</Version>)' },
    @{ Path = 'src\LumenPlayer.App\LumenPlayer.App.csproj'; Pattern = '(<Version>)[^<]+(</Version>)' },
    @{ Path = 'src\LumenPlayer.App\LumenPlayer.App.csproj'; Pattern = '(<FileVersion>)[^<]+(</FileVersion>)'; Suffix = '.0' },
    @{ Path = 'src\LumenPlayer.Setup\LumenPlayer.Setup.csproj'; Pattern = '(<Version>)[^<]+(</Version>)' },
    @{ Path = 'src\LumenPlayer.Setup\LumenPlayer.Setup.csproj'; Pattern = '(<FileVersion>)[^<]+(</FileVersion>)'; Suffix = '.0' },
    @{ Path = 'src\LumenPlayer.App\Infrastructure\AppInfo.cs'; Pattern = '(public const string Version = ")[^"]+(")' },
    @{ Path = 'src\LumenPlayer.Integration\ProductInfo.cs'; Pattern = '(public const string Version = ")[^"]+(")' },
    @{ Path = 'src\LumenPlayer.App\SettingsWindow.xaml'; Pattern = '(Text="Lumen Player )[\d.]+(")' },
    @{ Path = 'README.md'; Pattern = '(> \*\*Wersja )[\d.]+(\*\*)' }
)

$changed = New-Object System.Collections.Generic.List[string]
foreach ($item in $replacements) {
    $full = Join-Path $root $item.Path
    if (-not (Test-Path $full)) {
        throw "Brak pliku: $full"
    }

    $text = [System.IO.File]::ReadAllText($full)
    if (-not [regex]::IsMatch($text, $item.Pattern)) {
        throw "Nie znaleziono wzorca wersji w pliku: $($item.Path)"
    }

    $suffix = if ($item.ContainsKey('Suffix')) { $item.Suffix } else { '' }
    $replacement = '${1}' + $Version + $suffix + '${2}'
    $updated = [regex]::Replace($text, $item.Pattern, $replacement)
    if ($updated -ne $text) {
        [System.IO.File]::WriteAllText($full, $updated, [System.Text.UTF8Encoding]::new($false))
        if (-not $changed.Contains($item.Path)) {
            $changed.Add($item.Path)
        }
    }
}

Write-Host "Wersja ustawiona na $Version." -ForegroundColor Green
if ($changed.Count -eq 0) {
    Write-Host 'Pliki już miały tę wersję — nic nie zmieniono.'
} else {
    Write-Host 'Zmienione pliki:'
    $changed | ForEach-Object { Write-Host "  $_" }
}

Write-Host ''
Write-Host 'Pamiętaj o:' -ForegroundColor Yellow
Write-Host '  1. Dopisaniu wpisu na górze CHANGELOG.md.'
Write-Host '  2. Uruchomieniu testów i zbudowaniu instalatora.'
Write-Host "  3. Commitcie i tagu v$Version przed publikacją."
