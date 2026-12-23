# Fluke 8846A Data Collector – Spezifikation Version 1

Stand: 2026-12-23, Version 1.5.0

## 1. Ziel

Windows-Programm, das Messwerte des Fluke 8846A über LAN ausliest, groß anzeigt, in einstellbaren Intervallen als CSV speichert, grafisch darstellt und das Messgerät konfiguriert.

## 2. Festgelegte Entscheidungen

| Punkt | Entscheidung |
|---|---|
| Sprache / Framework | C#, WinForms, .NET 10 (LTS, Support bis November 2028), Visual Studio 2026 |
| Plot-Bibliothek | ScottPlot |
| Verbindung | Raw TCP, Port 3490, SCPI |
| Hauptfenster | Layout wie die Frontplatte des 8846A, Annäherung genügt, Tasten an Originalposition |
| Fenstergröße | Skalierbar mit festem Seitenverhältnis, Mindestgröße |
| Messwertanzeige | Große Ziffern im Stil des VFD-Displays (türkis auf schwarz), selbst gezeichnet |
| Plot | Eigenes Fenster, geöffnet über ANALYZE |
| Anzeige / Logging | Anzeige läuft schnell, Logging getrennt im eingestellten Intervall |
| Umfang Version 1 | Stufe 1 (Kern) + Stufe 2 (Konfiguration) |
| Softkeys F1–F5 | Belegung wechselt je nach Messfunktion, wie am Gerät |
| Verbindungsabbruch | Rot „Connection lost“ anstelle des Messwertes, automatisch neu verbinden, Vermerk in der CSV |
| CSV-Speicherort | Im Konfigurationsfenster einstellbar, Vorgabe `Dokumente\Flukecollector` des angemeldeten Benutzers |
| CSV-Dateiname | Datum-Uhrzeit des Logging-Starts, z. B. `20261110-135030.csv` |
| CSV-Spalten | `timestamp;value;function;remark` |
| Sprache der Oberfläche | Englisch, wie am Messgerät. Lokalisierung wird vorbereitet |
| Name / Repo | `FlukeCollector`, GitHub-Repo `Pentalon/FlukeCollector`, lokal unter `P:\DEV\SW\GITHUB\FlukeCollector`. Öffentlich seit 2026-12-23, vorher privat (siehe 2c) |

## 2a. Versionierung

- Schema: Semantic Versioning von Hand, `Hauptversion.Funktion.Korrektur`
- Die Nummer steht an genau einer Stelle: Zeile `<Version>` in `FlukeCollector.csproj`
- Die Versionsnummer steht in der Commit-Nachricht (z. B. `v0.6.0 Plot window`). Git-Tags gibt es nur für Releases (erstes Tag `V1.5.0`, siehe 2b), nicht für jede Version
- `0.x` während der Entwicklung, `1.0.0`, sobald Stufe 1 + 2 vollständig laufen. Erreicht am 2026-11-15 (Entscheidung von Joe, nachdem die Prüfpunkte am Gerät abgearbeitet waren)
- Anzeige im Fenstertitel und im Konfigurationsfenster (`AppInfo.cs` liest die Nummer aus dem Build)

| Version | Inhalt |
|---|---|
| 0.1.0 | Grundgerüst |
| 0.2.0 | Frontplatten-Layout |
| 0.3.0 | Konfigurationsfenster, Zahnrad, Power-Taste |
| 0.4.0 | Verbindung, Live-Messwert, automatisches Neuverbinden, geordnete Freigabe |
| 0.5.0 | Logging in CSV über MEMORY |
| 0.6.0 | Plot-Fenster über ANALYZE |
| 0.7.0 | Plot: CSV laden, Y-Achse ab 0 |
| 0.7.1 | Plot: Umschalter Absolute/Relative, Abstand zum Rahmen |
| 0.8.0 | Logging und Plot gemeinsam im Analyze-Fenster, MEMORY wieder frei |
| 0.8.1 | Plot: Zeitachse ohne Datum (einstellbar), `Open CSV` beim Logging gesperrt |
| 0.8.2 | Plot: Einheiten-Vorsatz statt Exponent, Tooltips an den Achsen, Hilfe-Knopf |
| 0.9.0 | Funktionstasten und RANGE schalten das Gerät, Anzeige folgt dem Bereich |
| 0.10.0 | ZERO, Diagnose-Protokoll (SCPI-Trace), Neusynchronisieren nach unbeantworteter Abfrage |
| 0.10.1 | Display zeigt die aktive Funktion, `OPEN` in Durchgang/Diode |
| 0.10.2 | Funktionswechsel während des Loggings gesperrt |
| 0.10.3 | ZERO während des Loggings gesperrt |
| 0.10.4 | Ausbleibender Messwert wird von Verbindungsabbruch unterschieden, Gerätezustand wird protokolliert |
| 0.10.5 | Ausbleibender Messwert: Neustart der Messung über neue Verbindung, `READ?`-Antwort mit mehreren Werten wird gelesen |
| 0.10.6 | CSV vermerkt eingeschaltetes ZERO |
| 0.10.7 | ZERO-Vermerk in jeder Zeile |
| 0.10.8 | Buchsenfeld: REAR/FRONT als runde Tasten mit Beschriftung darüber |
| 0.11.0 | MEAS SETUP als Softkey-Menü (RESOLUTN, TRIGGER, TEMP UNITS, dBm REF), Temperatureinheit in Anzeige und CSV |
| 0.11.1 | Anzeige folgt der gewählten Auflösung (4½, 5½ oder 6½ Stellen) |
| 0.13.0 | Liste der letzten Messwerte anstelle des Buchsenfelds, Größe einstellbar |
| 0.13.1 | Messwertliste: schmale, selbst gezeichnete Bildlaufleiste statt der von Windows |
| 0.14.0 | MEAS SETUP: Seite MORE mit BEEP ON und HIGH INPUT Z |
| 0.14.1 | Tooltip an CONTIN OHMS erklärt, warum die Taste nicht bedienbar ist |
| 0.15.0 | TRIG löst bei eingeschaltetem EXT TRIG eine Messung aus |
| 1.5.0 | Analyze-Fenster: Legende als eigenes Feld, mit der Maus verschiebbar und auf den Titel minimierbar |
| 1.4.0 | Analyze-Fenster: Messintervall je Kanal in der Legende, Schalter `Points` für Punktmarken, Hilfe als eigenes Fenster mit ausführlichem Text |
| 1.3.0 | Analyze-Fenster: Kanal leeren und Kurve aus- und einblenden per Rechtsklick auf die Farbtaste |
| 1.2.0 | Analyze-Fenster: Zeit-Offset für `CH2` bis `CH4` mit Schieber, Zahlenfeld und Knopf `0`, Offset in der Legende |
| 1.1.0 | Analyze-Fenster mit vier Kanälen `CH1` bis `CH4` in einem Diagramm, Zeitachse „Zeit seit Start“, dunkles Farbschema, Legende |
| 1.0.0 | Stufe 1 und 2 vollständig. MEAS SETUP in CONT und DIODE: F1 leer, das Gerät hat dort kein RESOLUTN |
| 0.32.0 | RESOLUTN in TEMP: LOW, MEDIUM, HIGH über die Integrationszeit, Anzeige mit 1, 2 oder 3 Nachkommastellen |
| 0.31.0 | RESOLUTN in CAP: MEDIUM und HIGH, die Anzeige der App folgt |
| 0.30.1 | MEAS SETUP in FREQ und PERIOD: F1 leer, das Gerät hat dort kein RESOLUTN |
| 0.30.0 | RESOLUTN in ACV und ACI: LOW, MEDIUM, HIGH, die Anzeige der App folgt |
| 0.29.3 | MEAS SETUP, Seite MORE: Tasten auf F3, F4, F5 wie am Gerät |
| 0.29.2 | SET DELAY startet auch bei automatischem Delay mit dem Wert, den das Gerät meldet |
| 0.29.1 | Hinweisfenster von INSTR SETUP und MEMORY: verweist auf das Beenden des Programms statt auf `Disconnect` |
| 0.29.0 | INSTR SETUP und MEMORY: Hinweisfenster statt Fernsteuerung |
| 0.28.1 | R0 und ALPHA: ein unveränderter Wert löst keinen Befehl aus |
| 0.28.0 | Softkeys von TEMP: 4WIRE, RTD 385, R0, ALPHA, 2ND MEAS |
| 0.27.1 | CAP: Anzeige mit vier Stellen wie am Gerät. CAP hat keine Softkeys |
| 0.27.0 | `UNDERLOAD`: Die App erkennt den Wert, den das Gerät ohne messbares Signal meldet (-9.9E-37) |
| 0.26.1 | PERIOD ohne 2ND MEAS: Das Gerät hat dort keine Zweitmessung |
| 0.26.0 | Softkeys von FREQ und PERIOD: Untermenü APERTURE, 2ND MEAS |
| 0.25.1 | Debug-Zeilen der Messwertliste: lange Fehlertexte laufen in die nächste Zeile weiter statt gekürzt zu werden |
| 0.25.0 | Debug: Fehlerabfrage im Konfigurationsfenster einschaltbar, Ausgabe als eigene Zeile in der Messwertliste (andere Farbe). Tooltip für gekürzte Vermerke |
| 0.24.0 | Fehleranzeige: Die App liest nach jedem Befehl den Fehlerspeicher des Geräts und zeigt abgelehnte Befehle im Display |
| 0.23.0 | Softkeys des Diodentests: 5V, 10V, 1mA, 0.1mA |
| 0.22.0 | Softkeys der Messfunktion Ω: 2W 2X4W, 4WIRE, A FLTR (D FLTR gesperrt) |
| 0.21.0 | Softkeys der Messfunktion ACI: mA, 10A, Untermenü FILTER, 2ND MEAS |
| 0.20.1 | 2ND MEAS in DCI: ACI, DCV, Leistung |
| 0.20.0 | Softkeys der Messfunktion DCI: mA, 10A, A FLTR (D FLTR und 2ND MEAS gesperrt) |
| 0.19.0 | Softkeys der Messfunktion ACV: dB, dBm, Untermenü FILTER, 2ND MEAS |
| 0.18.0 | 2ND MEAS in DCV: Zweitmessung ACV mit eigener Zeile im Display |
| 0.17.1 | D FLTR gesperrt mit Tooltip: Der Digitalfilter arbeitet im Fernbetrieb mit Einzeltrigger nicht |
| 0.17.0 | Softkeys der Messfunktion DCV: RATIO, D FLTR, A FLTR (2ND MEAS noch gesperrt) |
| 0.16.1 | Programmsymbol: gelbes FC auf dunkler Kachel |
| 0.16.0 | Samples einzeln statt im Block, Vermerk `ext trigger`, Messwertliste speichern und leeren (Rechtsklick), Neuaufbau der Verbindung mit Wiederholung |
| 0.12.0 | MEAS SETUP: EXT TRIG und # SAMPLES bedienbar. Die App folgt Triggerquelle und Sample-Zahl des Geräts, eine laufende Messung ist durch einen Befehl unterbrechbar |

## 2b. Fertig gebaute Version (Release)

Seit 2026-12-23 steht die fertig gebaute Version als Release auf GitHub (Entscheidung von Joe): `https://github.com/Pentalon/FlukeCollector/releases`. Der Ordner `PORTABLE` ist aus dem Repo entfernt. Das README bietet den Download gleich am Anfang an.

- Datei im Release: `FlukeCollector-win-x86.zip`, bei jeder Version unter demselben Namen. Der Link im README (`releases/latest/download/FlukeCollector-win-x86.zip`) zeigt dadurch immer auf die neueste Version
- Inhalt der zip: `FlukeCollector.exe`, `LICENSE.txt`, `THIRD-PARTY-NOTICES.md` und der Ordner `licenses` (siehe 2c)
- Erstes Release: Tag `V1.5.0` (großes V), Titel „Fluke Collector for the Fluke 8846A“, von Joe am 2026-12-23 in GitHub angelegt (Tags und Releases lassen sich aus der Claude-Sitzung nicht anlegen). Geprüft am 2026-12-23 nach dem Veröffentlichen: Der Link aus dem README lädt die zip von außen, Größe und Prüfsumme stimmen mit der vorbereiteten Datei überein. Die exe darin ist die von Joe am 2026-11-16 veröffentlichte (Version 1.5.0, gebaut aus Commit `61868b3`, aus der exe ausgelesen), 32 Bit, 151,2 MB. Der Quelltext ist seither unverändert, das Tag gehört auf den Stand von `main` mit den Lizenzdateien
- Veröffentlichungsprofil `FlukeCollector\Properties\PublishProfiles\FolderProfile.pubxml`: Release, `win-x86` (32 Bit, läuft auch auf 64-Bit-Windows), self-contained, single file, ReadyToRun, Zielordner `C:\FlukeCollector`
- `win-x86` ist Absicht (Joe, 2026-11-14): Die exe soll auch auf alten Werkstatt-PCs mit 32-Bit-Windows laufen. Grenze: .NET 10 wird nur unter Windows 10 und 11 unterstützt (x86, x64, Arm64). Windows 7 und 8.1 sind seit .NET 7 nicht mehr unterstützt, ob die exe dort startet, ist nicht geprüft
- Am Ziel-PC ist kein .NET und keine Installation nötig: zip entpacken, exe starten. Einstellungen und Daten liegen wie sonst unter `%AppData%\Flukecollector` und `Dokumente\Flukecollector`
- Die exe ist nicht signiert. Windows kann beim ersten Start nachfragen (SmartScreen), das README weist darauf hin
- Native Bibliotheken: Das Profil enthält seit 2026-11-14 `IncludeNativeLibrariesForSelfExtract`. Ohne diese Zeile legt Visual Studio `libSkiaSharp.dll` und `libHarfBuzzSharp.dll` neben die exe, und mit der exe allein scheitert ANALYZE (Befund an der ersten exe vom 2026-11-14, bestätigt von Joe). Entscheidung von Joe: eine einzige Datei statt DLLs in der zip
- Neues Release: in Visual Studio veröffentlichen, die exe mit `LICENSE` (als `LICENSE.txt`), `THIRD-PARTY-NOTICES.md` und dem Ordner `licenses` zu `FlukeCollector-win-x86.zip` packen, auf GitHub ein Release mit dem Tag `vX.Y.Z` anlegen und die zip anhängen. Hat sich eine Bibliothek oder die .NET-Version geändert, vorher `THIRD-PARTY-NOTICES.md` und `licenses` nachziehen
- Vorgeschichte: Vom 2026-11-14 bis 2026-12-23 lag die zip als `PORTABLE\FlukeCollector.zip` im Repo. Sechs Fassungen (1.0.0 bis 1.5.0) bleiben in der Git-Historie, das Repo ist dadurch rund 268 MB groß. Die Historie ist nicht umgeschrieben worden

## 2c. Veröffentlichung und Lizenzen

Das Repo ist seit 2026-12-23 öffentlich (von Joe in GitHub umgeschaltet, nachdem Lizenz, Hinweise und Release vorbereitet waren). GitHub zeigt als Lizenz MIT.

Entscheidungen von Joe (2026-12-23):

| Punkt | Entscheidung |
|---|---|
| Lizenz | MIT, Datei `LICENSE` |
| Rechteinhaber in der Lizenz | `Pentalon` (das GitHub-Pseudonym, kein Klarname) |
| Fertige Version | als GitHub-Release, Ordner `PORTABLE` entfernt, Download am Anfang des README |
| Bilder im README | drei Bildschirmfotos von Joe im Ordner `pics`: `pic1.jpg` Hauptfenster, `pic2.jpg` Analyze-Fenster ohne Daten, `pic3.jpg` Analyze-Fenster mit vier Kurven. Das Hauptfenster steht direkt unter der Einleitung, die beiden anderen nach dem Download |

Fremdbestandteile:

- Der Quelltext im Repo enthält keinen fremden Code. Die exe enthält die folgenden Teile in gebauter Form (Namen und Versionen aus der exe 1.5.0 ausgelesen): .NET-Laufzeit 10.0.15 und Windows Forms, ScottPlot und ScottPlot.WinForms 5.1.59, SkiaSharp 3.119.0 mit `libSkiaSharp.dll`, HarfBuzzSharp 8.3.1.1 mit `libHarfBuzzSharp.dll`, OpenTK und OpenTK.GLControl 3.1.0 (kommt über SkiaSharp.Views.WindowsForms mit, von der App nicht benutzt)
- `THIRD-PARTY-NOTICES.md` listet sie mit Version und Lizenz, der Ordner `licenses` enthält die Lizenztexte, unverändert aus den Repos der Projekte geholt (jeweils vom Tag der Version: dotnet/runtime und dotnet/winforms `v10.0.15`, ScottPlot `5.1.59`, mono/SkiaSharp `v3.119.0`, opentk `3.1`). Skia, HarfBuzz und die weiteren in die nativen Bibliotheken eingebauten Projekte deckt die Datei `External-Dependency-Info.txt` von SkiaSharp ab
- ScottPlot, SkiaSharp, HarfBuzzSharp, OpenTK und der Quelltext von .NET stehen unter MIT, Skia unter BSD 3-Clause. Diese Lizenzen verlangen, dass Urhebervermerk und Lizenztext der Weitergabe beiliegen; deshalb liegen die Dateien in der zip
- .NET-Laufzeit: Nach Microsofts Lizenzübersicht für .NET unter Windows (`license-information-windows.md` im Repo dotnet/core) steht die Laufzeit, wie sie in einer als single file veröffentlichten exe steckt, unter der Microsoft .NET Library License, nicht unter MIT. Sie erlaubt die Weitergabe als Teil der eigenen Anwendung. Bedingungen: nicht als eigenständige Weitergabe, Weitergabe nur zu Bedingungen, die den Microsoft-Teil mindestens so schützen wie diese Lizenz, Freistellung von Microsoft bei Ansprüchen aus Weitergabe oder Nutzung der eigenen Anwendung, keine Microsoft-Marken im Programmnamen, keine Unterstellung unter eine Lizenz, die Offenlegung des Quelltexts verlangt. `THIRD-PARTY-NOTICES.md` nimmt die Microsoft-Teile deshalb ausdrücklich von der MIT-Lizenz der App aus
- Das trifft jede self-contained veröffentlichte .NET-App unter Windows. Ohne mitgelieferte Laufzeit (framework-dependent) entfiele die Weitergabe der Microsoft-Teile, der Anwender müsste dann die .NET 10 Desktop Runtime selbst installieren. Nicht umgesetzt, die Entscheidung für eine einzige Datei ohne Installation steht (2b)

Marke und Haftung:

- „Fluke“ ist eine Marke der Fluke Corporation und steht im Programmnamen. README und `THIRD-PARTY-NOTICES.md` sagen, dass das Projekt unabhängig ist und der Name nur das unterstützte Gerät bezeichnet. Der Programmname ist nicht geändert worden. Eine rechtliche Prüfung hat nicht stattgefunden
- Haftung: Die MIT-Lizenz schließt Gewährleistung aus. Das README weist zusätzlich darauf hin, wichtige Ergebnisse an der Anzeige des Geräts zu prüfen
- Der Code ist großteils mit Claude entstanden. Ob maschinell erzeugter Code urheberrechtlich geschützt ist, ist rechtlich nicht geklärt; die Lizenz ist trotzdem gesetzt, schon wegen des Haftungsausschlusses

Prüfung des Repos vor der Veröffentlichung (2026-12-23, Dateien, Historie und Commit-Texte durchsucht):

- Alle 107 Commits tragen die noreply-Adresse von Pentalon
- Keine Passwörter, Schlüssel, IP-Adressen oder E-Mail-Adressen, auch nicht in gelöschten Dateien
- Diese Spezifikation nennt „Joe“, den Benutzer Pentalon und den lokalen Pfad, keinen Nachnamen. Unverändert gelassen
- 93 Commit-Texte enthalten den Link zur Claude-Sitzung und `Co-Authored-By: Claude`. Unverändert gelassen, entfernen ginge nur durch Umschreiben der Historie

## 3. Funktionsumfang Version 1

### Stufe 1 – Kern
- Verbindung herstellen/trennen (IP, Port), Statusanzeige, Geräte-ID
- Große Messwertanzeige mit Einheit, Messfunktion und Bereich, Statuszeile
- Logging: Intervall einstellbar, Start/Stopp, CSV-Datei
- Live-Plot im eigenen Fenster
- Konfigurationsfenster (Verbindung, Speicherort)
- Automatisches Neuverbinden nach Verbindungsabbruch

### Stufe 2 – Konfiguration über die Tasten
- Messfunktion: DCV, ACV, DCI, ACI, Ω (2W/4W), Durchgang/Diode, Frequenz/Periode, Kapazität, Temperatur
- Bereich: RANGE auf/ab, Autorange
- ZERO (Null-Offset), TRIG
- MEAS SETUP: NPLC, Filter, Eingangsimpedanz, Trigger-Delay
- INSTR SETUP und MEMORY: werden nicht ferngesteuert, die Tasten zeigen ein Hinweisfenster (Entscheidung vom 2026-11-14, siehe 4)
- APP SETUP: Programmeinstellungen (Verbindung, Speicherort, Geräte-Info)

### Später
- Stufe 3 – Auswertung: Min/Max/Mittelwert, Grenzwert-Alarm, CSV wieder laden
- Stufe 4 – Komfort: Geräte-Profile, Fehlerspeicher-Anzeige

Der Aufbau von Version 1 wird so angelegt, dass Stufe 3 und 4 ohne Umbau dazupassen.

## 4. Hauptfenster – Zuordnung Frontplatte zu GUI

| Gerät | GUI |
|---|---|
| VFD-Display | Großer Messwert, Einheit, Bereich, Statuszeile (z. B. D FLTR, Remote, Trigger) |
| Softkeys F1–F5 | Fünf Buttons unter dem Display, Beschriftung je nach Messfunktion |
| DCV, ACV, DCI, ACI, Ω, Durchgang/Diode, FREQ/PERIOD, Kapazität, TEMP | Tastenblock im Originalraster, aktive Funktion hervorgehoben |
| RANGE ▲/▼ | Nächster fester Bereich. Die Taste RANGE dazwischen schaltet auf Autorange |
| ZERO | Schaltet die Nullfunktion des Geräts ein/aus. Eingeschaltet ist die Taste hervorgehoben und im Display steht `ZERO` |
| TRIG | Löst bei eingeschaltetem EXT TRIG eine Messung aus (ab 0.15.0, siehe 7, Trigger und Samples). Ohne EXT TRIG zeigt die Taste 3 s lang `TRIG WORKS WITH EXT TRIG ONLY` |
| ANALYZE | Öffnet das Analyze-Fenster mit Logging (Intervall, Start/Stopp) und Plot. Die Taste ist während des Loggings hervorgehoben |
| MEMORY | Nicht ferngesteuert. Die Taste zeigt ein Hinweisfenster (ab 0.29.0, siehe unten) |
| INSTR SETUP | Nicht ferngesteuert. Die Taste zeigt ein Hinweisfenster (ab 0.29.0, siehe unten) |
| Freier Platz über der Power-Taste (am Gerät der USB-Anschluss) | Zahnrad-Symbol ohne Beschriftung (intern APP SETUP): öffnet das Konfigurationsfenster des Programms |
| Netzschalter | Runde grüne Taste mit Power-Symbol: beendet das Programm, wie das X des Fensters |
| MEAS SETUP | Öffnet das Softkey-Menü mit den Messeinstellungen des Geräts, Aufbau wie am Gerät (siehe 7, MEAS SETUP). Die Taste ist bei offenem Menü hervorgehoben |
| Buchsenfeld links | Ersetzt durch die Liste der letzten Messwerte (ab 0.13.0, siehe „Messwertliste“). Das gezeichnete Buchsenfeld (`TerminalPanel`, bis 0.12.0) ist entfernt |
| BACK | Im Softkey-Menü eine Ebene zurück, aus der ersten Ebene heraus schließt es das Menü |

Statt des Fluke-Logos ein eigener Schriftzug.

INSTR SETUP und MEMORY (ab 0.29.0, Entscheidung von Joe am 2026-11-14): Beide Tasten werden nicht ferngesteuert, der Anwender bedient diese Funktionen am Gerät. Ein Druck auf eine der beiden Tasten zeigt ein Hinweisfenster mit `OK` (`UiText.InfoMeterOnly`, Titel ist der Name der Taste): Die Funktion wird von der App nicht ferngesteuert, und für Änderungen am Gerät muss das Programm vorher beendet werden, weil die Tasten des Geräts gesperrt sind, solange es läuft. Seit 0.29.1 nennt der Text das Beenden und nicht mehr `Disconnect` im Konfigurationsfenster (Wunsch von Joe, 2026-11-14): Beenden trennt die Verbindung ebenfalls, und der Programmstart verbindet wieder. Das Fenster erscheint auch ohne Verbindung und während des Loggings. Von Joe getestet (2026-11-14, Version 0.29.1).

Grundlage der Entscheidung: Über LAN wäre nur ein Teil steuerbar (Datum/Uhrzeit, Reset, Kennung, Fehlerliste, Speichern von Messwerten). Schnittstelle, IP und Port gehen nur an der Frontplatte, die Kalibrierung fasst die App nicht an, für die Helligkeit des Displays wurde kein Befehl gefunden. Ein Menü in der App wäre gegenüber dem Gerät lückenhaft.

Programmsymbol (ab 0.16.1): die Buchstaben `FC` in Gelb auf einer dunklen, abgerundeten Kachel. Die Buchstaben sind aus einfachen Formen gezeichnet, ohne Schriftart und ohne Bezug auf ein bestehendes Logo. Datei `Resources\app.ico` mit den Größen 16 bis 256 Pixel, erzeugt von `tools\make_icon.py` (Python mit Pillow). Sie ist das Symbol der exe (`ApplicationIcon`) und eingebettet das Symbol aller Fenster (`AppIcon.cs`).

### Umsetzung (Stand 2026-11-10, läuft)

- Das Raster entsteht im Code (`MainForm.cs`), nicht im Designer. Der Designer zeigt ein leeres Fenster
- Eigene Controls im Ordner `Controls`: `DisplayPanel`, `PanelButton`, `ReadingListPanel`, `BufferedTable`, Farben in `PanelTheme`
- Seitenverhältnis der Client-Fläche 2,6:1, Maximieren ist deaktiviert
- Runde grüne Power-Taste am Platz des Netzschalters: beendet das Programm. Darüber das Zahnrad für die Programmeinstellungen. Beide ohne Text, mit Tooltip
- Durchgang/Diode und Kapazität sind als Text beschriftet (`CONT DIODE`, `CAP`)
- Öffentliche Eigenschaften eigener Controls brauchen `[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]`, sonst Build-Fehler `WFO1000`

### Messwertliste (ab 0.13.0)

Links neben dem Display, am Platz des Buchsenfelds: eine Liste der zuletzt gelesenen Messwerte, eine Zeile je Messwert mit Uhrzeit, Wert mit Einheit und Vermerk. Mit simulierten Daten getestet (`ReadingHistory`), die Zeichnung (`ReadingListPanel`) ist nur syntaxgeprüft.

- Inhalt: jeder Messwert, den die App empfängt, unabhängig vom Logging und vom Logging-Intervall, sofort beim Eintreffen. Bei mehreren Samples je Trigger eine Zeile je Sample, der erste mit dem Vermerk `ext trigger`
- Rechtsklick auf die Liste (ab 0.16.0): `Save as CSV...` speichert die Liste im Format der Logging-Dateien (Vorgabe: CSV-Ordner, Name `readings-yyyyMMdd-HHmmss.csv`), die Datei lässt sich im Analyze-Fenster öffnen. `Clear list...` leert die Liste nach Rückfrage. Die Logging-Dateien sind davon nicht berührt
- Vermerke im Wortlaut der CSV: `ext trigger`, `zero on`, `overload` und `underload` (ohne Wert), `unit F` / `unit K`, `no reading`, `connection lost`, `not connected`, `resumed`, `reconnected`. Eine Unterbrechung ergibt eine Zeile ohne Wert in Rot. Sie wird nicht mit jedem Wiederholungsversuch wiederholt (anders als in der CSV, die im Takt eine Zeile schreibt)
- Neueste Zeile unten. Die Liste folgt neuen Messwerten, solange sie am Ende steht. Nach dem Zurückblättern bleibt der Ausschnitt stehen, bis wieder ans Ende geblättert wird
- Blättern: Mausrad (drei Zeilen), Bildlaufleiste, nach einem Klick in die Liste auch Pfeiltasten, Bild auf/ab, Pos1, Ende
- Bildlaufleiste (ab 0.13.1): selbst gezeichnet, ein schmaler Balken am rechten Rand (2 % der Listenbreite, mindestens 3 Pixel) ohne sichtbare Laufbahn. Er erscheint nur, wenn die Liste mehr Zeilen hat, als sichtbar sind, und wird heller, solange die Maus über der Liste steht. Ziehen verschiebt die Liste, ein Klick neben den Balken springt an diese Stelle. Als Griffzone zählt ein breiterer Streifen am rechten Rand. Die Bildlaufleiste von Windows (0.13.0) nahm der schmalen Liste zu viel Platz
- Größe im Konfigurationsfenster einstellbar (`HistorySize`): 100 bis 10000 Zeilen, Vorgabe 500. Die ältesten Zeilen fallen heraus. Die Liste liegt nur im Speicher und beginnt bei jedem Programmstart leer
- Die Schrift richtet sich nach der Breite der Liste (32 Zeichen je Zeile: Uhrzeit 8, Wert 12, Vermerk 10). Längere Vermerke werden mit `…` gekürzt, ein Tooltip über der Zeile zeigt dann den ganzen Vermerk (ab 0.25.0). Die Einheit steht ohne `DC`/`AC`, die Funktion steht im Display
- Die Anzeige von REAR/FRONT (`ROUT:TERM?`) hat damit keinen Platz mehr im Fenster. Laut Joe (2026-11-14) schaltet am Gerät ein mechanischer Schalter zwischen Front und Rear um, und den 10-A-Anschluss gibt es nur vorne

### Softkeys

Die Belegung von F1–F5 hängt von der aktiven Messfunktion ab und wird in einer Tabelle im Code geführt (Funktion → fünf Beschriftungen mit zugehörigem SCPI-Befehl). Die Beschriftungen liest Joe bei Bedarf vom Gerät ab.

Stand der Belegung (`Menus\FunctionKeys.cs`), sichtbar, solange kein Menü offen ist:

| Funktion | F1 | F2 | F3 | F4 | F5 | Stand |
|---|---|---|---|---|---|---|
| DCV (auch bei RATIO) | `RATIO` | – | `D FLTR` | `A FLTR` | `2ND MEAS` | ab 0.17.0, nach Fotos vom 2026-11-14 |
| ACV | `dB` | `dBm` | – | `FILTER` | `2ND MEAS` | ab 0.19.0, nach Fotos vom 2026-11-14 |
| ACV, Untermenü FILTER | `3HZ SLOW` | `20HZ` | `200HZ` | – | – | ab 0.19.0 |
| DCI | `mA` | `10A` | `D FLTR` | `A FLTR` | `2ND MEAS` | ab 0.20.0, nach Foto vom 2026-11-14 |
| ACI | `mA` | `10A` | – | `FILTER` | `2ND MEAS` | ab 0.21.0, nach Fotos vom 2026-11-14 |
| ACI, Untermenü FILTER | `3HZ SLOW` | `20HZ` | `200HZ` | – | – | ab 0.21.0, wie bei ACV |
| Ω (2W und 4W) | `2W 2X4W` | `4WIRE` | `D FLTR` | `A FLTR` | – | ab 0.22.0, nach Foto vom 2026-11-14 |
| DIODE | `5V` | `10V` | – | `1mA` | `0.1mA` | ab 0.23.0, nach Foto vom 2026-11-14 |
| CONT | – | – | – | – | – | keine Softkeys am Gerät |
| FREQ | `APERTURE` | – | – | – | `2ND MEAS` | ab 0.26.0, nach Fotos vom 2026-11-14 |
| PERIOD | `APERTURE` | – | – | – | – | ab 0.26.1 |
| FREQ und PERIOD, Untermenü APERTURE | `0.01 SEC` | `0.1 SEC` | `1 SEC` | – | – | ab 0.26.0 |
| CAP | – | – | – | – | – | keine Softkeys am Gerät (Joe, Foto vom 2026-11-14) |
| TEMP (2W und 4W) | `4WIRE` | `RTD 385` | `R0` | `ALPHA` | `2ND MEAS` | ab 0.28.0, nach Fotos vom 2026-11-14 |

- Am Gerät bestätigt (Joe, 2026-11-14, Version 0.17.1): `A FLTR` lässt sich aus der App schalten. `RATIO` schaltet um, und die Anzeige der App stimmt mit der des Geräts überein. `FUNC "VOLT:DC:RAT"` wird also angenommen, obwohl das Manual die Funktion nicht nennt
- Laut Joe sind alle vier DCV-Softkeys Schalter ohne Untermenü. Am Gerät ist `D FLTR` nach dem Einschalten ein, die übrigen sind aus
- `RATIO`: `FUNC "VOLT:DC:RAT"` ein, `FUNC "VOLT:DC"` aus. Der Befehl stammt vom 34401A, das Programmers Manual des 8846A nennt für `FUNC` keine Ratio-Funktion. Ob RATIO ein ist, liest die App aus `FUNC?` (`VOLT:RAT` oder `VOLT:DC:RAT`). Lehnt das Gerät den Befehl ab, piepst es und die Taste wird nicht invers. Anzeige rechts oben `DCV RATIO`, der Wert steht ohne Einheit, CSV-Funktionsname `DCVRATIO`. Laut Users Manual liegt die Referenzspannung an den Sense-Buchsen, und `A FLTR` sollte bei RATIO aus sein
- `A FLTR` (Analogfilter): `VOLT:DC:FILT ON|OFF`, Abfrage `VOLT:DC:FILT?`. Die neuere Ausgabe des Programmers Manual nennt den Befehl ausdrücklich für den analogen DC-Spannungsfilter. Den Zustand fragt die Sitzung nach jedem Befehl ab (`Reading.AnalogFilter`). Die Taste ist nur invers, wenn das Gerät den Filter als ein meldet. Beantwortet es die Abfrage nicht, ist die Taste gedimmt
- `D FLTR` (digitaler Mittelwertfilter) ist seit 0.17.1 gedimmt, mit Tooltip. Entscheidung vom 2026-11-14 (Option 2 von drei), Grundlage sind Tests am Gerät vom selben Tag:
  - Das Gerät kennt `VOLT:FILT:DIG`, `VOLT:DC:FILT:DIG` und `FILT:DIG` (keine Fehlermeldung), meldet den Filter im Fernbetrieb aber mit `0`
  - Schon `SYST:REM` schaltet den Filter ab, `TRIG:COUN?` liefert danach `1`. War D FLTR am Gerät ein, ist er nach dem Beenden der App aus und muss am Gerät wieder eingeschaltet werden
  - `FILT:DIG ON` bleibt bei `TRIG:COUN 1` ohne Wirkung. Erst nach `TRIG:COUN INF` meldet `FILT:DIG?` eine `1`. Das passt zum Users Manual: Der Filter mittelt nur im Sofort-Trigger oder bei endloser Triggerzahl, und nur für DC-Funktionen bei Raten langsamer als 1 PLC
  - `FETC?` liefert in diesem Zustand keine Antwort (danach `-102 "Syntax error"` im Fehlerspeicher)
  - `READ?` bei `TRIG:COUN INF` startet einen Dauerlauf: Das Gerät sendet laufend Werte, mit Komma getrennt in einer endlosen Zeile
  - Verworfene Wege: immer im Dauerlauf lesen (Option 1) oder nur bei eingeschaltetem Filter (Option 3). Im Dauerlauf kann die App nichts anderes senden, jeder Befehl braucht einen Neuaufbau der Verbindung, und der Bereich bei Autorange ist nicht mehr abfragbar. Der Dauerlauf bleibt als Möglichkeit für später vermerkt
- `2ND MEAS` (ab 0.18.0): schaltet in DCV die Zweitmessung ACV ein und aus (`FUNC2 "VOLT:AC"`, `FUNC2 "NONE"`), also den Wechselanteil auf der Gleichspannung. Am Gerät schaltet die Taste der Reihe nach durch die möglichen Zweitmessungen. In DCV bietet das Gerät nur ACV an (Joe, 2026-11-15, an der Frontplatte geprüft)
  - Am Gerät getestet (PuTTY, 2026-11-14): `FUNC2?` antwortet auch im ausgeschalteten Zustand, mit `"NONe"`. Nach `FUNC2 "VOLT:AC"` liefert `FUNC2?` `"VOLT:AC"`. `READ?` gibt weiterhin nur den Hauptwert, `FETC2?` danach den Wert der Zweitmessung. Kein Fehler im Fehlerspeicher
  - Die Sitzung fragt `FUNC2?` nach jedem Befehl ab (`Reading.Secondary`), weil ein Funktionswechsel die Zweitmessung abschalten kann. Bei eingeschalteter Zweitmessung holt sie nach jedem `READ?` den zweiten Wert mit `FETC2?` (`Reading.SecondaryValue`)
  - Anzeige: eigene Zeile über dem Messwert, rechtsbündig, z. B. `2ND   18.04000 µV AC`. Der Hauptwert rückt dafür etwas nach unten. Vorsatz und Stellen richten sich nach der Größe des Wertes, weil der Bereich der Zweitmessung nicht abgefragt wird (laut Users Manual immer Autorange)
  - Messwertliste, CSV und Plot enthalten nur den Hauptwert
- ACV (ab 0.19.0). Am Gerät bestätigt (Joe, 2026-11-14): Die ACV-Softkeys funktionieren, 2ND MEAS hat dort zwei Zweitmessungen, DC und Hz, wie umgesetzt. Laut Joe öffnet nur `FILTER` ein Untermenü, alles andere sind Schalter:
  - `dB`: `CALC:FUNC DB`, dann `CALC:STAT ON`, aus mit `CALC:STAT OFF`. Bezug ist der erste Messwert nach dem Einschalten. `dBm`: `CALC:FUNC DBM`, dann `CALC:STAT ON`, Bezugswiderstand aus MEAS SETUP → dBm REF. Die Befehle stammen vom 34401A
  - dB, dBm und ZERO teilen sich das Rechenregister des Geräts, es ist immer nur eines davon ein. Die Sitzung liest den Stand nach jedem Befehl (`CALC:STAT?`, `CALC:FUNC?`, `Reading.MathFunction`)
  - Bei dB und dBm liefert das Gerät Dezibel. Anzeige mit drei Nachkommastellen und Einheit `dB` bzw. `dBm`, im Status steht zusätzlich `dB` bzw. `dBm`. In Liste und CSV trägt jede Zeile den Vermerk `db on` bzw. `dbm on`, beim Laden einer Datei bestimmt er die Einheit
  - `FILTER` öffnet die Seite `ACV > FILTER` mit `3HZ SLOW`, `20HZ`, `200HZ` (`DET:BAND 3|20|200`, Abfrage `DET:BAND?`, `Reading.AcFilter`). BACK schließt die Seite, ein Funktionswechsel ebenfalls
  - `2ND MEAS` schaltet der Reihe nach: DCV (`FUNC2 "VOLT:DC"`), Frequenz (`FUNC2 "FREQ"`), aus
- DCI (ab 0.20.0). Am Gerät bestätigt (Joe, 2026-11-14, Version 0.20.1): Die DCI-Softkeys funktionieren. Laut Joe sind alle Tasten Schalter:
  - `mA` und `10A` wählen den Stromeingang. Das Programmers Manual nennt dafür keinen Befehl, nur `ROUT:TERM?` für Front/Rear. Die App setzt deshalb einen Bereich des gewünschten Eingangs: `CURR:DC:RANG 0.4` für mA, `CURR:DC:RANG 10` für 10A, und danach wieder `CURR:DC:RANG:AUTO ON`, wenn Autorange ein war (`MeterFunctions.CurrentInputCommands`). Welche Taste invers ist, ergibt sich aus dem Bereich, den das Gerät meldet: bis 400 mA der mA-Eingang, darüber 10A. Annahme: Autorange bleibt innerhalb des gewählten Eingangs
  - `A FLTR`: `CURR:DC:FILT ON|OFF`, Abfrage `CURR:DC:FILT?`, wie bei DCV
  - `D FLTR` ist aus demselben Grund gesperrt wie bei DCV
  - `2ND MEAS` (ab 0.20.1) schaltet der Reihe nach: ACI (`FUNC2 "CURR:AC"`), DCV (`FUNC2 "VOLT:DC"`), Leistung (`FUNC2 "POW"`), aus. Die Namen hat Joe am 2026-11-14 am Gerät ausgelesen: Stufe an der Frontplatte gewählt, dann `SYST:REM` und `FUNC2?`. Das Gerät meldet `"CURR:AC"`, `"VOLT"` und `"POW"`, der Wechsel in den Fernbetrieb lässt die Zweitmessung also bestehen. `POW` steht nicht im Programmers Manual. Die App zeigt die Leistung mit der Einheit `VA`
  - Am Gerät bestätigt (Joe, 2026-11-15, Version 0.29.1): Die drei Zweitmessungen ACI, DCV und VA lassen sich aus der App schalten. Bei der Zweitmessung DCV schaltet das Gerät den Analogfilter von selbst aus, auch bei Bedienung an der Frontplatte. Die Taste `A FLTR` der App geht dann aus, weil sie den Stand vom Gerät liest. Das ist kein Fehler der App
- ACI (ab 0.21.0). Am Gerät bestätigt (Joe, 2026-11-14): Die ACI-Softkeys funktionieren. Laut Joe öffnet nur `FILTER` ein Untermenü:
  - `mA` und `10A` wie bei DCI, mit `CURR:AC:RANG 0.4` bzw. `CURR:AC:RANG 10`
  - `FILTER` öffnet die Seite `ACI > FILTER` mit denselben drei Filtern wie bei ACV (`DET:BAND`). Die Einstellung gilt am Gerät für beide Wechselgrößen gemeinsam, soweit der Befehl das erkennen lässt
  - `2ND MEAS` schaltet der Reihe nach: DCI (`FUNC2 "CURR:DC"`), Frequenz (`FUNC2 "FREQ"`), aus (Reihenfolge laut Joe: DCI / HZ)
- Ω (ab 0.22.0). Am Gerät bestätigt (Joe, 2026-11-14): Die Ω-Softkeys funktionieren. Laut Joe sind alle Tasten Schalter:
  - `2W 2X4W` wählt `FUNC "RES"`, `4WIRE` wählt `FUNC "FRES"`. Invers ist die Taste der Funktion, die das Gerät meldet. Die Taste Ω schaltet weiterhin zwischen beiden um
  - Annahme zur Zuordnung: `2W 2X4W` misst über die beiden Eingangsbuchsen, mit normalen Leitungen zweipolig, mit den 2x4-Leitungen des Geräts vierpolig. `4WIRE` nutzt die getrennten Sense-Buchsen. Der Befehlssatz kennt nur `RES` und `FRES`
  - `A FLTR`: `RES:FILT ON|OFF` bzw. `FRES:FILT ON|OFF`, je Funktion getrennt
  - `D FLTR` ist aus demselben Grund gesperrt wie bei DCV
- DIODE (ab 0.23.0), mit simuliertem Gerät getestet. Durchgang (CONT) hat am Gerät keine Softkeys:
  - Prüfspannung und Prüfstrom setzt ein gemeinsamer Befehl: `CONF:DIOD <Strom>,<Spannung>` mit `ON` = 0,1 mA bzw. 10 V und `OFF` = 1 mA bzw. 5 V. Eine Taste ändert ihre Hälfte, die andere bleibt, wie das Gerät sie gemeldet hat
  - Den Stand liest die Sitzung im Diodentest nach jedem Befehl mit `CONF?` (`Reading.DiodeVolts`, `Reading.DiodeAmps`)
  - Am Gerät getestet (PuTTY, 2026-11-14): `CONF?` liefert `"DIOD +5.000000E+00,+1.000000E-03"`, nach `CONF:DIOD ON,ON` `"DIOD +1.000000E+01,+1.000000E-04"`, am Gerät sind danach 10V und 0.1mA invers. Damit gilt die Zuordnung aus dem Abschnitt MEASure des Manuals. Der Abschnitt CONFigure nennt die Spannung umgekehrt, das ist dort falsch
  - Beim Umschalten zwischen 1mA und 0.1mA piepst das Gerät. Das ist kein Fehler: Laut Joe (2026-11-14) piepst es auch, wenn man an der Frontplatte umschaltet
  - `CONFigure` stellt am Gerät auch das Triggersystem zurück. Die Sitzung setzt deshalb nach jedem `CONF`-Befehl `TRIG:COUN 1`, `SAMP:COUN 1` und die Triggerquelle neu. Ein von Hand gesetztes Trigger-Delay kann dabei auf automatisch zurückfallen
- FREQ und PERIOD (ab 0.26.0). Am Gerät bestätigt (Joe, 2026-11-14, Version 0.26.1): Die Softkeys funktionieren. Laut Joe (2026-11-14) schaltet der erste Druck auf FREQ/PERIOD auf Hz, der zweite auf Sekunden, `APERTURE` ist ein Untermenü und in beiden Funktionen gleich. `2ND MEAS` gibt es nur in FREQ (Korrektur von Joe am selben Tag):
  - `APERTURE` öffnet die Seite `FREQ > APERTURE` bzw. `PERIOD > APERTURE` mit den Torzeiten `0.01 SEC`, `0.1 SEC`, `1 SEC`. Befehl `FREQ:APER 0.01|0.1|1` bzw. `PER:APER …`, Abfrage `FREQ:APER?` bzw. `PER:APER?` (`Reading.Aperture`). Die Befehle stammen vom 34401A. Die Torzeit ist am Gerät je Funktion getrennt abfragbar, ob sie dort gemeinsam gilt, ist offen
  - `2ND MEAS` schaltet in FREQ die Periode zu (`FUNC2 "PER"`), der zweite Druck schaltet aus
  - PERIOD hat keine Zweitmessung, F5 ist dort leer (ab 0.26.1). Am Gerät beobachtet (2026-11-14, Version 0.26.0): `FUNC2 "FREQ"` in PERIOD ergibt den Fehler `223 Function/2nd func mismatch`. 4 s danach meldete die App „Connection lost“. Die Ursache des Abbruchs ist nicht geklärt, ein Diagnose-Protokoll dazu liegt nicht vor
  - Underload (ab 0.27.0): Ohne Signal meldet das Gerät in FREQ den Wert `-9.9E-37` (von Joe am 2026-11-14 aus der gespeicherten Messwertliste abgelesen, bis 0.26.1 zeigte die App dafür `-0.000000 pHz`). Die App wertet Beträge von 9.0E-37 bis 1.0E-36 als Underload (`Reading.IsUnderload`), in jeder Funktion: Anzeige `UNDERLOAD` mit Einheit, in Messwertliste und CSV eine Zeile ohne Wert mit dem Vermerk `underload`, im Plot eine Lücke. In PERIOD meldet das Gerät ohne Signal Überlast. Am Gerät bestätigt (Joe, 2026-11-14, Version 0.27.0, Screenshot): Display `UNDERLOAD Hz`, Liste `underload`
  - Ein Wechsel zwischen FREQ und PERIOD schließt die Seite APERTURE
  - Ohne Signal zeigt das Gerät in FREQ `underload`, in PERIOD `overload` (Fotos)
  - Die Stellenzahl der App folgt in FREQ und PERIOD nicht der Torzeit (beim 34401A: 10 ms = 4½, 100 ms = 5½, 1 s = 6½ Stellen). Am Gerät geprüft (Joe, 2026-11-15, Version 0.29.3, FREQ mit Signal): Auch das Gerät ändert die Stellenzahl mit der Torzeit nicht. App und Gerät zeigen bei allen drei Torzeiten fünf Nachkommastellen, die App stimmt damit überein
- CAP (ab 0.27.1): Das Gerät zeigt Kapazität mit vier Stellen, auf dem Foto `0.229 mF` im 1-mF-Bereich. Die App lässt deshalb in CAP drei Stellen weg (`ReadingFormatter.CapacitanceDropped`), vorher zeigte sie `0.229000 mF`. Für die übrigen Bereiche ist dieselbe Stellenzahl angenommen (z. B. `47.0 µF` im 100-µF-Bereich). CSV und Plot behalten den vollen Wert. Am Gerät bestätigt (Joe, 2026-11-14, Version 0.27.1). Mit weiteren Kondensatoren geprüft (Joe, 2026-11-15, Version 0.29.3): Die Anzeige von App und Gerät ist identisch
- TEMP (ab 0.28.0). Am Gerät bestätigt (Joe, 2026-11-14, Version 0.28.1): Die Softkeys funktionieren. Laut Joe (2026-11-14) öffnen `R0` und `ALPHA` am Gerät eine Werteingabe, `2ND MEAS` zeigt Ohm, `RTD 385` setzt Alpha zurück auf 385:
  - Die Befehle stehen im Programmers Manual: `TEMP:<RTD|FRTD>:TYP PT100_385|PT100_392|CUST1` (Abfrage liefert `385` oder `CUSTOM`), `TEMP:<RTD|FRTD>:ALPH <Wert>` (0,00374 bis 0,00393), `TEMP:<RTD|FRTD>:R0 <Wert>`. Die Einstellungen gibt es je einmal für 2-Draht (`RTD`) und 4-Draht (`FRTD`), die App nimmt die der aktiven Funktion (`MeterFunctions.RtdPrefix`)
  - `4WIRE`: schaltet zwischen `FUNC "TEMP:RTD"` und `FUNC "TEMP:FRTD"`, invers bei 4-Draht. Die Taste TEMP schaltet weiterhin ebenfalls um
  - `RTD 385`: sendet `TYP PT100_385` (R0 = 100 Ω, Alpha = 0,00385055). Invers, solange das Gerät den Typ als `385` meldet (`Reading.Rtd385`)
  - `R0` und `ALPHA`: fragen den Wert in einem kleinen Fenster ab (`NumberForm`, `FunctionKeys.Entry`), vorbelegt mit dem Wert, den das Gerät meldet (`Reading.RtdR0`, `Reading.RtdAlpha`, Abfragen `R0?`, `ALPH?`). Die Eingabe am Gerät Stelle für Stelle (`<--`, `--`, `++`, `-->`, `ENTER`) ist nicht nachgebaut. Grenzen: Alpha laut Manual, R0 von 1 bis 9999,99 Ω nach dem Eingabefeld des Geräts (`0100.00`), die Grenzen des Geräts für R0 sind nicht bekannt
  - Annahme: Ein eigener Wert zählt nur beim Typ `CUST1`. Meldet das Gerät nicht schon `CUSTOM`, sendet die App vor dem Wert `TYP CUST1`. Ob das Gerät den Typ beim Setzen eines Wertes von selbst umstellt und ob `CUST1` die Werte verändert, ist am Gerät zu prüfen
  - Keine Änderung, kein Befehl (ab 0.28.1, Entscheidung von Joe am 2026-11-14): Bestätigt man das Fenster mit dem Wert, den das Gerät gemeldet hat, sendet die App nichts (`NumberEntry.CommandsFor`). Sonst ginge `RTD 385` durch das vorangestellte `TYP CUST1` aus, ohne dass sich ein Wert geändert hat. Stammt der Startwert nicht vom Gerät, sondern aus der Vorgabe, wird immer gesendet
  - Alpha hat acht Nachkommastellen wie am Gerät. `0,00385055` ist der genormte Wert des Typs PT100 385, kein Anzeigefehler, und laut Joe am Gerät in allen Stellen änderbar
  - `2ND MEAS`: der Widerstand des Fühlers. Angenommene Namen: `FUNC2 "RES"` bei 2-Draht, `FUNC2 "FRES"` bei 4-Draht
  - Die Abfrageform `R0?` ist aus dem Befehl abgeleitet. Beantwortet das Gerät eine der drei Abfragen nicht, fragt die App sie nicht mehr. `R0` und `ALPHA` bleiben bedienbar und starten dann mit den Vorgaben 100 Ω bzw. 0,00385055
- Die Softkeys sind wie Funktionstasten und ZERO während des Loggings gesperrt

Darstellung im Display (ab 0.11.0, `DisplayPanel.SetSoftkeys` mit `SoftkeyLabel`): Beschriftung ein- oder zweizeilig in der Reiterform des Geräts, die aktive Einstellung invers (heller Block, dunkle Schrift), nicht bedienbare Tasten gedimmt. Bei offenem Menü steht links oben der Menüpfad statt des Status, z. B. `MEAS > TRIGGER`.

## 5. Konfigurationsfenster

Geöffnet über das Zahnrad-Symbol (Fenstertitel „Application Setup“). INSTR SETUP bleibt den Geräteeinstellungen vorbehalten.

- Verbindung: IP-Adresse und Port, beide einstellbar. Vorgaben sind die Werkswerte des Herstellers: IP `169.254.1.1`, Port `3490`
- Speicherort der CSV-Dateien mit Ordnerauswahl. Vorgabe: `Dokumente\Flukecollector` des angemeldeten Benutzers (`Environment.SpecialFolder.MyDocuments`). Der Ordner wird bei Bedarf angelegt
- Geräte-Info (Antwort auf `*IDN?`)
- Größe der Messwertliste im Hauptfenster (`HistorySize`, 100 bis 10000, Vorgabe 500)
- Debug (`Debug`, ab 0.25.0): Fehlerabfrage nach jedem Befehl, Ausgabe in der Messwertliste

Die Einstellungen werden pro Benutzer gespeichert: `%AppData%\Flukecollector\settings.json`.

Umsetzung: `Settings\AppSettings.cs` (Felder `Host`, `Port`, `DataFolder`) und `SettingsForm.cs`. Statt einer IP ist auch ein Hostname zulässig. Eine fehlende Datei ergibt die Vorgaben, ungültige Werte in der Datei werden durch die Vorgaben ersetzt, eine unlesbare Datei ergibt die Vorgaben mit Hinweis im Display. Der Datenordner wird erst beim Logging-Start angelegt.

## 6. Plot-Fenster

- Frei skalierbar, unabhängig vom Hauptfenster (zweiter Monitor, Vollbild)
- Zeigt die geloggten Punkte, also den Inhalt der CSV
- Zeilen ohne Messwert (Verbindungsabbruch) erscheinen als Lücke in der Kurve
- Zoom und Verschieben mit der Maus, Auto-Scroll für Live-Daten
- Cursor mit Wert- und Zeitanzeige
- Export als PNG

Umsetzung (`PlotForm.cs`, ScottPlot.WinForms 5.1.59 als NuGet-Paket):

- Eigenständiges Fenster ohne Besitzer (Titel „Analyze“), ANALYZE öffnet es oder holt es nach vorne
- Obere Leiste für das Logging, darunter die Leiste für die Darstellung
- `Start` zeigt immer das neue Logging, auch wenn gerade eine geladene Datei zu sehen war
- Datenquelle sind die Zeilen der aktuellen CSV, die der Logger zusätzlich im Speicher hält. Das Fenster holt alle 0,5 s die neuen Zeilen ab. Ein neuer Logging-Start leert den Plot
- Y-Achse beschriftet mit Funktion und Grundeinheit, z. B. `DCV [V]`. Zeitachse bis 1.0.0 mit Datum/Uhrzeit, ab 1.1.0 „Zeit seit Start“ (siehe 6a)
- Zeilen ohne Messwert unterbrechen die Linie
- `Follow new data`: passt die Ansicht laufend an alle Daten an. Schieben oder Zoomen von Hand schaltet es aus, `Fit all` wieder ein
- Cursor: Fadenkreuz rastet auf den zeitlich nächsten Messpunkt ein, darunter stehen Zeit, Wert, Funktion und Vermerk (ab 1.1.0 für den gewählten Kanal, siehe 6a)
- `Save PNG...` speichert die aktuelle Ansicht, Vorgabe ist der Datenordner mit dem Namen der CSV
- Mausbedienung von ScottPlot: Ziehen links = Schieben, Mausrad = Zoom, Ziehen rechts = Zoom
- Achsen getrennt zoomen (in ScottPlot eingebaut): Mausrad über einer Achse zoomt nur diese Achse, Shift + Mausrad nur Y, Ctrl + Mausrad nur die Zeitachse. Der Hinweis steht in der Fußzeile des Fensters
- Bis 1.0.0: Zeitachse mit Uhrzeit, `Date on time axis` schaltete das Datum zu, `Open CSV...` war während des Loggings gesperrt. Seit 1.1.0 ersetzt durch 6a
- Keine Exponentialschreibweise: Die Y-Achse wird mit dem passenden Vorsatz beschriftet (z. B. `DCV [µV]` mit Werten 2,5 / 3 / 3,5), der Vorsatz richtet sich nach dem sichtbaren Bereich und wechselt beim Zoomen mit. Die Messwertanzeige unter dem Plot zeigt z. B. `3,02 µV`. In der CSV bleiben die Werte in der Grundeinheit
- Tooltip über der Y-Achse bzw. Zeitachse weist auf das Zoomen nur dieser Achse hin. Knopf `?` erklärt alle Mausfunktionen (ab 1.4.0 eigenes Hilfefenster, siehe 6a)

- `Open CSV...` lädt eine gespeicherte CSV zur Auswertung (`Logging\CsvReader.cs`). Das laufende Logging ist davon nicht betroffen. Bis 1.0.0 ersetzte die Datei die Ansicht, `Live` schaltete zurück, und der Titel zeigte Dateiname und Modus. Seit 1.1.0 lädt `Open CSV...` in den gewählten Kanal (siehe 6a). Nicht lesbare Zeilen werden übersprungen und gezählt. Auch die Dateien des Python-Prototyps (drei Spalten) werden gelesen
- Y-Achse umschaltbar zwischen `Absolute` und `Relative`. Absolute: Die Achse beginnt bei 0, die Messwerte stehen im Verhältnis zu Null. Über den Daten bleiben 10 % Abstand, damit die Linie nicht auf dem Rahmen liegt, an der Null-Seite 5 %. Relative: Die Achse zeigt nur den Wertebereich der Daten, kleinste Änderungen werden sichtbar. Die Wahl wird gespeichert (`PlotYFromZero`). Nicht zu verwechseln mit der Relativmessung des Geräts (Taste ZERO), die einen Bezugswert vom Messwert abzieht

Der Plot-Code ist gegen den Quelltext von ScottPlot geprüft, aber nicht kompiliert worden.

### 6a. Kanäle (ab 1.1.0)

Konzept, mit Joe am 2026-11-16 Punkt für Punkt vereinbart. Ziel: bis zu vier Verläufe derselben Messgröße übereinanderlegen, das laufende Logging gegen frühere Aufzeichnungen.

| Bereich | Vereinbart | Stand |
|---|---|---|
| Kanäle | vier Kanäle `CH1` bis `CH4` als Kurven in einem Diagramm mit gemeinsamer Y-Achse. Farbtasten in der Leiste wählen den Kanal | 1.1.0 |
| `CH1` | Kanal des Loggings. Eine CSV ist dort nur ladbar, solange nicht geloggt wird, START schaltet zurück auf das Logging. Der Knopf `Live` entfällt | 1.1.0 |
| `CH2` bis `CH4` | `Open CSV...` lädt in den gewählten Kanal, auch während des Loggings | 1.1.0 |
| Andere Messgröße | Das Laden wird mit Meldung abgelehnt, wenn Funktion oder Einheit nicht zu den übrigen Kanälen passen | 1.1.0 |
| Zeitachse | nur „Zeit seit Start“: Jede Kurve beginnt bei 0. Die Uhrzeit-Achse und `Date on time axis` entfallen | 1.1.0 |
| Offset | für `CH2` bis `CH4`: ein Schieber plus Zahlenfeld in Sekunden für den gewählten Kanal, Bereich ± Dauer der längsten Aufzeichnung, Knopf `0` zum Zurücksetzen. Bei `CH1` gesperrt | 1.2.0 |
| Cursor | rastet auf den gewählten Kanal, zeigt Kanal, Zeit auf der Achse, echte Uhrzeit des Messpunkts, Wert, Funktion und Vermerk | 1.1.0 |
| Leeren, Ausblenden | Rechtsklick auf die Farbtaste: `Clear`, `Hide/Show` | 1.3.0 |
| Legende | Farbe, Kanal und Dateiname, bei laufendem Logging `(live)`, später auch der Offset. Sie steht auch im PNG. Bis 1.4.0 fest links oben, von ScottPlot gezeichnet | 1.1.0, Offset ab 1.2.0 |
| Unterschiedliche Messintervalle | Kein Umrechnen und kein Sperren, die Kurven liegen über die Zeitstempel zeitrichtig. Das Intervall jedes Kanals steht in der Legende, Punktmarken sind für alle Kurven schaltbar (Joe, 2026-11-16) | 1.4.0 |
| Legende verschieben | Die Legende soll im Fenster verschiebbar und minimierbar sein (Joe, 2026-11-16) | 1.5.0 |
| Hilfe | Der erweiterte Funktionsumfang und der Umgang mit unterschiedlichen Messintervallen stehen ausführlich im Hilfetext (Joe, 2026-11-16) | 1.4.0 |
| Farbschema | Diagramm dunkelgrau, mit Schalter `Dark` umschaltbar, Vorgabe dunkel, Wahl gespeichert (`PlotDark`). Die Leisten bleiben in Windows-Darstellung | 1.1.0 |
| Farben | hell: Schwarz, Rot, dunkles Grün, Blau. Dunkel: Weiß, Hellrot, Hellgrün, Hellblau | 1.1.0 |
| PNG | wie angezeigt | 1.1.0 |

Umsetzung in 1.1.0:

- Daten je Kanal in `Plotting\PlotChannel.cs` (ohne Bezug zur Zeichenbibliothek): Abschnitte zwischen Lücken, Zeit in Sekunden seit der ersten Zeile der Datei, Wertebereich, Funktion und Einheit, Suche des nächsten Punkts. Die Zeichnung macht `PlotForm`
- Zeitachse (`Plotting\PlotTime.cs`): Es bleibt die Datumsachse von ScottPlot, weil sie sinnvolle Schritte wählt (Sekunden, Minuten, Stunden). Nullpunkt ist ein fester Tag (2000-01-01, Mitternacht), die Beschriftung wird als verstrichene Zeit geschrieben: `0:00:05`, `1:23:45`, ab einem Tag `1d 02:00:00`, bei kurzem Ausschnitt mit Hundertstelsekunden. Achsentitel `Time since start`
- Der Nullpunkt eines Kanals ist die erste Zeile der Datei, auch wenn sie keinen Messwert trägt
- Farbtasten: `CH1` bis `CH4` in der Farbe ihrer Kurve, die gewählte mit dickem Rahmen und fetter Schrift. Tooltip: was der Kanal enthält
- Y-Achse: Funktion und Einheit vom ersten Kanal mit Daten, `Absolute/Relative` und Vorsatz gelten für alle Kurven gemeinsam
- Titel des Diagramms: leer. Ohne Daten steht dort der Hinweis `No data - press Start to log, or choose a channel and open a CSV file`. Misst das Logging eine andere Größe als die geladenen Kanäle, steht dort eine Warnung, z. B. `CH1 measures ACV [V], the loaded channels hold DCV [V]`. Dieser Fall ist nicht gesperrt, weil das Logging Vorrang hat
- Nach dem Laden steht in der Zeile unter dem Diagramm z. B. `CH2: 20261114-120000.csv loaded`, mit der Zahl übersprungener Zeilen
- Geladene Kanäle bleiben, solange das Analyze-Fenster offen ist. Sie werden nicht gespeichert
- Einstellung `PlotShowDate` entfällt, neu ist `PlotDark` (Vorgabe ein)

Am Bildschirm bestätigt (Joe, 2026-11-16, Version 1.1.0): Farbtasten, Logging in `CH1`, Laden in `CH2`, Ablehnung bei anderer Messgröße, Farbschema und Cursor funktionieren.

Legende verschieben und minimieren (ab 1.5.0, am Bildschirm bestätigt von Joe am 2026-11-16):

- Die Legende am Bildschirm ist nicht mehr die von ScottPlot gezeichnete, sondern ein eigenes Feld (`Controls\PlotLegend.cs`) über dem Diagramm: Titelzeile `Legend` mit Dreieck, darunter je Kanal ein Farbstrich und der Text wie bisher. Die Legende von ScottPlot lässt sich nur an neun feste Plätze setzen, und Ziehen mit der Maus im Diagramm gehört dort dem Verschieben und Zoomen
- Das Feld ist ein Kind des Plot-Steuerelements und liegt vor dessen Zeichenfläche. Es passt seine Größe selbst an Titel und Zeilen an
- Verschieben: Ziehen mit der linken Maustaste, überall auf dem Feld. Es bleibt ganz innerhalb des Plot-Bereichs
- Minimieren: Klick auf den Titel klappt das Feld auf die Titelzeile zusammen (Dreieck zeigt nach rechts), ein weiterer Klick öffnet es. Eine Mausbewegung unterhalb der Ziehschwelle von Windows zählt als Klick. Die linke obere Ecke bleibt dabei stehen, soweit das Feld hineinpasst
- Lage und Zustand werden gespeichert: `PlotLegendX`, `PlotLegendY` als Anteil (0 bis 1) des freien Raums im Plot von links und von oben, `PlotLegendCollapsed`. Durch den Anteil behält die Legende ihre Lage relativ zum Plot, wenn sich die Fenstergröße ändert; eine Legende am rechten Rand bleibt am rechten Rand, auch wenn ihr Text länger wird
- Vorgabe (`PlotLegendX` negativ): Solange die Legende nie verschoben wurde, sitzt sie in der linken oberen Ecke der Diagrammfläche und folgt ihr, wenn die Achsenbeschriftung breiter wird
- Ohne Daten ist die Legende unsichtbar. Farben folgen `Dark`
- PNG (`Save PNG...`): Das Feld ist nicht Teil der Zeichnung. Für das Bild wird die Legende von ScottPlot mit denselben Zeilen eingeschaltet und danach wieder ausgeschaltet. Sie steht im Bild immer vollständig, auch wenn das Feld minimiert ist, und zwar an dem der neun Plätze (Ecke, Kante, Mitte), in dessen Drittel der Diagrammfläche die Mitte des Felds liegt
- Einschränkung: Ein Bild aus dem Rechtsklick-Menü von ScottPlot (copy, save) enthält keine Legende mehr. Der Hilfetext weist darauf hin
- Hilfetext: Abschnitt Legend erweitert
- Geprüft: Texte und Umrechnung Lage zu Anteil im Testprogramm. `PlotForm` und `PlotLegend` typgeprüft wie unten beschrieben; die Deklarationen von WinForms für das Zeichnen und die Maus sind dabei aus dem Gedächtnis nachgebildet.

Unterschiedliche Messintervalle, Punktmarken und Hilfe (ab 1.4.0, am Bildschirm bestätigt von Joe am 2026-11-16):

- Ausgangslage: Jeder Messpunkt wird an seinem Zeitstempel gezeichnet (Sekunden seit der ersten Zeile des Kanals), nicht an seiner laufenden Nummer. Aufzeichnungen mit 1 s und mit 10 s Intervall decken daher dieselbe Strecke der Zeitachse ab, die zweite hat nur weniger Punkte. Die Werte werden nicht umgerechnet oder interpoliert
- Was dabei nicht vergleichbar ist: die Zeitauflösung (ein kurzes Ereignis fehlt bei grobem Intervall oder ist ein einzelner Punkt), und die Gerade zwischen zwei Punkten zeigt Werte, die nicht gemessen wurden. Bereich, Auflösung und Filter des Geräts stehen nicht in der CSV und sind beim Laden nicht prüfbar
- Legende: Hinter dem Dateinamen steht das Intervall des Kanals, z. B. `CH2  ref.csv  every 2 s  (+12.5 s)`. Reihenfolge: Kanal, Datei, Intervall, `(live)`, Offset
- Das Intervall ist der Median der Abstände aufeinanderfolgender Messwerte (`PlotChannel.Interval`), damit einzelne Lücken oder verspätete Werte es nicht verändern. Unter zwei Messwerten gibt es keines, der Eintrag entfällt. Beim laufenden Logging wird es nicht bei jedem Wert neu berechnet, sondern ab 200 Werten erst wieder, wenn ein Zwanzigstel dazugekommen ist
- Schreibweise (`PlotTime.FormatInterval`): auf Hundertstelsekunden gerundet, `0.25 s`, `2 s`, `90 s`. Minuten und Stunden nur, wenn sie ganzzahlig aufgehen: `5 min`, `1 h`
- Die Schrittweite der Pfeiltasten im Offset-Feld (`PlotChannel.Step`) ist jetzt dieses Intervall, vorher der Abstand der ersten beiden Messwerte
- Schalter `Points` in der Leiste: markiert jeden Messwert mit einem Punkt, auf allen Kurven. Aus: nur Linien. Die Wahl wird gespeichert (`PlotPoints`, Vorgabe aus). Ein Messwert, der allein zwischen zwei Lücken steht, wird immer markiert, weil er sonst nicht zu sehen wäre. Bis 1.3.0 gab es die Punkte automatisch bei Abschnitten bis 500 Messwerten
- Verworfen: Hinweis im Titel bei abweichenden Intervallen, Umrechnen auf ein gemeinsames Raster, Ablehnen beim Laden. Zeitlich stimmen die Kurven
- Hilfe: Der Knopf `?` öffnet ein eigenes Fenster (`PlotHelpForm.cs`) statt eines Meldungsfensters, weil der Text dafür zu lang ist. Text zum Scrollen und Kopieren, nicht modal, bleibt also neben dem Diagramm offen; Esc oder `Close` schließt es. Abschnitte: Channels, Time axis, Offset, Recordings with different intervals, Points, Clear/Hide/Show, Legend, Cursor, Logging, View, Mouse
- Geprüft: Intervall (mit Lücke, mit Streuung der Zeitstempel, bei laufendem Zuwachs, nach dem Leeren), Schreibweise und Texte im Testprogramm. `PlotForm` und `PlotHelpForm` typgeprüft wie unten beschrieben

Leeren und Ausblenden (ab 1.3.0, am Bildschirm bestätigt von Joe am 2026-11-16):

- Rechtsklick auf eine Farbtaste öffnet ein Menü mit `Clear` und `Hide` bzw. `Show`. Es wirkt auf den Kanal dieser Taste, auch wenn ein anderer gewählt ist
- `Clear` leert den Kanal und nimmt die Kurve aus dem Diagramm, Offset zurück auf 0. Bei `CH1` ist `Clear` gesperrt, solange das Logging läuft. Nach dem Leeren bleibt `CH1` leer bis zum nächsten START oder bis eine CSV geladen wird
- `Hide` blendet die Kurve aus, die Daten bleiben. Eine ausgeblendete Kurve zählt nicht für die Skalierung, steht nicht in der Legende und nicht im PNG, und der Cursor liest sie nicht. Ihre Taste ist grau mit der Schrift in der Kanalfarbe, der Tooltip nennt `hidden`
- Eine neu geladene Datei macht den Kanal wieder sichtbar
- Geprüft: Datenmodell im Testprogramm, das Fenster typgeprüft wie unten beschrieben

Offset (ab 1.2.0, am Bildschirm bestätigt von Joe am 2026-11-16):

- Eigene Leiste zwischen Werkzeugleiste und Diagramm: `Offset CHn:`, Schieber, Zahlenfeld in Sekunden, Knopf `0`. Sie gilt für den gewählten Kanal, bei `CH1` ist sie gesperrt
- Positiver Offset schiebt die Kurve nach rechts. Mit negativem Offset beginnt sie links von 0, die Achse zeigt dann negative Zeiten (`-0:00:10`)
- Der Schieber hat 1000 Stufen je Richtung, verteilt auf den Bereich. Der Bereich ist die Dauer der längsten Aufzeichnung im Diagramm, auf ganze Sekunden aufgerundet, mindestens 1 s und nie kleiner als der Offset, den der Kanal schon hat. Bei langen Aufzeichnungen ist eine Stufe entsprechend grob (2 h: 7,2 s)
- Das Zahlenfeld stellt genau ein, mit zwei Nachkommastellen. Die Pfeiltasten gehen in der Schrittweite der Aufzeichnung (`PlotChannel.Step`): bis 1.3.0 der Abstand der ersten beiden Messwerte des Kanals, ab 1.4.0 sein Intervall
- Die Legende nennt den Offset, z. B. `CH2  ref.csv  (+12.5 s)`. Der Cursor zeigt die Zeit auf der Achse mit Offset und daneben die echte Uhrzeit des Messpunkts
- Ein neu geladener Kanal beginnt mit Offset 0 (`PlotChannel.Clear`). Offsets werden nicht gespeichert
- Verworfen: die Kurve mit der Maus im Diagramm ziehen. Das kollidiert mit dem Verschieben und Zoomen von ScottPlot
- Geprüft: Datenmodell, Legendentext und Zuordnung Schieber zu Offset im Testprogramm, das Fenster typgeprüft wie unten beschrieben

Geprüft: Datenmodell, Zeitformat, Laden von CSV-Dateien und Ablehnung bei anderer Messgröße laufen in einem Testprogramm. `PlotForm` (ab 1.4.0 auch `PlotHelpForm`, ab 1.5.0 auch `PlotLegend`) ist gegen nachgebildete Deklarationen von WinForms und ScottPlot 5.1.59 typgeprüft (Signaturen aus dem Quelltext), aber nicht gegen die echten Bibliotheken kompiliert und nicht ausgeführt. Am Bildschirm bestätigt von Joe am 2026-11-16 (Versionen 1.1.0 bis 1.5.0).

Für Stufe 3 vorgesehen: zwei Marker für Differenzmessung, Min/Max/Mittelwert des sichtbaren Ausschnitts, Grenzwertlinien.

## 7. Interner Aufbau

- **Abfrage-Schleife (polling loop)** im Hintergrund besitzt als einzige die Socket-Verbindung und holt laufend Messwerte. Rate ergibt sich aus der NPLC-Einstellung, nach oben begrenzt auf etwa 4 Werte/s.
- **Anzeige** zeigt jeden abgeholten Wert.
- **Logger** übernimmt im eingestellten Intervall den aktuellen Wert mit Zeitstempel in die CSV.
- **Befehlswarteschlange (command queue)**: Tastenbefehle werden in die Schleife eingereiht, damit sich Abfrage und Konfiguration auf dem Socket nicht überschneiden.
- Ist das Intervall kürzer als die Messzeit, gilt die Messzeit als Untergrenze. Die App zeigt das tatsächlich erreichte Intervall an.

### Verbinden und Trennen

- Das Programm verbindet automatisch beim Start mit der eingestellten Adresse
- Im Konfigurationsfenster gibt es zusätzlich `Connect` bzw. `Disconnect`. Damit lässt sich das Gerät freigeben, ohne das Programm zu beenden. Beide speichern die Eingaben wie OK
- Ändert sich die Adresse bei bestehender Verbindung, verbindet das Programm neu
- Beim Beenden (X oder Power-Taste) und bei `Disconnect` wird das Gerät geordnet freigegeben: laufende Messung abwarten (höchstens 6 s, seit 0.11.0 wegen der Messzeit bei 100 PLC, vorher 4 s), `SYST:LOC` senden, mit `*IDN?` auf die Bestätigung warten, erst dann den Socket schließen. Grund: Am Gerät blieben die Tasten gesperrt, als der Socket direkt nach `SYST:LOC` geschlossen wurde (Test 2026-11-10)

Umsetzung im Ordner `Device`: `ScpiClient` (TCP, Zeilenprotokoll, Timeouts), `MeterSession` (Hintergrundschleife, Zustände, Befehlswarteschlange, Neuverbinden), `ReadingFormatter` (Anzeigeformat). Mit einem simulierten Gerät getestet: Start ohne Gerät, Verbindungsaufbau, Abbruch, Wiederverbindung, `SYST:LOC` beim Beenden.

Anzeige:

| Zustand | Display |
|---|---|
| Erster Verbindungsversuch | `-.------`, Status `CONNECTING` |
| Verbunden | Messwert mit Einheit, Status `REMOTE`, Funktionstaste laut `FUNC?` hervorgehoben |
| Gerät noch nie erreicht | Rot „No connection“, Status `RETRYING` |
| Verbindung abgebrochen | Rot „Connection lost“, Status `RETRYING` |
| Manuell getrennt | `-.------`, Status `NOT CONNECTED` |
| Überlast (Gerät meldet 9.9E+37) | `OVERLOAD` |
| Kein messbares Signal (Gerät meldet -9.9E-37, ab 0.27.0) | `UNDERLOAD` |

Zeiten: Verbindungsaufbau 3 s Timeout, neuer Versuch alle 3 s, Antwort auf `READ?` 10 s Timeout. Ein gezogenes LAN-Kabel wird deshalb erst nach bis zu 10 s erkannt.

### Funktionstasten und Bereich (ab 0.9.0)

Umsetzung in `Device\MeterFunctions.cs`, mit simuliertem Gerät getestet, am echten Gerät noch zu prüfen.

- Funktionstasten senden `FUNC "<Name>"` (ändert nur die Funktion, übrige Einstellungen bleiben). Namen: `VOLT:DC`, `VOLT:AC`, `CURR:DC`, `CURR:AC`, `RES`, `FRES`, `CONT`, `DIOD`, `FREQ`, `PER`, `CAP`, `TEMP:RTD`, `TEMP:FRTD`
- Tasten mit zwei Funktionen schalten beim zweiten Druck weiter: Ω → 2-Draht / 4-Draht, CONT DIODE → Durchgang / Diode, FREQ PERIOD → Frequenz / Periode, TEMP → RTD 2-Draht / 4-Draht
- Die hervorgehobene Taste folgt der Rückmeldung des Geräts (`FUNC?`), nicht dem Tastendruck
- RANGE ▲/▼ wählt den nächsten festen Bereich (`<Funktion>:RANG <Wert>`), RANGE schaltet auf Autorange (`<Funktion>:RANG:AUTO ON`). Bereiche gibt es für DCV, ACV, DCI, ACI, Ω 2W/4W und CAP
- Bereichstabellen (aus dem Datenblatt, am Gerät zu prüfen): Spannung 100 mV bis 1000 V, Strom 100 µA / 1 mA / 10 mA / 100 mA / 400 mA / 1 A / 3 A / 10 A, Widerstand 10 Ω bis 1 GΩ, Kapazität 1 nF bis 100 mF
- Die App fragt Bereich und Autorange-Zustand ab (`:RANG?`, `:RANG:AUTO?`), nach jedem Befehl und bei Autorange einmal pro Sekunde. Beantwortet das Gerät die Abfrage für eine Funktion nicht, wird sie für diese Funktion nicht wiederholt
- Display rechts oben: Funktion und Bereich, z. B. `DCV   AUTO 10 V`, `Ω 4W   MAN 10 kΩ`, `DIODE`, `CONT`, `PERIOD`. Damit sind auch die Funktionen unterscheidbar, die sich eine Taste teilen. Das Gerät zeigt für Diode und Durchgang Symbole, die App Text
- In Durchgang und Diode zeigt die App bei offenem Kreis `OPEN` statt `OVERLOAD`. Die Einheit im Diodentest ist `V`
- Vorsatz und Nachkommastellen des Messwertes richten sich nach dem Bereich wie am Gerät (10-V-Bereich: `5.00325 V DC`, 100-mV-Bereich: `xx.xxxx mV DC`). Ohne bekannten Bereich (Frequenz, Periode) richtet sich der Vorsatz nach der Größe des Messwertes

### ZERO (ab 0.10.0)

- ZERO ein: `CALC:FUNC NULL`, dann `CALC:STAT ON`. Das Gerät nimmt den nächsten Messwert als Bezug und liefert danach relative Werte. ZERO aus: `CALC:STAT OFF`
- Den Zustand fragt die App nach jedem Befehl ab (`CALC:STAT?`, `CALC:FUNC?`), weil ein Funktionswechsel die Nullfunktion ausschalten kann
- Bei eingeschaltetem ZERO stehen relative Werte in Anzeige, CSV und Plot. Die CSV vermerkt das in jeder Zeile mit `zero on` in der Spalte `remark`, damit es in großen Dateien nicht übersehen wird. Zeilen ohne Messwert übernehmen den Zustand des letzten Messwertes, andere Vermerke stehen davor (z. B. `no reading, zero on`)
- ZERO lässt sich während des Loggings nicht umschalten

### MEAS SETUP (ab 0.11.0)

Softkey-Menü in `Menus\MeasSetupMenu.cs`, Aufbau nach Fotos des Geräts vom 2026-11-13 (aufgenommen in DCV). Mit simuliertem Gerät getestet, die Befehle sind am echten Gerät noch zu prüfen.

| Softkey (erste Ebene) | Untermenü | Befehl | Stand |
|---|---|---|---|
| F1 `RESOLUTN #DIG PLC` | `4 DIGIT .02 PLC`, `5 DIGIT .2 PLC`, `5 DIGIT 1 PLC`, `6 DIGIT 10 PLC`, `6 DIGIT 100 PLC` | `<Funktion>:NPLC <Wert>`, Abfrage `<Funktion>:NPLC?` | Für DCV, DCI, Ω 2W und Ω 4W. In ACV und ACI stehen stattdessen `LOW`, `MEDIUM`, `HIGH` auf F1, F3, F5 (ab 0.30.0), in CAP `MEDIUM` und `HIGH` auf F3 und F5 (ab 0.31.0), siehe unten. In TEMP `LOW`, `MEDIUM`, `HIGH` auf F1, F2, F3 (ab 0.32.0). In FREQ, PERIOD, CONT und DIODE ist F1 leer |
| F2 `TRIGGER` | `EXT TRIG`, `# SAMPLES`, –, `AUTO DELAY`, `SET DELAY` | `TRIG:DEL:AUTO ON`, `TRIG:DEL <s>`, Abfragen `TRIG:DEL:AUTO?`, `TRIG:DEL?`. Triggerquelle und Sample-Zahl führt seit 0.16.0 die App | `EXT TRIG` ist ein eigener Schalter neben der Wahl AUTO DELAY / SET DELAY (so am Gerät, Auskunft 2026-11-13). `# SAMPLES` und `SET DELAY` fragen den Wert in einem kleinen Fenster ab (`NumberForm`) |
| F3 `TEMP UNITS` | `C`, `F`, `K` | `UNIT:TEMP C\|F\|K`, Abfrage `UNIT:TEMP?` | Befehl aus dem Programmers Manual |
| F4 `dBm REF` | Liste der Bezugswiderstände, drei sichtbar auf F2–F4, F1 und F5 blättern | `CALC:DBM:REF <Ohm>`, Abfrage `CALC:DBM:REF?` | Befehl steht im Programmers Manual, Werteliste (2 bis 8000 Ω) vom 34401A übernommen. Am Gerät bestätigt (2026-11-13). Ohne sichtbare Wirkung in der App, solange sie keine dBm-Anzeige hat |
| F5 `MORE` (ab 0.14.0) | –, –, `BEEP ON`, `CONTIN OHMS`, `HIGH INPUT Z` auf F3, F4, F5 (Positionen laut Joe, 2026-11-15, ab 0.29.3; bis 0.29.2 lagen sie auf F1 bis F3) | `SYST:BEEP:STAT ON\|OFF`, `VOLT:IMP:AUTO ON\|OFF`, Abfragen mit `?` | Beide Schalter sind invers, solange sie eingeschaltet sind. `CONTIN OHMS` ist gedimmt: Das Programmers Manual nennt keinen Befehl für die Durchgangsschwelle (am Gerät 1, 10, 100, 1000 Ω). Ein Tooltip über der Beschriftung im Display und über der Taste F4 sagt das (ab 0.14.1, `SoftkeyLabel.Tip`) |

- Die aktive Einstellung wird nie angenommen: Beim Öffnen eines Untermenüs und nach jedem Tastendruck fragt die App das Gerät und zeigt, was es antwortet
- Beantwortet das Gerät eine Abfrage nicht (Befehl in dieser Form unbekannt), sind die Tasten des Untermenüs gedimmt und im Display steht 3 s lang `NOT ANSWERED BY THE METER`. Die Verbindung bleibt bestehen (Neusynchronisieren wie bei der Bereichsabfrage). So zeigt der erste Lauf am Gerät, welche Befehle stimmen
- Abfragen der Menüs laufen über `MeterSession.QueryAsync`: Sie werden wie die Befehle zwischen zwei Messungen gesendet. Bei langer Messzeit (100 PLC) reagiert das Menü entsprechend verzögert
- `EXT TRIG` und `# SAMPLES` sind seit 0.12.0 bedienbar, siehe „Trigger und Samples“
- Am Gerät bestätigt (Joe, 2026-11-15, Version 0.29.1): `SET DELAY` mit 2 s verlangsamt die Messfolge auf diesen Wert, `AUTO DELAY` stellt den schnellen Takt wieder her. Am Gerät steht in SET DELAY nach AUTO DELAY der Wert 0,3 s
- Startwert von SET DELAY (ab 0.29.2): Das Fenster beginnt mit dem Wert, den das Gerät auf `TRIG:DEL?` meldet, auch bei automatischem Delay. Bis 0.29.1 begann es dann mit 0, das Gerät zeigt dort 0,3 s. Am Gerät bestätigt (Joe, 2026-11-15, Version 0.29.2): App und Gerät zeigen nach AUTO DELAY denselben Wert, `TRIG:DEL?` liefert also auch bei automatischem Delay die 0,3 s
- Das Trigger-Delay ist auf 3 s begrenzt (`MeasSetupMenu.MaxDelaySeconds`), das Gerät ließe 3600 s zu. Grund: Die App wartet höchstens 10 s auf einen Messwert und wertet längeres Warten als ausbleibenden Messwert
- Das Menü schließt sich bei MEAS SETUP, bei BACK aus der ersten Ebene, bei einem Funktionswechsel, bei Verbindungsverlust und beim Start des Loggings. Während des Loggings lässt es sich nicht öffnen
- Am Gerät bestätigt (2026-11-13): Die Stellenzahl der App stimmt in allen fünf Auflösungen mit dem Gerät überein
- Stellenzahl (ab 0.11.1): Die App fragt `<Funktion>:NPLC?` nach jedem Befehl ab (`Reading.Nplc`) und zeigt so viele Stellen wie das Gerät: 0,02 PLC = 4½ Stellen (zwei Nachkommastellen weniger), 0,2 und 1 PLC = 5½ Stellen (eine weniger), 10 und 100 PLC = 6½ Stellen (`ReadingFormatter.DroppedDigits`). Im 100-mV-Bereich steht bei `4 DIGIT` z. B. `0.02 mV DC`. CSV und Plot behalten den vollen Wert des Geräts. Beantwortet das Gerät die Abfrage nicht, zeigt die App alle Stellen
- RESOLUTN in den übrigen Funktionen, am Gerät nachgesehen (Joe, 2026-11-15):
  - FREQ: kein RESOLUTN, F1 ist unbelegt. Die App lässt F1 in FREQ und PERIOD seit 0.30.1 leer
  - CONT und DIODE: kein RESOLUTN, F1 ist in beiden unbelegt. Die App lässt F1 dort seit 1.0.0 leer
  - CAP: `MEDIUM` (F3, zwei Nachkommastellen) und `HIGH` (F5, drei Nachkommastellen), kein LOW. Ab 0.31.0 in der App, am Gerät bestätigt (Joe, 2026-11-15, Version 0.32.0). Am Gerät ausgelesen (PuTTY, 2026-11-15, 1-nF-Bereich): `CAP:RES?` liefert `1E-12` (Bereich / 10^3, HIGH), nach `CAP:RES MAX` `1E-11` (Bereich / 10^2, MEDIUM), kein Fehler. Die App sendet `CAP:RES MAX` für MEDIUM und `CAP:RES MIN` für HIGH, die Anzeige lässt bei MEDIUM eine Stelle weg. Dieselbe Mechanik wie bei ACV (`MeterFunctions.ResolutionCommand`, `ResolutionLevel`, `Reading.DisplayResolution`)
  - TEMP: `LOW`, `MEDIUM`, `HIGH`, laut Joe auf F1, F2, F3. Am Gerät zeigt die Messung damit 1, 2 bzw. 3 Nachkommastellen (Joe, 2026-11-15, mit 100 Ω anstelle des Fühlers)
  - TEMP, Befunde aus PuTTY (2026-11-15): `TEMP:RES?`, `TEMP:RTD:RES?` und `TEMP:NPLC?` ergeben `-102 Syntax error`. `TEMP:RTD:NPLC?` wird beantwortet, mit `10`, und zwar gleich, ob am Gerät vorher LOW, MEDIUM oder HIGH gewählt war. `CONF?` liefert `"TEMP:RTD +0.000000E+00,+1.000000E-03"`, `CONF:TEMP:RTD DEF,0.1` wird mit `-115` abgelehnt. Bei 10 PLC kommt `READ?` mit drei bis vier Nachkommastellen (`-1.0761`, `-1.064`), nach `TEMP:RTD:NPLC 1` mit zwei (`-1.14`): Über die Schnittstelle bestimmt die Integrationszeit die Auflösung
  - TEMP in der App (ab 0.32.0), am Gerät bestätigt (Joe, 2026-11-15, Version 0.32.0, mit 100 Ω anstelle des Fühlers): LOW = `TEMP:RTD:NPLC 0.02`, MEDIUM = `1`, HIGH = `10` (bei 4-Draht `TEMP:FRTD:NPLC`), Stufe aus `NPLC?` (unter 0,1 LOW, unter 5 MEDIUM, sonst HIGH, `MeterFunctions.TemperatureLevel`). Die Anzeige der App hat in TEMP feste Nachkommastellen: 3 bei HIGH, 2 bei MEDIUM, 1 bei LOW (vorher sieben Stellen). Annahmen: der Wert 0,02 für LOW, und dass die Anzeige des Geräts im Fernbetrieb der Integrationszeit folgt. Anders als in ACV und CAP ändert die Stufe hier die Messzeit und die Werte in CSV und Plot
- RESOLUTN in ACV und ACI (ab 0.30.0). Am Gerät bestätigt (Joe, 2026-11-15, Version 0.30.0): funktioniert wie am Gerät:
  - Am Gerät zeigt RESOLUTN in ACV die Tasten `LOW` (F1), `MEDIUM` (F3), `HIGH` (F5), HIGH ist die Vorgabe (Joe, 2026-11-15)
  - Laut Programmers Manual misst das Gerät Wechselgrößen immer mit 6½ Stellen, die Auflösung wirkt nur auf die Anzeige. Messzeit, CSV und Plot ändern sich nicht
  - Befehl `<Funktion>:RES`, Auflösung in der Einheit der Funktion. Am Gerät ausgelesen (PuTTY, 2026-11-15, ACV im 100-mV-Bereich): `VOLT:AC:RES?` liefert `1E-07` (Bereich / 10^6, HIGH), nach `VOLT:AC:RES MAX` `1E-05` (Bereich / 10^4, LOW), kein Fehler
  - Die App sendet `RES MAX` für LOW, `RES MIN` für HIGH und für MEDIUM den Wert Bereich / 10^5, dafür fragt sie den Bereich im Moment des Tastendrucks ab. Annahme: MEDIUM entspricht diesem Zwischenwert
  - Die Stufe liest die Sitzung zusammen mit dem Bereich (`Reading.AcResolution`, aus `RES?` und dem Bereich). Die Anzeige der App lässt bei LOW zwei Stellen weg, bei MEDIUM eine
  - Für ACI ist dasselbe angenommen (`CURR:AC:RES`), am Gerät nicht geprüft
- Am Gerät bestätigt (Joe, 2026-11-15, Version 0.29.1): RESOLUTN in DCI und Ω, alle fünf Stufen. Die gewählte Stufe wird invers, die Stellenzahl folgt, die Messzeit nimmt entsprechend zu und ab, auch bei 100 PLC kommen Messwerte
- Am Gerät bestätigt (2026-11-13, DCV): `VOLT:DC:NPLC 0.02` stellt das Gerät auf 4½ Stellen, die Abfrage `VOLT:DC:NPLC?` wird beantwortet (Auswahl im Menü erscheint invers)
- Am Gerät bestätigt (Joe, 2026-11-15, Version 0.29.2): TEMP UNITS schaltet `C`, `F` und `K`, die Anzeige zeigt die Einheit, die Messwertliste vermerkt `unit F` bzw. `unit K`
- Temperatureinheit: Die App fragt `UNIT:TEMP?` nach jedem Befehl ab, solange eine Temperaturfunktion aktiv ist (`Reading.TempUnit`). Anzeige und Plot zeigen `°C`, `°F` oder `K`. Die CSV hat keine Spalte für die Einheit, deshalb steht bei °F und K in jeder Zeile der Vermerk `unit F` bzw. `unit K`. Beim Laden einer Datei bestimmt dieser Vermerk die Einheit (`ReadingFormatter.UnitForRow`)
- Am Gerät bestätigt (Joe, 2026-11-15, Version 0.29.3): `BEEP ON` und `HIGH INPUT Z` wechseln bei jedem Druck zwischen invers und normal, ohne Fehlermeldung des Geräts. `SYST:BEEP:STAT` und `VOLT:IMP:AUTO` werden also angenommen und beantwortet
- `BEEP ON` betrifft laut Users Manual den Ton beim Grenzwerttest und beim Diodentest. Der Fehlerton im Fernbetrieb (z. B. bei einem unbekannten Befehl) und der Ton beim Durchgangstest bleiben
- `HIGH INPUT Z`: aus = 10 MΩ in allen DCV-Bereichen, ein = über 10 GΩ in den Bereichen bis 10 V. Bei offenem Eingang wandert die Anzeige dann stärker
- Die im ersten Entwurf vorgesehenen Einstellungen Filter und Autozero stehen am Gerät nicht unter MEAS SETUP. Sie liegen vermutlich auf den Softkeys der Messfunktionen

### Trigger und Samples (ab 0.12.0, Samples einzeln ab 0.16.0)

Entscheidungen vom 2026-11-13: EXT TRIG verhält sich wie am Gerät (die App wartet auf den Impuls an der Triggerbuchse). Bei mehreren Samples je Trigger kommt jeder Wert in Anzeige, Liste und Logging, und zwar sofort, wenn er gemessen ist, nicht erst am Ende des Triggers. Mit simuliertem Gerät getestet.

Am Gerät bestätigt (Joe, 2026-11-13, Version 0.16.0): Bei eingeschaltetem EXT TRIG löst die Taste TRIG der App eine Messung aus wie die Taste am Gerät. Nach dem Beenden der App ist die TRIG-Taste am Gerät wieder bedienbar. Damit trägt auch die Annahme, dass eine neue Verbindung das Warten auf den Trigger beendet. „Connection lost“ nach einer Unterbrechung ist seit 0.16.0 nicht mehr aufgetreten.

Triggerbuchse am Gerät bestätigt (Joe, 2026-11-15, Version 0.29.3): `TRIG I/O` auf der Rückseite ist eine steckbare Schraubklemme mit drei Polen. Von hinten gesehen ist die linke Klemme der Trigger-Eingang, die mittlere die Masse. Eine Verbindung von links nach Mitte über 1 kΩ löst aus, der Eingang ist also intern auf High gezogen, ein Kontakt gegen Masse genügt als Signalquelle. Je Auslösung erscheint ein Messwert mit dem Vermerk `ext trigger`. Ein Kontakt von Hand prellt und kann mehrere Trigger kurz hintereinander auslösen. In ACV mit Autorange lieferten die ersten Trigger `overload`, bis der Bereich gefunden war, ein fester Bereich vermeidet das.

- Triggerquelle (EXT TRIG ein/aus) und Sample-Zahl sind seit 0.16.0 Einstellungen der App. Beim ersten Verbinden übernimmt sie, was am Gerät steht (`TRIG:SOUR?`, `SAMP:COUN?`, ohne Antwort: Sofort-Trigger, 1 Sample). Danach gelten die Werte der App, auch nach einem Neuaufbau der Verbindung
- Das Gerät selbst läuft immer mit `TRIG:COUN 1` und `SAMP:COUN 1`. Die App holt die Samples einzeln mit je einem `READ?`. Grund: Mit `SAMP:COUN n` liefert `READ?` alle Werte erst am Ende in einem Block (so in 0.12.0 bis 0.15.0, mit geschätzten Zeitstempeln). Jetzt trägt jeder Messwert seinen echten Zeitpunkt
- Die Befehle `TRIG:SOUR …` und `SAMP:COUN …` des Menüs gehen nicht ans Gerät, die Sitzung nimmt sie selbst an (`MeterSession.SetTriggerSetting`) und beantwortet auch die Abfragen dazu
- Ablauf bei externem Trigger: Die App stellt `TRIG:SOUR EXT` und wartet mit `READ?` ohne Zeitgrenze auf den Impuls. Der erste Messwert eines Triggers ist gekennzeichnet (`Reading.Triggered`). Für die weiteren Samples schaltet sie auf `TRIG:SOUR IMM`, misst ohne Pause weiter und schaltet danach zurück auf `EXT`. Ein Impuls während der weiteren Samples wirkt nicht
- Ohne externen Trigger misst die App laufend, die Sample-Zahl hat dann keine Wirkung
- Anzeige: Beim Warten hält sie den letzten Wert, im Status steht `EXT TRIG`. Gehört der angezeigte Wert zu einer anderen Funktion, steht `-.------`, bis ein Trigger kommt. „No reading“ gibt es beim Warten nicht
- Vermerk `ext trigger`: am ersten Messwert jedes Triggers, in der Messwertliste und in der CSV. Die weiteren Samples des Triggers tragen ihn nicht
- `# SAMPLES`: 1 bis 50000. Die Begrenzung auf etwa 8 s je Trigger (0.12.0) ist entfallen, weil kein Block mehr abgewartet wird
- Wartezeit auf einen einzelnen Messwert: 10 s oder, wenn länger, das 1,5-Fache der erwarteten Dauer plus 2 s. Erwartete Dauer: Delay + 0,04 s × NPLC + 0,01 s (50 Hz, Autozero), ohne NPLC 0,5 s (`MeterFunctions.SampleSeconds`)
- Unterbrechbare Messung: Wartet das Gerät auf einen Trigger oder dauert ein Messwert länger als 2 s, unterbricht ein Tastendruck in der App die Messung. Grundlage ist der Befund vom 2026-11-11: Während `READ?` läuft, beantwortet das Gerät auf dieser Verbindung nichts, eine neue Verbindung beendet die Messung. Die App schließt deshalb die Verbindung, baut sie nach 0,3 s neu auf, sendet die wartenden Befehle und startet die Messung neu. Der Zustand bleibt dabei „verbunden“, das Menü bleibt offen. Ein Trigger, der in diese Lücke fällt, geht verloren, ebenso die restlichen Samples eines laufenden Triggers
- Neuaufbau mit Wiederholung (ab 0.16.0): Nach einem absichtlichen Schließen versucht die App den Aufbau bis zu viermal im Abstand von 0,3 s, bevor sie „Connection lost“ meldet. Anlass: Am Gerät erschien nach solchen Unterbrechungen manchmal kurz „Connection lost“ (Meldung 2026-11-13). Vermutete Ursache: Das Gerät nimmt direkt nach dem Schließen noch keine neue Verbindung an. Ein Diagnose-Protokoll dazu liegt nicht vor. Fehlversuche stehen im Protokoll als `attempt n failed`
- Beenden während einer laufenden Messung: Die Freigabe (`SYST:LOC`) läuft über eine neue Verbindung, ebenfalls mit Wiederholung, weil das Gerät auf der alten nicht antwortet
- Beim Freigeben schreibt die App ihre Sample-Zahl und Triggerquelle ins Gerät (`SAMP:COUN n`, `TRIG:SOUR …`), damit es danach mit diesen Einstellungen weiterläuft
- Einstellungen ohne Messwert: Nach jedem Befehl meldet die Sitzung die Einstellungen (`MeterSession.StatusReceived`: Funktion, Bereich, ZERO, Triggerquelle). Funktionstasten, RANGE, ZERO und MEAS SETUP arbeiten damit auch, wenn kein Messwert kommt
- Logging: Ohne externen Trigger schreibt der Logger wie bisher im Intervall-Takt den jüngsten Messwert. Mit externem Trigger schreibt er im Takt den jüngsten vollständigen Trigger, mit einer Zeile je Sample (`MeterSession.BlockReceived`). Ohne neuen Trigger entfällt die Zeile. Kommen Trigger schneller als das Intervall, werden nur die jeweils jüngsten geschrieben
- Bei externem Trigger fällt ein gezogenes LAN-Kabel nicht auf, solange kein Trigger kommt
- Taste TRIG (ab 0.15.0, `MeterSession.Trigger`): Bei eingeschaltetem EXT TRIG löst sie einen Trigger aus, wie die Taste am Gerät, die im Fernbetrieb gesperrt ist. Das Gerät hat keinen Befehl, der wie seine TRIG-Taste wirkt. Die App beendet deshalb das Warten (neue Verbindung) und misst alle Samples mit `TRIG:SOUR IMM`, danach wartet sie wieder mit `TRIG:SOUR EXT`. Die Triggerbuchse bleibt damit wirksam, nur während dieser Samples nicht. Vom Tastendruck bis zum ersten Messwert vergehen etwa 0,3 s plus die Messzeit. Mehrere Drücke vor der Messung zählen als einer, ein Druck während laufender Samples wirkt nicht
- TRIG ist auch während des Loggings bedienbar, weil die Taste keine Einstellung ändert
- Geprüfte Alternative: Bus-Trigger (`TRIG:SOUR BUS` und `*TRG`). Verworfen, weil dann die Triggerbuchse nicht mehr wirkt

### Debug: Fehlerabfrage (ab 0.24.0, schaltbar ab 0.25.0)

- Im Konfigurationsfenster einschaltbar (`Debug`, Vorgabe aus). Wirkt sofort, ohne neue Verbindung (`MeterSession.ReportErrors`)
- Eingeschaltet: Nach jedem Befehl, den die App sendet, liest die Sitzung den Fehlerspeicher des Geräts mit `SYST:ERR?`, bis er leer ist (`MeterSession.ErrorReported`). Abfragen der App lösen das nicht aus, nur Befehle. Ausgeschaltet sendet die App kein `SYST:ERR?`
- Ausgabe (ab 0.25.0): je Eintrag eine eigene Zeile in der Messwertliste, Uhrzeit und dahinter Nummer und Text, z. B. `-113 Undefined header`, in Bernstein (`PanelTheme.Debug`), damit sie sich von Messwerten (türkis) und Unterbrechungen (rot) abhebt. In 0.24.0 stand die Meldung 8 s lang im Display
- Lange Texte (ab 0.25.1): Nach der Uhrzeit haben 23 Zeichen Platz (`ReadingHistory.TextChars`). Ein längerer Fehlertext läuft in der nächsten Zeile weiter, ohne Uhrzeit, umbrochen an einem Leerzeichen (`ReadingHistory.Wrap`). In der Regel sind das zwei Zeilen, z. B. `-224 Illegal parameter` / `value`. Jede dieser Zeilen zählt für die Größe der Liste als eine Zeile. Beim Speichern steht der Text wieder in einer Zeile
- Beim Speichern der Liste als CSV steht der Eintrag als Zeile ohne Wert mit dem Vermerk `meter error -113 Undefined header`. In die Logging-Dateien kommen die Einträge nicht
- Beim Einschalten bei bestehender Verbindung sendet die App `*CLS`, damit ältere Einträge des Fehlerspeichers nicht dem nächsten Befehl zugeschrieben werden
- Zweck: Lehnt das Gerät einen Befehl ab, piepst es nur. Mit der Zeile lässt sich ein abgelehnter Befehl von einem Ton unterscheiden, den das Gerät von sich aus gibt (z. B. im Diodentest)
- Abfragen, die das Gerät nicht kennt, erscheinen hier nicht: Sie laufen in die Wartezeit, danach löscht die App den Fehlerspeicher beim Neusynchronisieren (`*CLS`)
- Mit simuliertem Gerät getestet (Schalter aus/ein, Zeilen der Liste, gespeicherte CSV). Einstellungsfenster und Zeichnung sind nur syntaxgeprüft. `SYST:ERR?` selbst ist am Gerät bestätigt (PuTTY)

### Diagnose-Protokoll (ab 0.10.0)

- Im Konfigurationsfenster einschaltbar (`DiagnosticLog`). Die App schreibt dann alle Befehle (`>`), Antworten (`<`) und Ereignisse (`#`) mit Zeitstempel in `scpi-trace.log` im CSV-Ordner. Die Datei beginnt bei jedem Verbinden neu
- Zweck: Verhalten des echten Geräts nachvollziehen, weil die Befehle aus dem Handbuch stammen und hier nur gegen ein simuliertes Gerät getestet werden
- Das Protokoll wächst um etwa 30 KB pro Minute und sollte nach der Fehlersuche wieder ausgeschaltet werden
- Beantwortet das Gerät eine Abfrage nicht rechtzeitig, synchronisiert die App neu (`*CLS`, `*IDN?`, alle Zeilen bis zur Kennung verwerfen). Eine verspätete Antwort kann so nicht einer späteren Abfrage zugeordnet werden

### Ausbleibender Messwert (ab 0.10.5)

Befund aus zwei Diagnose-Protokollen vom 2026-11-11, am Gerät beobachtet:

- Auslöser ist ein offener Eingang bei Autorange (Messleitungen von der Quelle getrennt). Das Gerätedisplay zeigt dann zeitweise Overload
- In diesem Zustand beantwortet das Gerät `READ?` nicht, solange kein gültiger Messwert vorliegt. Währenddessen beantwortet es auf dieser Verbindung auch keine andere Abfrage (`SYST:ERR?`, `*IDN?` blieben ohne Antwort)
- Eine neue Verbindung beendet die hängende Messung. Das Gerät beantwortet dort sofort wieder `*IDN?`, Funktion und Bereich
- Kommt wieder ein gültiger Wert, antwortet `READ?` mit einer Liste: je Fehlversuch `+9.90000000E+37`, zuletzt der gültige Messwert (beobachtet: 18 Überlast-Einträge und ein Wert in einer Zeile)

Verhalten der App:

- Bleibt `READ?` 10 s ohne Antwort, zeigt die App rot „No reading“, schließt die Verbindung und baut sie sofort neu auf. Das startet die Messung neu
- Antwortet das Gerät beim Neuaufbau, bleibt die Anzeige bei „No reading“, bis ein Messwert kommt. Antwortet es nicht, wechselt sie auf „Connection lost“
- Aus einer `READ?`-Antwort mit mehreren Werten zählt der letzte
- CSV: Zeilen ohne Wert mit Vermerk `no reading`, der erste Wert danach mit `resumed`
- Der in 0.10.4 eingebaute Versuch, das Gerät auf derselben Verbindung zu befragen, ist wieder entfernt, weil es dort nicht antwortet

Fester Bereich (Joe, 2026-11-15, Version 0.29.3): Bei festem Bereich und offenem Eingang hängt `READ?` nicht. DCV liefert laufend kleine Messwerte, Ω meldet in jedem festen Bereich sofort `OVERLOAD`, auch über längere Zeit kein „No reading“. Das Ausbleiben der Antwort betrifft damit nur Autorange.

### Verbindungsabbruch

- Erkennung über Socket-Fehler oder Timeout in der Abfrage-Schleife
- Anzeige: anstelle des Messwertes in Rot „Connection lost“
- Die App versucht automatisch, die Verbindung wiederherzustellen (alle paar Sekunden ein Versuch)
- Das Logging läuft weiter in derselben Datei. Im Intervall-Takt wird eine Zeile ohne Messwert mit `connection lost` in der Spalte `remark` geschrieben
- Nach erfolgreicher Wiederverbindung sendet die App `SYST:REM` und die zuletzt eingestellte Konfiguration (Funktion, Bereich, NPLC usw.) erneut, weil das Gerät nach einem Neustart in den Einschaltzustand zurückfällt
- Der erste Messwert nach der Wiederverbindung erhält den Vermerk `reconnected`

## 8. CSV

Format:

- Spalten: `timestamp;value;function;remark`
- Trennzeichen Strichpunkt, Dezimalkomma (öffnet direkt im deutschen Excel)
- Zeitstempel ISO 8601 mit Millisekunden
- `remark` ist im Normalfall leer und nimmt Hinweise auf, z. B. `connection lost`, `reconnected`. Die Spalte ist allgemein gehalten und steht für weitere Vermerke offen (z. B. Funktions- oder Bereichswechsel während des Loggings)
- Nach jeder Zeile auf die Platte schreiben (flush), damit bei Abbruch nichts verloren geht

Beispiel:

```
timestamp;value;function;remark
2026-11-10T13:50:30.000;6,869337;DCV;
2026-11-10T13:50:35.000;;DCV;connection lost
2026-11-10T13:50:40.000;;DCV;connection lost
2026-11-10T13:50:45.000;6,870055;DCV;reconnected
```

Bedienung im Analyze-Fenster (obere Leiste: Intervall, Start/Stop, Zustand mit Zeilenzahl und Dateiname). Logging und Auswertung gehören zusammen, deshalb liegt beides hinter ANALYZE. Das Logging gehört zum Hauptfenster und läuft weiter, wenn das Analyze-Fenster geschlossen wird.

Umsetzung (`Logging\CsvLogger.cs`), mit simuliertem Gerät getestet:

- Intervall 0,25 s bis 24 h, Eingabe in s, min oder h. Das zuletzt verwendete Intervall wird gespeichert (`LogIntervalSeconds`, Vorgabe 5 s)
- Zeitplan ohne Drift: Zeile n ist n × Intervall nach dem Start fällig. Als Zeitstempel steht der Zeitpunkt des Messwertes in der Datei
- Dauert eine Messung länger als das Intervall, entfällt die Zeile für diesen Takt (keine doppelten Werte)
- Weitere Vermerke: `overload` und `underload` (ohne Wert), `not connected` (manuell getrennt), `unit F` und `unit K` (Temperatur nicht in °C, in jeder Zeile), `ext trigger` (erster Messwert eines externen Triggers), `db on` und `dbm on` (Werte in dB bzw. dBm, in jeder Zeile)
- Spalte `function` mit lesbaren Namen statt der SCPI-Namen des Geräts: `DCV`, `ACV`, `DCI`, `ACI` (wie die Tasten des Geräts), `OHM2W`, `OHM4W`, `FREQ`, `PERIOD`, `CAP`, `TEMP2W`, `TEMP4W`, `CONT`, `DIODE`, `DCVRATIO` (Zuordnung in `ReadingFormatter.FunctionName`)
- Zahlen mit bis zu 9 signifikanten Stellen, sehr kleine Werte in Exponentialschreibweise (z. B. `1,234E-10`)
- Datei in UTF-8 mit BOM, während des Loggings zum Lesen freigegeben
- Im Display steht während des Loggings `LOG` mit der Zeilenzahl
- Ein Schreibfehler (z. B. Datenträger voll) beendet das Logging mit einer Meldung
- Beim Beenden des Programms wird die Datei geschlossen
- Während des Loggings sind die Funktionstasten, ZERO und MEAS SETUP gesperrt. Eine Datei enthält damit nur eine Messgröße, und ZERO wird vor der Messreihe gesetzt, nicht währenddessen. Ein Druck gibt einen Ton und zeigt 3 s lang `LOCKED WHILE LOGGING`. RANGE bleibt bedienbar

Ablage:

- Speicherort: im Konfigurationsfenster einstellbar, Vorgabe `Dokumente\Flukecollector`
- Dateiname: Datum-Uhrzeit des Logging-Starts im Format `yyyyMMdd-HHmmss.csv`, z. B. `20261110-135030.csv`
- Jeder Logging-Start erzeugt eine neue Datei

## 9. Skalierung (WinForms)

- `ApplicationHighDpiMode` = `PerMonitorV2` in der Projektdatei
- Tasten im `TableLayoutPanel` mit Prozent-Spalten und -Zeilen, keine absolute Positionierung
- Messwert-Panel selbst gezeichnet, Schriftgröße aus der Panel-Höhe berechnet
- Festes Seitenverhältnis über die Fenster-Nachricht `WM_SIZING`
- WinForms-Designer in Visual Studio im 100-%-Modus verwenden

## 10. Sprache und Lokalisierung

- Oberfläche in Englisch, Begriffe wie am Messgerät
- Alle Texte der Oberfläche liegen von Anfang an in einer Ressourcendatei (`Resources\Strings.resx`), nicht fest im Code. Der Zugriff läuft über die Klasse `UiText` (`Resources\UiText.cs`). Ein neuer Text braucht einen Eintrag in der resx und eine Zeile in `UiText`
- Eine weitere Sprache entsteht später durch eine zusätzliche Datei (z. B. `Resources\Strings.de.resx`) mit denselben Schlüsseln, ohne Änderung am Code
- Tastenbeschriftungen des Geräts (DCV, ACV, RANGE usw.) bleiben in allen Sprachen gleich
- Die Vermerke in der CSV-Spalte `remark` bleiben in allen Sprachen englisch, damit die Dateien einheitlich auswertbar sind

## 11. Geräte-Erkenntnisse

### Am Gerät getestet (Python-Prototyp, 2026-11-10)
- Gerät: `FLUKE,8846A,4059015,08/02/10-11:53`
- Raw TCP auf Port 3490, jeder Befehl endet mit `\n`
- Vor allen Messbefehlen `SYST:REM` senden, sonst Fehler `+550 "Command not allowed in local"`
- Nur eine Socket-Verbindung gleichzeitig. Eine zweite wird mit „connection refused“ abgelehnt
- Beim Beenden `SYST:LOC` senden, damit die Tasten am Gerät wieder funktionieren
- `READ?` mit `TRIG:SOUR IMM`, `TRIG:COUN 1`, `SAMP:COUN 1` liefert einen Messwert (seit 0.12.0 setzt die App nur noch `TRIG:COUN 1`, siehe 7, Trigger und Samples)
- Intervall 5 s wurde mit ± 15 ms eingehalten
- `FUNC?` liefert z. B. `"VOLT"`
- `SYST:ERR?` liefert den Fehlerspeicher

### Am Gerät getestet (PuTTY, 2026-11-10)
- `FUNC "CONT"` und `FUNC "DIOD"` schalten um, `FUNC?` liefert `"CONT"` bzw. `"DIOD"`, `READ?` liefert in beiden einen Messwert
- `CALC:FUNC NULL` und `CALC:STAT ON` schalten die Nullfunktion ein, `CALC:STAT?` liefert `1`, `READ?` danach `+0.00000000E+00`
- Mehrere Abfragen in einem Zug gesendet (eingefügter Block) ergeben Fehler `-410 "488.2 interrupted query"` und Pieptöne. Die Antworten kommen trotzdem. Die App sendet eine Abfrage erst, wenn die vorige beantwortet ist

### Aus dem Programmers Manual, am Gerät noch zu prüfen
- Befehlssatz orientiert sich am Agilent 34401A
- Funktionen: `CONF:VOLT:DC`, `CONF:VOLT:AC`, `CONF:CURR:DC`, `CONF:CURR:AC`, `CONF:RES`, `CONF:FRES`, `CONF:FREQ`, `CONF:PER`, `CONF:CAP`, `CONF:TEMP:RTD`, `CONF:TEMP:FRTD`, `CONF:DIOD`, `CONF:CONT`
- Bereich: `<Funktion>:RANG <Wert>`, `<Funktion>:RANG:AUTO ON|OFF`
- Messzeit: `<Funktion>:NPLC <Wert>`
- Temperatureinheit: `UNIT:TEMP C|F|K` (Manual). Bezugswiderstand dBm: `CALC:DBM:REF <Ohm>` (vom 34401A übernommen)
- Digitalfilter: `FRES:FILT:DIG ON|OFF` (Manual, für 4-Draht-Widerstand belegt). Eingangsimpedanz DCV: `VOLT:IMP:AUTO ON|OFF`
- Filter und Eingang: `DET:BAND`, `ZERO:AUTO`, `INP:IMP:AUTO`
- Trigger: `TRIG:SOUR`, `TRIG:DEL`, `TRIG:COUN`, `SAMP:COUN`
- Mathematik: `CALC:FUNC`, `CALC:AVER:MIN?`, `CALC:AVER:MAX?`, `CALC:LIM:UPP`, `CALC:LIM:LOW`
- System: `*RST`, `*TST?`, `*STB?`, `SYST:BEEP`, `DISP:TEXT`
- Front/Rear nur abfragbar: `ROUT:TERM?`

### Nicht per LAN
- TrendPlot, Histogramm und Statistik-Anzeige des Geräts
- Netzwerk-Einstellungen (IP, Port), nur an der Frontplatte
- Kalibrierung wird von der App nicht angefasst

## 12. Netzwerk-Einrichtung am Gerät

1. INSTR SETUP → F1 (PORT IF) → F5 (SELECT PORT) → LAN
2. DHCP oder statische IP setzen
3. Gerät am Netzschalter auf der Rückseite aus- und einschalten
4. IP unter INSTR SETUP → PORT IF → LAN → IP_ADDR ablesen
5. Test mit PuTTY, Verbindungstyp **Raw**, Port 3490, Befehl `*IDN?`

## 13. Offene Punkte

- Beim nächsten Eingriff in den Code mit erledigen (Joe, 2026-12-23, kein eigenes Release dafür): Im Analyze-Fenster ohne Daten beschriftet die Zeitachse mit `-36534d 00:00:00` bis `-36516d 00:00:00`, zu sehen in `pics\pic2.jpg`. Ursache: Das leere Diagramm hat den Standardbereich von ScottPlot um den Nullpunkt der Datumsachse, die Beschriftung rechnet ihn auf den Nullpunkt 2000-01-01 um. Abhilfe: dem leeren Diagramm einen Bereich ab `0:00:00` geben. Danach `pic2.jpg` neu aufnehmen
- Verbindungsabbruch nach einem abgelehnten Befehl (beobachtet nach `FUNC2 "FREQ"` in PERIOD): bei Wiederholung mit Diagnose-Protokoll klären
- Laut Programmers Manual wirkt Ctrl-C über RS-232 wie ein Device Clear. Prüfen, ob das auch über LAN eine laufende Messung abbricht. Das könnte den Neuaufbau der Verbindung beim Unterbrechen ersetzen
- Erledigt (Joe, 2026-11-15, Version 0.29.1): Nach dem Beenden der App während einer Messung mit 100 PLC ist das Gerät bedienbar
- Erledigt (Test 2026-11-10): Nach gezogenem und wieder gestecktem LAN-Kabel verbindet die App von selbst wieder, das Gerät nimmt die neue Verbindung an. Erkennung und Wiederverbindung dauern jeweils mehrere Sekunden
- Erledigt (Test 2026-11-10): Mit der geordneten Freigabe sind die Tasten am Gerät nach dem Beenden der App wieder bedienbar
