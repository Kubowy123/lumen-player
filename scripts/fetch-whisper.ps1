<#
.SYNOPSIS
    Buduje proces roboczy whisper.cpp (lumen-whisper.exe) i opcjonalnie pobiera modele.
.DESCRIPTION
    Pobiera oficjalne źródła whisper.cpp (https://github.com/ggml-org/whisper.cpp),
    buduje minimalny worker Lumen Player i kopiuje go do runtime/whisper.
    Modele pobierane są z oficjalnego repozytorium
    https://huggingface.co/ggerganov/whisper.cpp do wskazanego katalogu
    (domyślnie %APPDATA%\LumenPlayer\models).

    Skrypt nie instaluje niczego w systemie. Wymaga: git, cmake, ninja oraz
    kompilatora C/C++ (MinGW gcc/g++ lub MSVC).
.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts/fetch-whisper.ps1
.EXAMPLE
    powershell -ExecutionPolicy Bypass -File scripts/fetch-whisper.ps1 -Models base
#>
[CmdletBinding()]
param(
    [string]$WhisperCppRef = 'v1.9.5',
    [string[]]$Models = @(),
    [string]$ModelDirectory,
    [string]$Destination,
    [switch]$SkipBuild
)

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
if (-not $ModelDirectory) { $ModelDirectory = Join-Path $env:APPDATA 'LumenPlayer\models' }
if (-not $Destination) { $Destination = Join-Path $repoRoot 'runtime\whisper' }
$sourceDir = Join-Path $repoRoot 'native\whisper.cpp'
$workerDir = Join-Path $repoRoot 'native\lumen-whisper'
$buildDir = Join-Path $workerDir 'build'

function Get-CommandPath([string]$name) {
    $command = Get-Command $name -ErrorAction SilentlyContinue
    if (-not $command) { return $null }
    return $command.Source
}

if (-not $SkipBuild) {
    if (-not (Get-CommandPath 'git')) { throw 'Brak git w PATH.' }
    if (-not (Get-CommandPath 'cmake')) { throw 'Brak cmake w PATH.' }

    if (-not (Test-Path (Join-Path $sourceDir 'CMakeLists.txt'))) {
        Write-Host "Pobieranie źródeł whisper.cpp ($WhisperCppRef)..." -ForegroundColor Cyan
        New-Item -ItemType Directory -Force -Path (Split-Path $sourceDir) | Out-Null
        & git clone --depth 1 --branch $WhisperCppRef https://github.com/ggml-org/whisper.cpp $sourceDir
        if ($LASTEXITCODE -ne 0) { throw 'Nie udało się pobrać whisper.cpp.' }
    }

    $configureArgs = @(
        '-S', $workerDir,
        '-B', $buildDir,
        '-DCMAKE_BUILD_TYPE=Release'
    )

    $ninja = Get-CommandPath 'ninja'
    if ($ninja) {
        $configureArgs += @('-G', 'Ninja')
    }

    $gcc = Get-CommandPath 'gcc'
    $gxx = Get-CommandPath 'g++'
    if ($gcc -and $gxx) {
        $configureArgs += @("-DCMAKE_C_COMPILER=$gcc", "-DCMAKE_CXX_COMPILER=$gxx")
    }

    Write-Host 'Konfiguracja CMake...' -ForegroundColor Cyan
    & cmake @configureArgs
    if ($LASTEXITCODE -ne 0) { throw 'Konfiguracja CMake nie powiodła się.' }

    Write-Host 'Kompilacja lumen-whisper (to może potrwać kilka minut)...' -ForegroundColor Cyan
    & cmake --build $buildDir --config Release --target lumen-whisper
    if ($LASTEXITCODE -ne 0) { throw 'Kompilacja lumen-whisper nie powiodła się.' }

    $built = Get-ChildItem -Path $buildDir -Recurse -Filter 'lumen-whisper.exe' |
        Select-Object -First 1
    if (-not $built) { throw 'Nie znaleziono zbudowanego lumen-whisper.exe.' }

    New-Item -ItemType Directory -Force -Path $Destination | Out-Null
    Copy-Item $built.FullName (Join-Path $Destination 'lumen-whisper.exe') -Force
    Write-Host "Gotowe: $Destination\lumen-whisper.exe" -ForegroundColor Green
}

if ($Models.Count -gt 0) {
    New-Item -ItemType Directory -Force -Path $ModelDirectory | Out-Null
    foreach ($model in $Models) {
        $name = if ($model -like 'ggml-*') { $model } else { "ggml-$model.bin" }
        if (-not $name.EndsWith('.bin')) { $name += '.bin' }
        $target = Join-Path $ModelDirectory $name
        if (Test-Path $target) {
            Write-Host "Model już istnieje: $target" -ForegroundColor Yellow
            continue
        }

        $uri = "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/$name"
        Write-Host "Pobieranie modelu $name..." -ForegroundColor Cyan
        Invoke-WebRequest -Uri $uri -OutFile $target -UseBasicParsing
        $size = (Get-Item $target).Length
        Write-Host ("Zapisano {0} ({1:N1} MB)" -f $target, ($size / 1MB)) -ForegroundColor Green
    }
}

Write-Host ''
Write-Host 'Uwaga: modele i binarka whisper nie są częścią repozytorium Git.' -ForegroundColor DarkGray
