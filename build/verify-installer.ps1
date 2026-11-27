<#
.SYNOPSIS
    Stiller Test des Installers: installieren, starten (Smoke-Test), deinstallieren.

.DESCRIPTION
    Prüft nacheinander:
      1. Installation ohne Rückfrage in einen Ordner mit Leerzeichen und Umlaut
      2. Exe, Startmenü-Eintrag, Deinstallationsprogramm und Registry-Eintrag sind vorhanden
      3. Die installierte Exe startet, zeichnet ihr Fenster und beendet sich mit Exitcode 0
      4. Deinstallation entfernt alles wieder
    Endet mit Exitcode 0 bei Erfolg, sonst mit einer Fehlermeldung.

.PARAMETER Installer
    Pfad zu Protokollant-Setup-<Version>.exe

.PARAMETER WorkDir
    Arbeitsordner (Installationsziel, Logs, Screenshot). Standard: %TEMP%\protokollant-verify

.EXAMPLE
    .\build\verify-installer.ps1 -Installer dist\Protokollant-Setup-0.1.0.exe
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Installer,
    [string]$WorkDir = (Join-Path ([IO.Path]::GetTempPath()) 'protokollant-verify')
)

$ErrorActionPreference = 'Stop'

# Muss zur AppId in installer.iss passen (Inno Setup hängt "_is1" an).
$uninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{B6B3E4C2-5D1A-4E7B-9C58-3F2A8D6E1C47}_is1'
$shortcut = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Protokollant.lnk'

function Assert-That {
    param([bool]$Condition, [string]$Message)
    if (-not $Condition) { throw "FEHLGESCHLAGEN: $Message" }
    Write-Host "  [OK] $Message" -ForegroundColor Green
}

function Wait-Until {
    param([scriptblock]$Condition, [int]$TimeoutSeconds = 60)
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        if (& $Condition) { return $true }
        Start-Sleep -Milliseconds 500
    }
    return [bool](& $Condition)
}

$Installer = (Resolve-Path $Installer).Path
$installDir = Join-Path $WorkDir 'Programm Ümlaut'
$setupLog = Join-Path $WorkDir 'setup.log'
$screenshot = Join-Path $WorkDir 'smoke.png'
$exe = Join-Path $installDir 'Protokollant.exe'

if (Test-Path $WorkDir) { Remove-Item $WorkDir -Recurse -Force }
New-Item -ItemType Directory -Path $WorkDir | Out-Null

Write-Host '1. Installation' -ForegroundColor Cyan
$setupArgs = @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/SP-', "/DIR=`"$installDir`"", "/LOG=`"$setupLog`"")
$setup = Start-Process -FilePath $Installer -ArgumentList $setupArgs -Wait -PassThru
Assert-That ($setup.ExitCode -eq 0) "Installer endet mit Exitcode 0 (war $($setup.ExitCode); Log: $setupLog)"

Write-Host '2. Installierte Dateien' -ForegroundColor Cyan
Assert-That (Test-Path $exe) 'Protokollant.exe liegt im Zielordner'
Assert-That (Test-Path $shortcut) 'Startmenü-Eintrag "Protokollant" ist angelegt'
$uninstaller = Get-ChildItem $installDir -Filter 'unins*.exe' | Select-Object -First 1
Assert-That ($null -ne $uninstaller) 'Deinstallationsprogramm ist vorhanden'
Assert-That (Test-Path $uninstallKey) 'Eintrag unter "Apps und Features" (Registry) ist vorhanden'

Write-Host '3. Start (Smoke-Test)' -ForegroundColor Cyan
$app = Start-Process -FilePath $exe -ArgumentList @('--smoke-screenshot', "`"$screenshot`"") -PassThru
$finished = $app.WaitForExit(60000)
if (-not $finished) { $app.Kill(); throw 'FEHLGESCHLAGEN: Die App hat sich im Smoke-Test nicht innerhalb von 60 s beendet.' }
Assert-That ($app.ExitCode -eq 0) "App endet im Smoke-Test mit Exitcode 0 (war $($app.ExitCode))"
Assert-That ((Test-Path $screenshot) -and ((Get-Item $screenshot).Length -gt 1000)) 'Screenshot des Fensters wurde geschrieben'

Write-Host '4. Deinstallation' -ForegroundColor Cyan
# Das Deinstallationsprogramm startet eine Kopie von sich und beendet sich sofort: deshalb auf das Ergebnis warten.
Start-Process -FilePath $uninstaller.FullName -ArgumentList @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART') | Out-Null
$removed = Wait-Until { -not (Test-Path $exe) -and -not (Test-Path $shortcut) -and -not (Test-Path $uninstallKey) }
Assert-That $removed 'Exe, Startmenü-Eintrag und Registry-Eintrag sind entfernt'

Write-Host ''
Write-Host 'Installer-Test bestanden.' -ForegroundColor Green
