#requires -Version 5.1
<#
.SYNOPSIS
    Buduje jednoplikowy instalator Lumen Player (LumenPlayer-<wersja>-Setup.exe).

.DESCRIPTION
    Publikuje aplikację jako self-contained win-x64, pakuje ją razem z mpv,
    FFmpeg, whisper.cpp i modelem ggml-base do archiwum ZIP, a następnie dołącza
    archiwum do instalatora. Instalator nie wymaga .NET Runtime ani uprawnień
    administratora.

.PARAMETER ModelPath
    Ścieżka do modelu whisper (domyślnie szuka ggml-base.bin w %APPDATA%,
    native\whisper.cpp\models oraz models).

.PARAMETER SkipPublish
    Ponowna kompresja i pakowanie bez publikowania aplikacji.

.PARAMETER Label
    Krótki opis zmian dodawany do nazwy pliku (np. „poprawki”):
    LumenPlayer-<wersja>-<Label>-Setup.exe. Tylko litery, cyfry, kropka,
    podkreślenie i myślnik.

.EXAMPLE
    pwsh -File scripts\build-installer.ps1 -Label poprawki
    powershell -ExecutionPolicy Bypass -File scripts\build-installer.ps1
#>
[CmdletBinding()]
param(
    [string]$Configuration = 'Release',
    [string]$Runtime = 'win-x64',
    [string]$ModelPath = '',
    [string]$OutputDirectory = '',
    [string]$Label = '',
    [switch]$SkipPublish
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

function Find-Dotnet {
    $command = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }

    foreach ($candidate in @(
            (Join-Path $env:ProgramFiles 'dotnet\dotnet.exe'),
            (Join-Path ${env:ProgramFiles(x86)} 'dotnet\dotnet.exe'),
            (Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet\dotnet.exe'))) {
        if ($candidate -and (Test-Path $candidate)) { return $candidate }
    }

    throw 'Nie znaleziono dotnet.exe. Zainstaluj .NET SDK 10 i spróbuj ponownie.'
}

function Invoke-Dotnet {
    param([string[]]$Arguments)
    & $script:Dotnet @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet $($Arguments -join ' ') zakończył się kodem $LASTEXITCODE."
    }
}

function Format-Size([long]$Bytes) {
    if ($Bytes -ge 1GB) { return ('{0:0.00} GB' -f ($Bytes / 1GB)) }
    if ($Bytes -ge 1MB) { return ('{0:0.0} MB' -f ($Bytes / 1MB)) }
    return ('{0:0} KB' -f ($Bytes / 1KB))
}

$Dotnet = Find-Dotnet
$version = [regex]::Match(
    (Get-Content (Join-Path $root 'src\LumenPlayer.App\LumenPlayer.App.csproj') -Raw),
    '<Version>([^<]+)</Version>').Groups[1].Value
if (-not $version) { $version = '1.0.0' }

$appProject = Join-Path $root 'src\LumenPlayer.App\LumenPlayer.App.csproj'
$setupProject = Join-Path $root 'src\LumenPlayer.Setup\LumenPlayer.Setup.csproj'
$appPublish = Join-Path $root 'artifacts\publish\app'
$setupPublish = Join-Path $root 'artifacts\publish\setup'
$stage = Join-Path $root 'artifacts\installer-stage'
$payloadZip = Join-Path $root 'artifacts\installer-payload.zip'
$dist = if ($OutputDirectory) { $OutputDirectory } else { Join-Path $root 'dist' }
$installerName = if ($Label) { "LumenPlayer-$version-$Label-Setup.exe" } else { "LumenPlayer-$version-Setup.exe" }
if ($Label -and $Label -notmatch '^[A-Za-z0-9._-]+$') {
    throw "Etykieta instalatora może zawierać tylko litery, cyfry, kropkę, podkreślenie i myślnik: $Label"
}

$installerPath = Join-Path $dist $installerName
$payloadMagic = 'LUMENPAYLOAD001!'

Write-Host "Lumen Player $version — budowanie instalatora ($Runtime, $Configuration)" -ForegroundColor Cyan
Write-Host "dotnet: $Dotnet"

if (-not $SkipPublish) {
    Write-Host 'Publikowanie aplikacji (self-contained)...' -ForegroundColor Yellow
    Invoke-Dotnet -Arguments @(
        'publish', $appProject,
        '-c', $Configuration,
        '-r', $Runtime,
        '--self-contained', 'true',
        '-p:PublishSingleFile=false',
        '-p:DebugType=None',
        '-p:DebugSymbols=false',
        '-p:PublishReadyToRun=false',
        '-o', $appPublish
    )
}

$requiredFiles = @(
    'LumenPlayer.exe',
    'mpv\mpv.exe',
    'ffmpeg\ffmpeg.exe',
    'whisper\lumen-whisper.exe'
)

foreach ($relative in $requiredFiles) {
    $full = Join-Path $appPublish $relative
    if (-not (Test-Path $full)) {
        throw "Brak wymaganego pliku: $full. Uruchom scripts\fetch-mpv.ps1 i scripts\fetch-whisper.ps1."
    }
}

if (-not $ModelPath) {
    $candidates = @(
        (Join-Path $env:APPDATA 'LumenPlayer\models\ggml-base.bin'),
        (Join-Path $root 'native\whisper.cpp\models\ggml-base.bin'),
        (Join-Path $root 'models\ggml-base.bin')
    )
    $ModelPath = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
}

if (-not $ModelPath -or -not (Test-Path $ModelPath)) {
    throw ('Nie znaleziono modelu ggml-base.bin. Pobierz go przez scripts\fetch-whisper.ps1 ' +
        'albo wskaż ścieżkę parametrem -ModelPath.')
}

$ModelPath = (Resolve-Path $ModelPath).Path
Write-Host "Model whisper: $ModelPath ($(Format-Size (Get-Item $ModelPath).Length))"

Write-Host 'Przygotowywanie zawartości instalatora...' -ForegroundColor Yellow
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Path $stage -Force | Out-Null
Copy-Item (Join-Path $appPublish '*') $stage -Recurse -Force

$modelsDirectory = Join-Path $stage 'models'
New-Item -ItemType Directory -Path $modelsDirectory -Force | Out-Null
Copy-Item $ModelPath (Join-Path $modelsDirectory 'ggml-base.bin') -Force

# Dołącz informacje o licencjach komponentów zewnętrznych do zainstalowanej aplikacji.
$thirdPartyNotices = Join-Path $root 'THIRD-PARTY-NOTICES.md'
if (-not (Test-Path $thirdPartyNotices -PathType Leaf)) {
    throw "Brak pliku z informacjami licencyjnymi: $thirdPartyNotices"
}
Copy-Item $thirdPartyNotices (Join-Path $stage 'THIRD-PARTY-NOTICES.md') -Force

Get-ChildItem $stage -Recurse -File -Filter '*.pdb' | Remove-Item -Force

$stageSize = (Get-ChildItem $stage -Recurse -File | Measure-Object Length -Sum).Sum
Write-Host "Zawartość: $(Format-Size $stageSize)"

Write-Host 'Kompresja danych instalacyjnych (ZIP)...' -ForegroundColor Yellow
Add-Type -AssemblyName System.IO.Compression.FileSystem
if (Test-Path $payloadZip) { Remove-Item $payloadZip -Force }
[System.IO.Compression.ZipFile]::CreateFromDirectory(
    $stage,
    $payloadZip,
    [System.IO.Compression.CompressionLevel]::Optimal,
    $false)

$payloadSize = (Get-Item $payloadZip).Length
Write-Host "Dane instalacyjne: $(Format-Size $payloadSize)"

Write-Host 'Publikowanie instalatora (single-file, self-contained)...' -ForegroundColor Yellow
if (-not $SkipPublish) {
    Invoke-Dotnet -Arguments @(
        'publish', $setupProject,
        '-c', $Configuration,
        '-r', $Runtime,
        '--self-contained', 'true',
        '-p:PublishSingleFile=true',
        '-p:IncludeNativeLibrariesForSelfExtract=true',
        '-p:EnableCompressionInSingleFile=true',
        '-p:PublishTrimmed=false',
        '-p:PublishReadyToRun=false',
        '-p:DebugType=None',
        '-p:DebugSymbols=false',
        '-o', $setupPublish
    )
}

$setupExe = Join-Path $setupPublish 'LumenPlayerSetup.exe'
if (-not (Test-Path $setupExe)) {
    throw "Nie znaleziono zbudowanego instalatora: $setupExe"
}

New-Item -ItemType Directory -Path $dist -Force | Out-Null
Copy-Item $setupExe $installerPath -Force

Write-Host 'Dołączanie danych instalacyjnych do pliku .exe...' -ForegroundColor Yellow
$payloadStream = [System.IO.File]::Open($payloadZip, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::Read)
try {
    $outputStream = [System.IO.File]::Open($installerPath, [System.IO.FileMode]::Append, [System.IO.FileAccess]::Write, [System.IO.FileShare]::None)
    try {
        $payloadStream.CopyTo($outputStream)
        $magicBytes = [System.Text.Encoding]::ASCII.GetBytes($payloadMagic)
        $writer = New-Object System.IO.BinaryWriter($outputStream)
        $writer.Write($magicBytes)
        $writer.Write([long]$payloadStream.Length)
        $writer.Flush()
    }
    finally {
        $outputStream.Dispose()
    }
}
finally {
    $payloadStream.Dispose()
}

# Weryfikacja stopki i zakresu archiwum dołączonego do instalatora.
$magicBytes = [System.Text.Encoding]::ASCII.GetBytes($payloadMagic)
$footerLength = $magicBytes.Length + [BitConverter]::GetBytes([long]0).Length
$verify = [System.IO.File]::OpenRead($installerPath)
try {
    if ($verify.Length -lt $footerLength) {
        throw 'Weryfikacja instalatora nie powiodła się — plik jest krótszy niż stopka.'
    }

    $verify.Seek(-$footerLength, [System.IO.SeekOrigin]::End) | Out-Null
    $footer = New-Object byte[] $footerLength
    $readTotal = 0
    while ($readTotal -lt $footerLength) {
        $read = $verify.Read($footer, $readTotal, $footerLength - $readTotal)
        if ($read -le 0) { throw 'Nieoczekiwany koniec pliku podczas odczytu stopki.' }
        $readTotal += $read
    }

    $magic = [System.Text.Encoding]::ASCII.GetString($footer, 0, $magicBytes.Length)
    $embeddedZipSize = [BitConverter]::ToInt64($footer, $magicBytes.Length)
    $zipOffset = $verify.Length - $footerLength - $embeddedZipSize
    if ($magic -ne $payloadMagic -or
        $embeddedZipSize -ne $payloadSize -or
        $embeddedZipSize -le 0 -or
        $zipOffset -lt 0) {
        throw 'Weryfikacja instalatora nie powiodła się — niepoprawna sygnatura, rozmiar lub offset ZIP.'
    }

    $verify.Position = $zipOffset
    $zipHeader = New-Object byte[] 4
    $zipRead = $verify.Read($zipHeader, 0, $zipHeader.Length)
    if ($zipRead -ne 4 -or $zipHeader[0] -ne 0x50 -or $zipHeader[1] -ne 0x4B) {
        throw 'Weryfikacja instalatora nie powiodła się — dane ZIP nie zaczynają się poprawną sygnaturą.'
    }
}
finally {
    $verify.Dispose()
}

$installerSize = (Get-Item $installerPath).Length
$hash = (Get-FileHash $installerPath -Algorithm SHA256).Hash
$hashFile = Join-Path $dist 'SHA256.txt'
$installerFileName = [System.IO.Path]::GetFileName($installerPath)
$hashEntry = "$hash  $installerFileName"

# Zachowaj wpisy poprzednich instalatorów; zastąp tylko wpis tego samego pliku.
$previousHashes = @()
if (Test-Path $hashFile) {
    $previousHashes = @(Get-Content $hashFile | Where-Object {
        $_ -and ($_ -notmatch [regex]::Escape($installerFileName))
    })
}
@($previousHashes + $hashEntry) | Set-Content $hashFile -Encoding ASCII

Write-Host ''
Write-Host 'Gotowe.' -ForegroundColor Green
Write-Host "Instalator: $installerPath"
Write-Host "Rozmiar:    $(Format-Size $installerSize)"
Write-Host "SHA-256:    $hash"
Write-Host "Suma:       $hashFile"
