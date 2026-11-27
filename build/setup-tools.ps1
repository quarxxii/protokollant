<#
.SYNOPSIS
    Prüft, welche Entwicklungswerkzeuge fehlen, und installiert sie per winget.

.DESCRIPTION
    Benötigt werden: .NET 10 SDK, Inno Setup 6 (für den Installer) und Git.
    Die App selbst braucht auf dem Zielrechner nichts davon (self-contained).

.PARAMETER NurPruefen
    Nur prüfen und anzeigen, nichts installieren. Exitcode 0 = alles da, 2 = es fehlt etwas.

.EXAMPLE
    .\build\setup-tools.ps1 -NurPruefen
    .\build\setup-tools.ps1
#>
[CmdletBinding()]
param(
    [switch]$NurPruefen
)

$ErrorActionPreference = 'Stop'

function Test-DotNetSdk10 {
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { return $false }
    $sdks = & dotnet --list-sdks 2>$null
    return [bool]($sdks | Where-Object { $_ -match '^10\.' })
}

function Test-InnoSetup {
    if (Get-Command ISCC.exe -ErrorAction SilentlyContinue) { return $true }
    $localPrograms = if ($env:LOCALAPPDATA) { Join-Path $env:LOCALAPPDATA 'Programs' }
    $bases = @(${env:ProgramFiles(x86)}, $env:ProgramFiles, $localPrograms) | Where-Object { $_ }
    foreach ($base in $bases) {
        if (Test-Path (Join-Path $base 'Inno Setup 6\ISCC.exe')) { return $true }
    }
    return $false
}

function Test-Git {
    return [bool](Get-Command git -ErrorAction SilentlyContinue)
}

$tools = @(
    [pscustomobject]@{ Name = '.NET 10 SDK'; WingetId = 'Microsoft.DotNet.SDK.10'; Test = { Test-DotNetSdk10 } }
    [pscustomobject]@{ Name = 'Inno Setup 6'; WingetId = 'JRSoftware.InnoSetup'; Test = { Test-InnoSetup } }
    [pscustomobject]@{ Name = 'Git'; WingetId = 'Git.Git'; Test = { Test-Git } }
)

Write-Host 'Prüfe Entwicklungswerkzeuge ...' -ForegroundColor Cyan
$missing = @()
foreach ($tool in $tools) {
    if (& $tool.Test) {
        Write-Host ("  [OK]     {0}" -f $tool.Name) -ForegroundColor Green
    }
    else {
        Write-Host ("  [FEHLT]  {0}" -f $tool.Name) -ForegroundColor Yellow
        $missing += $tool
    }
}

if ($missing.Count -eq 0) {
    Write-Host 'Alles vorhanden.' -ForegroundColor Green
    exit 0
}

if ($NurPruefen) {
    Write-Host ''
    Write-Host 'Zum Installieren: .\build\setup-tools.ps1 (ohne -NurPruefen)'
    exit 2
}

if (-not (Get-Command winget -ErrorAction SilentlyContinue)) {
    Write-Host ''
    Write-Host 'winget wurde nicht gefunden.' -ForegroundColor Red
    Write-Host 'Installiere den "App-Installer" aus dem Microsoft Store (Windows 10 ab 1809 / Windows 11) und starte das Skript erneut.'
    exit 1
}

foreach ($tool in $missing) {
    Write-Host ''
    Write-Host ("Installiere {0} ({1}) ..." -f $tool.Name, $tool.WingetId) -ForegroundColor Cyan
    & winget install --id $tool.WingetId --exact --silent --accept-source-agreements --accept-package-agreements
    if ($LASTEXITCODE -ne 0) {
        Write-Host ("Installation von {0} fehlgeschlagen (Exitcode {1})." -f $tool.Name, $LASTEXITCODE) -ForegroundColor Red
        exit 1
    }
}

Write-Host ''
Write-Host 'Fertig. Öffne ein neues Terminal, damit die geänderten Pfade (PATH) gelten.' -ForegroundColor Green
