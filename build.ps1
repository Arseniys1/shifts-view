param(
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Push-Location $root

try {
    if (-not $SkipTests) {
        Write-Host '=== Тесты ===' -ForegroundColor Cyan
        dotnet run --project tests\ShiftsView.Tests\ShiftsView.Tests.csproj -c Release
        if ($LASTEXITCODE -ne 0) {
            throw 'Тесты не прошли.'
        }
    }

    Write-Host '=== Сборка ===' -ForegroundColor Cyan
    dotnet build src\ShiftsView\ShiftsView.csproj -c Release -t:Rebuild
    if ($LASTEXITCODE -ne 0) {
        throw 'Сборка не удалась.'
    }

    $out = Join-Path $root 'src\ShiftsView\bin\Release\net48'
    $dist = Join-Path $root 'dist'
    New-Item -ItemType Directory -Force -Path $dist | Out-Null

    Copy-Item (Join-Path $out 'ShiftsView.exe') $dist -Force
    Copy-Item (Join-Path $out 'ShiftsView.exe.config') $dist -Force
    Copy-Item (Join-Path $root 'README.md') $dist -Force
    Copy-Item (Join-Path $root 'docs') $dist -Recurse -Force

    $zip = Join-Path $dist 'ShiftsView-1.0.2.zip'
    if (Test-Path $zip) {
        Remove-Item $zip -Force
    }

    Push-Location $dist
    try {
        Compress-Archive -Path 'ShiftsView.exe', 'ShiftsView.exe.config', 'README.md', 'docs' `
            -DestinationPath $zip -CompressionLevel Optimal
    }
    finally {
        Pop-Location
    }

    Write-Host ''
    Write-Host 'Готово.' -ForegroundColor Green
    Write-Host "Программа: $dist\ShiftsView.exe"
    Write-Host "Архив:     $zip"
}
finally {
    Pop-Location
}
