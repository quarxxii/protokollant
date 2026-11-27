# M0 – Fundament und Lieferkette: Umsetzungsplan

> **Für Umsetzer:** Pro Task der Reihe nach abarbeiten, Schritte als Checkboxen abhaken, nach jedem Task committen.
> Ausführung: nativ in dieser Sitzung (keine Subagenten; so von der Nutzerin/dem Nutzer freigegeben mit „ja bitte starte“).

**Ziel:** Eine startbare, installierbare Windows-App-Hülle (leeres Fenster mit Icon) samt Logging, Crash-Handler, Single-File-Exe, Inno-Setup-Installer, `winget`-Werkzeugcheck und Windows-CI. Noch keine Fachfunktion.

**Architektur:** `Protokollant.Core` (net10.0, ohne Windows-Bezug) enthält Pfade, Logging-Setup und Startparameter und wird unter Linux getestet. `Protokollant.App` (net10.0-windows, WPF) ist eine dünne Hülle darüber. Build/Installer liegen in `build/`, CI in `.github/workflows/`.

**Tech-Stack:** .NET 10 SDK, WPF, xUnit, Serilog (+ File-Sink), Inno Setup 6, PowerShell, GitHub Actions.

**Spec:** `docs/PLAN.md` (Abschnitte 2 „Entscheidungen“ und 4 „M0“).

## Global Constraints

- Laufzeit **.NET 10 (LTS)**; `Core` = `net10.0`, `App` = `net10.0-windows`.
- Log liegt unter `%LOCALAPPDATA%\Protokollant\logs`; Protokolle später unter `Dokumente\Laborprotokolle\`.
- Auslieferung: **self-contained Single-File-Exe** plus **Inno-Setup-Installer** (pro Benutzer, ohne Admin, Startmenü-Eintrag, Deinstallation). Die Deinstallation löscht keine Protokolle.
- Saubere **Per-Monitor-DPI**-Unterstützung (Manifest `PerMonitorV2`).
- Alles lokal und offline, keine Telemetrie. Benutzeroberfläche **Deutsch**.
- `Core` kennt weder Windows noch WPF; seine Tests laufen unter Linux und Windows.
- Konventionen: Code-Bezeichner Englisch, UI-Texte/Doku/Commit-Messages Deutsch. Keine Namen oder Mailadressen in Repo-Dateien.
- Warnungen sind Fehler (`TreatWarningsAsErrors`).

## Review Focus

1. **Log-Ordner nicht anlegbar/schreibbar:** Die App startet trotzdem (Fallback nach `%TEMP%`), sie stürzt nie wegen des Logs ab.
2. **Benutzerprofil mit Leerzeichen und Umlauten** (`C:\Users\Zoë Müller\…`): Pfade bleiben korrekt.
3. **Unbekannte oder unvollständige Startparameter** (`--smoke-screenshot` ohne Wert, `--foo`): ignorieren statt abstürzen.
4. **Smoke-Screenshot in nicht vorhandenen Ordner:** Ordner wird angelegt.
5. **Fehler im Fehler-Handler:** Der Crash-Handler zeigt höchstens einen Dialog und läuft nicht in eine Endlosschleife.

---

### Task 1: Solution, Build-Konfiguration, `AppPaths`

**Files:**
- Create: `global.json`, `Directory.Build.props`, `Directory.Packages.props`, `Protokollant.sln`
- Create: `src/Protokollant.Core/Protokollant.Core.csproj`, `src/Protokollant.Core/AppPaths.cs`
- Create: `tests/Protokollant.Core.Tests/Protokollant.Core.Tests.csproj`, `tests/Protokollant.Core.Tests/AppPathsTests.cs`

**Interfaces:**
- Produces: `public sealed class AppPaths` mit
  `AppPaths(string? localAppDataRoot = null, string? documentsRoot = null)`,
  `string DataRoot` (`<localAppData>/Protokollant`), `string LogDirectory` (`<DataRoot>/logs`),
  `string ProjectsRoot` (`<documents>/Laborprotokolle`). Ohne Argumente: `Environment.GetFolderPath(LocalApplicationData / MyDocuments)`.

- [ ] **Step 1:** `global.json` (SDK 10.0.x, `rollForward: latestFeature`), `Directory.Build.props` (Nullable, ImplicitUsings, LangVersion latest, TreatWarningsAsErrors, `Version` 0.1.0, Product „Protokollant“), zentrale Paketverwaltung in `Directory.Packages.props`; `Protokollant.sln` im klassischen Format (`dotnet new sln --format sln`), beide Projekte eintragen.
- [ ] **Step 2: Failing Tests** in `AppPathsTests`: `LogDirectory_is_DataRoot_logs`, `ProjectsRoot_is_Dokumente_Laborprotokolle`, `Paths_keep_spaces_and_umlauts` (Wurzel `…/Zoë Müller/AppData`), `Default_ctor_resolves_nonempty_paths`.
- [ ] **Step 3:** `dotnet test tests/Protokollant.Core.Tests` → Erwartet: Build-Fehler/FAIL (`AppPaths` fehlt).
- [ ] **Step 4:** `AppPaths` implementieren (reine Pfadlogik mit `Path.Combine`, legt nichts an).
- [ ] **Step 5:** `dotnet test` → Erwartet: 4 bestanden. **Commit:** „M0: Solution, Build-Konfiguration und AppPaths“.

### Task 2: Logging (`LogSetup`)

**Files:** Create `src/Protokollant.Core/Logging/LogSetup.cs`, `tests/Protokollant.Core.Tests/LogSetupTests.cs` (Collection `"Log"`, nicht parallel, da globaler `Log.Logger`). NuGet: `Serilog`, `Serilog.Sinks.File`.

**Interfaces:**
- Consumes: `AppPaths.LogDirectory`.
- Produces: `public static class LogSetup` mit
  `static string? Init(string logDirectory)` → gibt das tatsächlich verwendete Log-Verzeichnis zurück (`null`, wenn gar kein Datei-Log möglich war), wirft nie;
  `static void Shutdown()` (`Log.CloseAndFlush`).
  Datei `protokollant-.log`, täglich rollend, 14 Dateien behalten, `shared: true`,
  Format `{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {Message:lj}{NewLine}{Exception}`.
  Fallback bei Fehler: `<TEMP>/Protokollant/logs`.

- [ ] **Step 1: Failing Tests:** `Init_writes_message_to_file_in_given_directory` (Verzeichnis mit Leerzeichen und „ü“; nach `Shutdown()` enthält genau eine `protokollant-*.log` den Text) und `Init_falls_back_to_temp_when_directory_cannot_be_created` (Ziel unterhalb einer *Datei*, funktioniert auch als root; Rückgabewert liegt unter `Path.GetTempPath()`, kein Wurf).
- [ ] **Step 2:** `dotnet test --filter LogSetupTests` → FAIL.
- [ ] **Step 3:** `LogSetup` implementieren (Verzeichnis anlegen + Schreibprobe in try/catch; bei Fehler Fallback; `Log.Logger` konfigurieren).
- [ ] **Step 4:** Tests → bestanden. **Commit:** „M0: Logging mit Fallback“.

### Task 3: Startparameter (`StartupOptions`)

**Files:** Create `src/Protokollant.Core/Startup/StartupOptions.cs`, `tests/Protokollant.Core.Tests/StartupOptionsTests.cs`.

**Interfaces:**
- Produces: `public sealed record StartupOptions(string? SmokeScreenshotPath, TimeSpan SmokeDelay)` mit
  `bool IsSmoke`, `static StartupOptions Parse(IReadOnlyList<string> args)`.
  Parameter `--smoke-screenshot <Pfad>` und `--smoke-delay-ms <n>` (Standard 1500, Bereich 0–60000, ungültig → Standard), Groß/Kleinschreibung egal, Unbekanntes wird ignoriert.

- [ ] **Step 1: Failing Tests:** `No_args_is_not_smoke`, `Screenshot_path_is_parsed`, `Missing_value_is_ignored` (`["--smoke-screenshot"]` → nicht Smoke), `Unknown_args_are_ignored`, `Flags_are_case_insensitive`, `Delay_is_parsed_and_clamped` (`70000` → 60000, `abc` → 1500, `-5` → 0).
- [ ] **Step 2:** Tests → FAIL. **Step 3:** `Parse` implementieren. **Step 4:** Tests → bestanden.
- [ ] **Step 5: Commit:** „M0: Startparameter für den Smoke-Test“.

### Task 4: WPF-Hülle `Protokollant.App`

**Files:**
- Create: `src/Protokollant.App/Protokollant.App.csproj` (`net10.0-windows`, `UseWPF`, `ApplicationManifest`, `ApplicationIcon`, `NoWarn WPF0001`), `app.manifest` (PerMonitorV2, `longPathAware`), `App.xaml(.cs)`, `MainWindow.xaml(.cs)`, `Assets/app.ico`
- Create: `build/make-icon.py` (erzeugt `app.ico` mit 16/24/32/48/64/128/256 px per Pillow)
- Modify: `Protokollant.sln` (Projekt eintragen)

**Interfaces:**
- Consumes: `AppPaths`, `LogSetup.Init/Shutdown`, `StartupOptions.Parse`.
- Produces: Startablauf in `App.OnStartup`: Optionen lesen → Logging starten → drei Fehler-Handler (`DispatcherUnhandledException`, `AppDomain.UnhandledException`, `TaskScheduler.UnobservedTaskException`) loggen und zeigen **einen** deutschen Dialog (Wiederholungssperre per `Interlocked`) → `MainWindow` zeigen. Im Smoke-Modus: nach `SmokeDelay` das Fenster mit `RenderTargetBitmap` als PNG nach `SmokeScreenshotPath` schreiben (Ordner anlegen), Exitcode `0`; jeder Fehler dabei → Exitcode `1`.
- `MainWindow`: Titel „Protokollant“, Version (`AssemblyInformationalVersion` ohne `+Hash`), Schaltfläche „Logordner öffnen“. `Application.ThemeMode = System` (Fluent, Hell/Dunkel).

- [ ] **Step 1:** Icon-Generator schreiben und ausführen (`python3 build/make-icon.py`), `app.ico` committen.
- [ ] **Step 2:** Projekt, Manifest, XAML und Code-behind nach obiger Schnittstelle anlegen.
- [ ] **Step 3: Verifikation (Linux-Cross-Build):**
  `dotnet build src/Protokollant.App -c Release -p:EnableWindowsTargeting=true` → Erwartet: `0 Warnung(en)`, `0 Fehler`. Manifest prüfen: `grep -c PerMonitorV2 src/Protokollant.App/app.manifest` → `1`.
  *Hinweis: Starten ist hier nicht möglich; der Start wird in Task 6 durch die CI belegt.*
- [ ] **Step 4: Commit:** „M0: WPF-Hülle mit Icon, DPI-Manifest, Crash-Handler und Smoke-Modus“.

### Task 5: Single-File-Exe, Installer, Werkzeugcheck

**Files:**
- Create: `src/Protokollant.App/Properties/PublishProfiles/SingleFile.pubxml` (win-x64, self-contained, `PublishSingleFile`, `IncludeNativeLibrariesForSelfExtract`, `EnableCompressionInSingleFile`, Ausgabe `dist/app`)
- Create: `build/build.ps1` (Parameter `-Configuration`, `-SkipInstaller`; `dotnet test` → publish → `ISCC` → `dist/Protokollant-Setup-<Version>.exe`)
- Create: `build/installer.iss` (feste `AppId`-GUID, `PrivilegesRequired=lowest`, Startmenü-Eintrag, optionale Desktop-Verknüpfung, `CloseApplications=yes`, Deutsch, Deinstallation entfernt keine Protokolle)
- Create: `build/setup-tools.ps1` (Schalter `-NurPruefen`; prüft .NET-10-SDK, Inno Setup 6, Git; fehlende per `winget install --id Microsoft.DotNet.SDK.10 / JRSoftware.InnoSetup / Git.Git --silent --accept-source-agreements --accept-package-agreements`)
- Create: `build/verify-installer.ps1` (Stiller Test: Installer mit `/VERYSILENT /DIR=<Temp>`, prüft Exe, Startmenü-Verknüpfung und Uninstaller, startet die Exe im Smoke-Modus, deinstalliert und prüft, dass alles weg ist)

**Interfaces:** Produces `dist/app/Protokollant.exe` und `dist/Protokollant-Setup-<Version>.exe`; `verify-installer.ps1 -Installer <Pfad>` endet mit Exitcode 0 bei Erfolg.

- [ ] **Step 1:** Dateien anlegen.
- [ ] **Step 2: Verifikation (Cross-Publish unter Linux):**
  `dotnet publish src/Protokollant.App -c Release -p:PublishProfile=SingleFile -p:EnableWindowsTargeting=true` → Erwartet: `dist/app/Protokollant.exe` existiert, `file` meldet `PE32+ executable`, nur eine Exe (plus ggf. `.pdb`).
- [ ] **Step 3:** PowerShell-Syntax prüfen: `pwsh` per `dotnet tool install --global PowerShell` bereitstellen, jede `.ps1` mit `[System.Management.Automation.Language.Parser]::ParseFile` parsen → keine Fehler; `setup-tools.ps1 -NurPruefen` unter Linux ausführen → meldet `winget` fehlend, ohne Absturz.
- [ ] **Step 4:** Installer und `verify-installer.ps1` sind unter Linux **nicht ausführbar**; sie werden in Task 6 in der CI belegt.
- [ ] **Step 5: Commit:** „M0: Single-File-Publish, Installer und Werkzeugcheck“.

### Task 6: Windows-CI, README, Abschluss

**Files:** Create `.github/workflows/ci.yml`; Modify `README.md`, `docs/PLAN.md` (M0-Status).

**Interfaces:** Workflow mit zwei Jobs: `core-tests` (ubuntu-latest: `dotnet test` für `Protokollant.Core.Tests`) und `windows` (windows-latest: Restore, Build, alle Tests, Publish, Inno Setup bereitstellen, `build/build.ps1`, `build/verify-installer.ps1`, Smoke-Start `Protokollant.exe --smoke-screenshot artifacts/smoke.png` mit Exitcode-Prüfung). Artefakte: Installer, Exe, `smoke.png`, Logs. Auslöser: `push` und `pull_request`.

- [ ] **Step 1:** Workflow schreiben; `python3 -c "import yaml; yaml.safe_load(open('.github/workflows/ci.yml'))"` → kein Fehler.
- [ ] **Step 2:** README um „Entwicklung“ ergänzen (Voraussetzungen, `setup-tools.ps1`, `build.ps1`, Tests).
- [ ] **Step 3: Gesamtprüfung:** `dotnet build Protokollant.sln -p:EnableWindowsTargeting=true` und `dotnet test tests/Protokollant.Core.Tests` → grün; `git status` sauber.
- [ ] **Step 4: Commit:** „M0: Windows-CI, README und Abschluss“.

## Selbstprüfung

- *Spec-Abdeckung M0:* Solution/Tests (T1–3), Logging (T2), Dummy-Fenster mit Icon (T4), Single-File-Exe (T5), Installer (T5), `setup-tools.ps1` (T5), CI mit Smoke-Start und Screenshot (T6). ✔
- *Ehrliche Lücke:* Start der App, Installer-Lauf und CI sind in dieser Sitzung nicht ausführbar (Linux, kein GitHub-Remote). Sie sind geschrieben und werden belegt, sobald das Remote steht bzw. auf deinem PC.
