# Protokollant – Plan mit Meilensteinen

Stand: 2026-11-27 · Status: **Entwurf zur Freigabe** (es ist noch kein Produktcode geschrieben)

## 1. Ziel

Während der Übung mit möglichst wenigen Klicks sauber und geordnet sammeln –
Aufnahmen, Notizen, Befehle, pro Angabe-Punkt. Danach mit einem Klick:

- ein **Word-Protokoll (.docx)** nach Vorlage,
- ein **Paket für Claude (.zip)**,
- oder eine **Bildersammlung**.

Nicht themengebunden: Die App kennt keine Labors, nur Angabe-Punkte, Aufnahmen,
Notizen und Regeln, die du selbst ergänzen kannst.

## 2. Entscheidungen (meine Calls – du kannst widersprechen)

| Thema | Entscheidung | Warum | Verworfen |
|---|---|---|---|
| Laufzeit | **.NET 10 (LTS)** statt .NET 8 | Der Support von .NET 8 endete am 10.11.2026. .NET 10 wird bis 14.11.2028 unterstützt. WPF hat ab .NET 9 ein eingebautes Fluent-Theme (Windows-11-Look, Hell/Dunkel) – keine Fremdbibliothek nötig. | .NET 8 (läuft aus), .NET 11 (STS, kurze Laufzeit) |
| Oberfläche | **WPF**, MVVM (CommunityToolkit.Mvvm) | Single-File-Exe, globale Hotkeys, Always-on-top-Leiste, Aufnahme-Overlay und Per-Monitor-DPI sind in WPF ausgereift. | WinUI 3: ohne MSIX-Paketierung für Single-File/Hotkeys/Overlays unnötig riskant |
| Bildverarbeitung | **SkiaSharp** | Ein Renderer für Editor *und* Export (WYSIWYG), läuft auch unter Linux/CI → Bildlogik ist automatisiert testbar. | System.Drawing/WPF-Rendering (nur Windows, zwei Pfade) |
| Bearbeitung | **Nicht-destruktiv**: Original bleibt unverändert, Änderungen sind eine Liste von Operationen (JSON) | Rückgängig, Neu-Rendern in jeder Auflösung, nichts geht verloren | Bild direkt überschreiben |
| OCR | **Windows.Media.Ocr** hinter einer Schnittstelle (`IOcrEngine`) | Offline, liefert Wort-Rahmen → „Klick auf Textzeile = sauberer Rahmen“. Braucht das Windows-Sprachpaket „Deutsch – OCR“; die App prüft das und erklärt die Installation. | Tesseract (zusätzliche Binärdateien, kein Mehrwert) |
| PDF-Angabe | **Windows.Data.Pdf** (Seiten rendern) → OCR | Kein Zusatzpaket | PDF-Bibliotheken von Drittanbietern |
| Scan-Modus (Handyfotos) | **OpenCvSharp** (Perspektive, Begradigen, Weißabgleich) | Nur dafür nötig, kommt erst in Meilenstein 7 | Eigenbau der Kantenerkennung |
| Word-Export | **DocumentFormat.OpenXml** + `OpenXmlValidator` | Läuft ohne Word, auch unter Linux/CI | Word-Automation (braucht Word) |
| Eigene Vorlage | Ein früheres Protokoll (.docx) wird **analysiert**, nicht blind kopiert: Formatvorlagen, Nummerierung, Theme, Kopf-/Fußzeile, Seitenränder und Deckblatt-Stil werden übernommen; Deckblatt-Felder per Platzhalter `{{Titel}}` oder Beschriftungserkennung („Klasse: …“) | Genau die Anforderung „übernimmt Formatvorlagen, Kopf-/Fußzeile, Deckblatt-Stil“ | Datei kopieren und Text ersetzen (bricht bei jeder Abweichung) |
| Verzeichnisse | Inhalts-/Abbildungsverzeichnis, Seitenzahlen und Abbildungsnummern als **echte Word-Felder**, vorbefüllt | Seitenzahlen kann ohne Word niemand exakt berechnen. Word aktualisiert die Felder beim Öffnen (dabei erscheint ggf. einmal eine Rückfrage). | Feste Texte (veralten bei jeder Änderung) |
| Installer | **Inno Setup** (pro Benutzer, ohne Admin, Startmenü, Deinstallation) | Einfach, bewährt, skriptbar | MSIX (Signierzertifikat nötig), WiX (viel Aufwand) |
| Projektformat | Ein Ordner pro Protokoll: `projekt.json` + `bilder/` | Einfach, kopierbar, versionierbar | Datenbank (unnötig) |
| Absturzsicherheit | Bild wird **zuerst** auf die Platte geschrieben, danach der Eintrag. `projekt.json` wird atomar geschrieben (temp + Ersetzen) mit `.bak`. Verwaiste Bilder landen beim Laden im „Eingang“. | Eine Aufnahme ist sofort gespeichert; ein Absturz verliert nichts | Nur bei „Speichern“ sichern |
| Vorlagen | Ordner `Vorlagen\<Name>\` mit `vorlage.json` (Gliederung, Deckblatt-Felder, Formatierung, Prüfregeln, Erkennungsregeln) + optional `layout.docx` | Alles als einfache Dateien: anpassen, kopieren, für neue Labors erweitern | Fest einkompilierte Vorlagen |
| Erkennungsregeln | Regeln in JSON: *wenn* Programmname / Fenstertitel / erkannter Text passt (Regex) *dann* Unterschrift-Muster mit Platzhaltern. Mitgeliefert werden nur wenige generische Beispiele. | Funktioniert für jedes Thema, du ergänzt eigene Regeln | Fest eingebaute Sonderfälle pro Tool |

## 3. Struktur des Repos

```
Protokollant.sln
src/
  Protokollant.Core/      Modelle, Projektdatei, Vorlagen, Angabe-Parser,
                          Erkennungsregeln, Abgabe-Check            net10.0
  Protokollant.Imaging/   Edit-Operationen, Rendering, Invertieren, Scan   net10.0
  Protokollant.Export/    .docx, Claude-Paket, Bildersammlung             net10.0
  Protokollant.Capture/   Aufnahme, Hotkeys, Fensterinfo, Zwischenablage,
                          PSR-Hooks, Dateiversionen                       net10.0-windows
  Protokollant.Ocr/       Windows.Media.Ocr, PDF-Rendering                net10.0-windows
  Protokollant.App/       WPF-Oberfläche (MVVM), Tray, Leiste, Editor     net10.0-windows
tests/                    xUnit je Projekt (Core/Imaging/Export auch unter Linux)
build/                    build.ps1 (Exe + Installer), setup-tools.ps1 (winget), installer.iss
templates/                mitgelieferte Standardvorlage (Quelle für Kopien)
docs/                     Plan, Bedienung, Vorlagen-Handbuch
```

Abhängigkeiten laufen nur nach unten: `App → Capture/Ocr/Export → Imaging → Core`.
Core kennt weder Windows noch Oberfläche und ist deshalb vollständig testbar.

## 4. Meilensteine (wichtigster Nutzen zuerst)

Nach jedem Meilenstein: bauen, testen, starten, kurze Vorführung, Git-Commit.

### M0 – Fundament und Lieferkette
Solution, Testprojekte, Logging (`%LOCALAPPDATA%\Protokollant\logs`), Dummy-Fenster mit Icon als
Single-File-Exe, Inno-Setup-Installer, `setup-tools.ps1` (prüft .NET SDK, Inno Setup etc. und
installiert per `winget`), CI auf Windows (Build, Tests, Installer, Smoke-Start mit Screenshot).
**Warum zuerst:** Die Auslieferung ist das größte Integrationsrisiko. Ich will sie von Tag 1 laufen sehen.

### M1 – Sammeln (der eigentliche Kern)
Projekt anlegen (Deckblatt-Daten, Standardwerte wie Name/Klasse werden gemerkt), Angabe als Text
einfügen + Angabe-Parser (erkennt nummerierte Punkte, korrigierbar), schwebende Leiste mit aktuellem
Punkt, Aufnahme- und Notiz-Buttons, Tray-Icon, frei belegbare globale Hotkeys (Bereich, Fenster,
Bildschirm, letzten Bereich wiederholen, Schnellnotiz, nächster/vorheriger Punkt),
Zuordnung mit Zeit/Fenstertitel/Programmname, Notizen mit Typ, Autosave, Per-Monitor-DPI.
**Danach kannst du:** im Labor produktiv sammeln.

### M2 – Übersicht und Paket für Claude
Dreispaltige Übersicht (Gliederung | Aufnahmen und Notizen | Details), Drag & Drop zum Umsortieren
und Verschieben, OCR im Hintergrund (blockiert die Aufnahme nie), Bildunterschrift-Vorschläge mit
Regeldatei, Software-/Geräteliste mit automatischer Dateiversion, **Claude-Paket (.zip)** und
**Bildersammlung**.
**Danach kannst du:** deinen heutigen Ablauf (sammeln → Claude schreibt das Protokoll) komplett ersetzen.

### M3 – Editor
Rote Rahmen im Protokoll-Stil, Pfeile, Text, Nummern, Zuschneiden, Unkenntlichmachen, Invertieren
(dunkle Terminals → schwarz auf weiß), Rückgängig/Wiederholen, „Klick auf Textzeile = Rahmen“.

### M4 – Word-Export (Standardvorlage)
Deckblatt, automatisches Inhaltsverzeichnis, pro Punkt Überschrift + Aufgabenstellung + Ausarbeitung +
optional Probleme und Lösungen, Abbildungsverzeichnis, nummerierte Abbildungen mit Unterschrift,
Monospace-Blöcke für Befehle, Kopf-/Fußzeile mit Trennlinien und „Seite X von Y“, sinnvolle Umbrüche
(Bild und Unterschrift bleiben zusammen). Prüfung mit dem OpenXML-Validator.

### M5 – Eigene Vorlage und Abgabe-Check
Früheres Protokoll als Layout-Vorlage importieren (siehe Entscheidungen), Vorlagen kopieren/anpassen,
Abgabe-Check mit Sprung zur Stelle (Punkt ohne Screenshot, Bild ohne Unterschrift, fehlende Version,
offenes To-do, Problem ohne Lösung, unvollständiges Deckblatt – Regeln stehen in der Vorlage).

### M6 – PSR-Modus und Zwischenablage
Automatische Aufnahme bei Klicks (pausierbar, fast gleiche Bilder werden aussortiert),
Zwischenablage mitschneiden (kopierter Text → Textblock).

### M7 – Handyfotos und Angabe per OCR
Drag & Drop-Import, Scan-Modus (Perspektive, Begradigen, weißer Hintergrund), Angabe aus Foto/PDF
per OCR übernehmen.

### M8 – Feinschliff und Abnahme
Hell/Dunkel, Einstellungen, README, **Demo-Protokoll** aus Beispieldaten, Gesamtprüfung
(Word-Validator, Seitenansicht, Verzeichnisse, Kopf-/Fußzeile).

## Fortschritt

Stand 2026-11-27. Kernlogik ist umgesetzt und getestet (49 Tests); die Windows-Oberfläche
für Sammeln, Editor und Export-Buttons fehlt noch.

| Meilenstein | Stand |
|---|---|
| M0 Fundament und Lieferkette | **fertig und auf Windows belegt** (CI: Build, Installer-Lauf, Start-Test) |
| M1 Sammeln | Logik fertig (Modell, Angabe-Parser, Autosave mit Backup). **Offen:** Leiste, Tray, Hotkeys, Aufnahme |
| M2 Übersicht und Claude-Paket | Claude-Paket, Bildersammlung, Bildunterschrift-Regeln fertig. **Offen:** OCR, 3-Spalten-Ansicht, Drag & Drop, Versions-Auslesen |
| M3 Editor | offen |
| M4 Word-Export | Export fertig (Standardvorlage, OpenXML-validiert, Layout in LibreOffice geprüft). **Offen:** Button in der App |
| M5 Eigene Vorlage und Abgabe-Check | Abgabe-Check-Logik fertig. **Offen:** eigenes .docx als Vorlage, Vorlagen-Dateien, Oberfläche |
| M6 PSR-Modus, Zwischenablage | offen (Datenmodell für Textblöcke vorhanden) |
| M7 Handyfotos, Angabe per OCR | offen |
| M8 Feinschliff, Demo | Demo-Ausgabe: `docs/demo/` (erzeugt aus Beispieldaten) |

**Belegt auf dem Windows-Runner (GitHub Actions):** Installer baut, installiert still, die App
startet in ca. 2 s, zeichnet das Fenster, Deinstallation entfernt Exe, Startmenü-Eintrag und
Registry-Eintrag.

**Bekannte Grenzen des Word-Exports:** Seitenzahlen im Inhaltsverzeichnis und Abbildungsverzeichnis
setzt Word beim Öffnen (Rückfrage zur Feldaktualisierung); dunkle Terminal-Bilder werden noch nicht
invertiert und es gibt noch keine roten Rahmen (beides kommt mit dem Editor, M3).

## 5. Was ich wo prüfen kann (ehrlich)

| Wo | Was |
|---|---|
| Hier (Linux-Container) | Bauen, Unit-Tests für Core/Imaging/Export, OpenXML-Validator, .docx → PDF → Bild zur Sichtprüfung des Layouts |
| GitHub Actions (Windows-Runner) | Vollständiger Build, WPF, Installer, App-Start mit Screenshots als Beleg |
| **Nur auf deinem PC** | Echte Hotkeys über fremden Programmen, mehrere Monitore mit verschiedener Skalierung, Windows-OCR mit deinem Sprachpaket, Aussehen in deinem Word |

Für den letzten Punkt gebe ich nach jedem Meilenstein eine kurze Checkliste.

## 6. Offene Punkte

1. GitHub-Remote: Das Repo muss auf GitHub angelegt werden (die Sitzung darf selbst keine Repos erzeugen).
2. Ein oder zwei **frühere Protokolle (.docx)** plus eine Angabe als Muster für Meilenstein 4/5.
3. Optional: PC mit der Claude-Desktop-App/Remote Control verbinden, dann kann ich `winget`-Prüfung und
   Builds direkt dort ausführen.
