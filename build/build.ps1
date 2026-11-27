<#
.SYNOPSIS
    Baut Protokollant: Tests, Single-File-Exe und Installer.

.DESCRIPTION
    Ergebnis:
      dist\app\Protokollant.exe                  self-contained Single-File-Exe
      dist\Protokollant-Setup-<Version>.exe      Installer (Inno Setup)

.PARAMETER SkipTests
    Tests überspringen.

.PARAMETER SkipInstaller
    Nur die Exe bauen, keinen Installer.

.EXAMPLE
    .\build\build.ps1
#>
[CmdletBinding()]
param(
    [switch]$SkipTests,
    [switch]$SkipInstaller
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

function Invoke-Step {
    param([string]$Title, [scriptblock]$Action)
    Write-Host ''
    Write-Host "=== $Title ===" -ForegroundColor Cyan
    & $Action
    if ($LASTEXITCODE -ne 0) {
        throw "Schritt fehlgeschlagen: $Title (Exitcode $LASTEXITCODE)"
    }
}

function Find-Iscc {
    $command = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }
    $localPrograms = if ($env:LOCALAPPDATA) { Join-Path $env:LOCALAPPDATA 'Programs' }
    $bases = @(${env:ProgramFiles(x86)}, $env:ProgramFiles, $localPrograms) | Where-Object { $_ }
    foreach ($base in $bases) {
        $candidate = Join-Path $base 'Inno Setup 6\ISCC.exe'
        if (Test-Path $candidate) { return $candidate }
    }
    throw 'Inno Setup 6 (ISCC.exe) wurde nicht gefunden. Installieren mit: .\build\setup-tools.ps1'
}

# Version steht an genau einer Stelle: Directory.Build.props
[xml]$props = Get-Content (Join-Path $root 'Directory.Build.props')
$version = @($props.Project.PropertyGroup.Version | Where-Object { $_ })[0]
if (-not $version) { throw 'Keine <Version> in Directory.Build.props gefunden.' }
Write-Host "Protokollant $version" -ForegroundColor Green

if (Test-Path (Join-Path $root 'dist')) {
    Remove-Item (Join-Path $root 'dist') -Recurse -Force
}

if (-not $SkipTests) {
    Invoke-Step 'Tests' { dotnet test Protokollant.sln -c Release --nologo }
}

Invoke-Step 'Single-File-Exe veröffentlichen' {
    dotnet publish src/Protokollant.App -p:PublishProfile=SingleFile --nologo
}

$exe = Join-Path $root 'dist\app\Protokollant.exe'
if (-not (Test-Path $exe)) { throw "Exe nicht gefunden: $exe" }
Write-Host ("Exe: {0} ({1:N1} MB)" -f $exe, ((Get-Item $exe).Length / 1MB))

if ($SkipInstaller) {
    Write-Host 'Installer übersprungen.' -ForegroundColor Yellow
    exit 0
}

$iscc = Find-Iscc
Invoke-Step 'Installer bauen' {
    & $iscc /Qp "/DAppVersion=$version" "/DSourceDir=$root\dist\app" (Join-Path $root 'build\installer.iss')
}

$installer = Join-Path $root "dist\Protokollant-Setup-$version.exe"
if (-not (Test-Path $installer)) { throw "Installer nicht gefunden: $installer" }
Write-Host ("Installer: {0} ({1:N1} MB)" -f $installer, ((Get-Item $installer).Length / 1MB)) -ForegroundColor Green
