# Protokollant

Windows-App, die das Schreiben von Laborprotokollen leichter macht: Während der
Übung sauber und geordnet sammeln (Screenshots, Notizen, Befehle), danach mit
einem Klick ein Word-Protokoll oder ein Paket für Claude bekommen.

Native Windows-App (C# / .NET 10 / WPF), alles lokal und offline.
Benutzeroberfläche auf Deutsch.

**Status:** In Entwicklung. Meilenstein 0 (Fundament, Installer, CI) ist umgesetzt,
die Funktionen folgen. Plan und Entscheidungen: [`docs/PLAN.md`](docs/PLAN.md).

## Installation

1. `Protokollant-Setup-<Version>.exe` ausführen (Installation pro Benutzer, keine Administratorrechte nötig).
2. Start über das Startmenü („Protokollant“).
3. Deinstallation über „Einstellungen → Apps“. Deine Protokolle unter
   `Dokumente\Laborprotokolle` und die Einstellungen bleiben dabei erhalten.

Auf dem Zielrechner muss nichts weiter installiert sein (.NET ist in der Exe enthalten).

Fehlerprotokolle der App liegen unter `%LOCALAPPDATA%\Protokollant\logs`
(in der App: „Logordner öffnen“).

## Entwicklung

Voraussetzungen: .NET 10 SDK, Inno Setup 6 (nur für den Installer), Git.
Fehlendes prüfen und per `winget` installieren:

```powershell
.\build\setup-tools.ps1 -NurPruefen   # nur prüfen
.\build\setup-tools.ps1               # fehlendes installieren
```

Bauen (Tests, Single-File-Exe, Installer):

```powershell
.\build\build.ps1
```

Ergebnis: `dist\app\Protokollant.exe` und `dist\Protokollant-Setup-<Version>.exe`.

Nur die Tests:

```powershell
dotnet test Protokollant.sln -c Release
```

Installer in einem stillen Durchlauf prüfen (installieren, starten, deinstallieren):

```powershell
.\build\verify-installer.ps1 -Installer dist\Protokollant-Setup-0.1.0.exe
```

Start-Test ohne Bedienung (zeigt das Fenster, speichert es als PNG und beendet sich):

```powershell
.\dist\app\Protokollant.exe --smoke-screenshot out\smoke.png
```

Die Projekte `Core` (und später `Imaging`, `Export`) enthalten keinen Windows-Code und
lassen sich auch unter Linux bauen und testen. Die Windows-Projekte lassen sich unter
Linux bauen, aber nicht starten; Start, Installer und Oberfläche prüft die CI
(`.github/workflows/ci.yml`) auf einem Windows-Runner.

## Projektstruktur

```
src/Protokollant.Core/   Pfade, Logging, Startparameter (später: Modelle, Vorlagen, Parser, Regeln)
src/Protokollant.App/    WPF-Oberfläche
tests/                   xUnit-Tests
build/                   build.ps1, setup-tools.ps1, verify-installer.ps1, installer.iss, make-icon.py
docs/                    Plan und Umsetzungspläne
```

Hotkeys, Bedienung und das Anpassen von Vorlagen werden hier dokumentiert, sobald es sie gibt.
