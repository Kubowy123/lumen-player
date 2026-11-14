<#
.SYNOPSIS
    Pobiera oficjalny build mpv (x86_64) wymagany przez Lumen Player.
.DESCRIPTION
    Pobiera najnowszy stabilny artefakt mpv-x86_64 z projektu
    shinchiro/mpv-winbuild-cmake, rozpakowuje go i kopiuje mpv.exe
    do runtime/mpv. Skrypt nie instaluje niczego w systemie.
#>
[CmdletBinding()]
param(
    [string]$Destination = (Join-Path $PSScriptRoot '..\runtime\mpv'),
    [string]$GitHubToken = $env:GITHUB_TOKEN
)

$ErrorActionPreference = 'Stop'

$headers = @{ 'User-Agent' = 'LumenPlayer-BuildScript' }
if ($GitHubToken) { $headers['Authorization'] = "Bearer $GitHubToken" }

Write-Host 'Pobieranie informacji o najnowszym wydaniu mpv...' -ForegroundColor Cyan
$release = Invoke-RestMethod -Uri 'https://api.github.com/repos/shinchiro/mpv-winbuild-cmake/releases/latest' -Headers $headers
$asset = $release.assets |
    Where-Object { $_.name -match '^mpv-x86_64-\d+-git-[0-9a-f]+\.7z$' } |
    Select-Object -First 1

if (-not $asset) {
    throw 'Nie znaleziono artefaktu mpv-x86_64 w najnowszym wydaniu.'
}

$tempRoot = Join-Path ([System.IO.Path]::GetTempPath()) ('lumen-mpv-' + [Guid]::NewGuid().ToString('N'))
$archive = Join-Path $tempRoot $asset.name
New-Item -ItemType Directory -Force -Path $tempRoot, $Destination | Out-Null

try {
    Write-Host "Pobieranie $($asset.name) ($([math]::Round($asset.size / 1MB, 1)) MB)..." -ForegroundColor Cyan
    Invoke-WebRequest -Uri $asset.browser_download_url -OutFile $archive -UseBasicParsing

    Write-Host 'Rozpakowywanie...' -ForegroundColor Cyan
    tar -xf $archive -C $tempRoot
    if ($LASTEXITCODE -ne 0) { throw 'Nie udało się rozpakować archiwum (wymagany tar z Windows 10+).' }

    $mpv = Get-ChildItem -Path $tempRoot -Recurse -Filter 'mpv.exe' | Select-Object -First 1
    if (-not $mpv) { throw 'Archiwum nie zawiera mpv.exe.' }

    Copy-Item $mpv.FullName (Join-Path $Destination 'mpv.exe') -Force
    $d3d = Get-ChildItem -Path $tempRoot -Recurse -Filter 'd3dcompiler_43.dll' | Select-Object -First 1
    if ($d3d) { Copy-Item $d3d.FullName (Join-Path $Destination 'd3dcompiler_43.dll') -Force }

    $version = & (Join-Path $Destination 'mpv.exe') --version | Select-Object -First 1
    Set-Content -Path (Join-Path $Destination 'VERSION.txt') -Value $version -Encoding UTF8
    Write-Host "Gotowe: $version" -ForegroundColor Green
    Write-Host "Lokalizacja: $Destination" -ForegroundColor Green
}
finally {
    Remove-Item -Recurse -Force $tempRoot -ErrorAction SilentlyContinue
}
