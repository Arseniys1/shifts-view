param(
    [switch]$SkipBuild
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Push-Location $root

try {
    if (-not $SkipBuild) {
        & (Join-Path $root "build.ps1")
        if ($LASTEXITCODE -ne 0) {
            throw "Сборка программы завершилась с ошибкой."
        }
    }

    $candidates = @(
        (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe"),
        "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
        "C:\Program Files\Inno Setup 6\ISCC.exe"
    )

    $iscc = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $iscc) {
        $iscc = Get-ChildItem (Join-Path $env:LOCALAPPDATA "Programs") -Recurse -Filter ISCC.exe -ErrorAction SilentlyContinue |
            Select-Object -First 1 -ExpandProperty FullName
    }
    if (-not $iscc) {
        throw "Не найден ISCC.exe. Установите Inno Setup 6."
    }

    Write-Host "=== Установщик ==="
    & $iscc (Join-Path $root "installer\ShiftsView.iss")
    if ($LASTEXITCODE -ne 0) {
        throw "Inno Setup завершился с ошибкой."
    }

    $setup = Join-Path $root "dist\ShiftsView-1.0.3-Setup.exe"
    if (-not (Test-Path $setup)) {
        throw "Установщик не создан: $setup"
    }

    $files = @(
        "ShiftsView-1.0.3-Setup.exe",
        "ShiftsView-1.0.3.zip",
        "ShiftsView.exe"
    )
    $lines = foreach ($name in $files) {
        $path = Join-Path $root (Join-Path "dist" $name)
        if (-not (Test-Path $path)) {
            throw "Нет файла для контрольных сумм: $path"
        }
        $hash = (Get-FileHash -Algorithm SHA256 -Path $path).Hash.ToLowerInvariant()
        "$hash  $name"
    }
    [System.IO.File]::WriteAllLines(
        (Join-Path $root "dist\SHA256SUMS.txt"),
        $lines,
        (New-Object System.Text.UTF8Encoding($false)))

    Write-Host ""
    Write-Host "Готово."
    Write-Host "Установщик: $setup"
    Write-Host "Контрольные суммы: dist\SHA256SUMS.txt"
}
finally {
    Pop-Location
}
