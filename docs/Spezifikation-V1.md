# Fluke 8846A Data Collector – Spezifikation Version 1

Stand: 2026-11-10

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
| Name / Repo | `FlukeCollector`, privates GitHub-Repo (Benutzer Pentalon), lokal unter `P:\DEV\SW\GITHUB\FlukeCollector` |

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
- INSTR SETUP: Verbindung, Geräte-Info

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
| RANGE ▲/▼ | Bereich hoch/runter, Autorange |
| ZERO, TRIG | Direkt als Buttons |
| ANALYZE | Öffnet das Plot-Fenster |
| MEMORY | Logging: Intervall, Start/Stopp |
| INSTR SETUP | Öffnet das Konfigurationsfenster |
| MEAS SETUP | NPLC, Filter, Eingangsimpedanz, Trigger-Delay |
| Buchsenfeld links | Nur Anzeige Front/Rear |
| BACK | Zurück in Softkey-Menüs |

Statt des Fluke-Logos ein eigener Schriftzug.

### Softkeys

Die Belegung von F1–F5 hängt von der aktiven Messfunktion ab und wird in einer Tabelle im Code geführt (Funktion → fünf Beschriftungen mit zugehörigem SCPI-Befehl). Die Beschriftungen liest Joe bei Bedarf vom Gerät ab.

## 5. Konfigurationsfenster

Geöffnet über INSTR SETUP.

- Verbindung: IP-Adresse und Port, beide einstellbar. Vorgaben sind die Werkswerte des Herstellers: IP `169.254.1.1`, Port `3490`
- Speicherort der CSV-Dateien mit Ordnerauswahl. Vorgabe: `Dokumente\Flukecollector` des angemeldeten Benutzers (`Environment.SpecialFolder.MyDocuments`). Der Ordner wird bei Bedarf angelegt
- Geräte-Info (Antwort auf `*IDN?`)

Die Einstellungen werden pro Benutzer gespeichert: `%AppData%\Flukecollector\settings.json`.

## 6. Plot-Fenster

- Frei skalierbar, unabhängig vom Hauptfenster (zweiter Monitor, Vollbild)
- Zeigt die geloggten Punkte, also den Inhalt der CSV
- Zeilen ohne Messwert (Verbindungsabbruch) erscheinen als Lücke in der Kurve
- Zoom und Verschieben mit der Maus, Auto-Scroll für Live-Daten
- Cursor mit Wert- und Zeitanzeige
- Export als PNG

Für Stufe 3 vorgesehen: zwei Marker für Differenzmessung, Min/Max/Mittelwert des sichtbaren Ausschnitts, Grenzwertlinien, gespeicherte CSV laden.

## 7. Interner Aufbau

- **Abfrage-Schleife (polling loop)** im Hintergrund besitzt als einzige die Socket-Verbindung und holt laufend Messwerte. Rate ergibt sich aus der NPLC-Einstellung, nach oben begrenzt auf etwa 4 Werte/s.
- **Anzeige** zeigt jeden abgeholten Wert.
- **Logger** übernimmt im eingestellten Intervall den aktuellen Wert mit Zeitstempel in die CSV.
- **Befehlswarteschlange (command queue)**: Tastenbefehle werden in die Schleife eingereiht, damit sich Abfrage und Konfiguration auf dem Socket nicht überschneiden.
- Ist das Intervall kürzer als die Messzeit, gilt die Messzeit als Untergrenze. Die App zeigt das tatsächlich erreichte Intervall an.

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
2026-11-10T13:50:30.000;6,869337;VOLT;
2026-11-10T13:50:35.000;;VOLT;connection lost
2026-11-10T13:50:40.000;;VOLT;connection lost
2026-11-10T13:50:45.000;6,870055;VOLT;reconnected
```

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
- Alle Texte der Oberfläche liegen von Anfang an in einer Ressourcendatei (`Strings.resx`), nicht fest im Code
- Eine weitere Sprache entsteht später durch eine zusätzliche Datei (z. B. `Strings.de.resx`), ohne Änderung am Code
- Tastenbeschriftungen des Geräts (DCV, ACV, RANGE usw.) bleiben in allen Sprachen gleich
- Die Vermerke in der CSV-Spalte `remark` bleiben in allen Sprachen englisch, damit die Dateien einheitlich auswertbar sind

## 11. Geräte-Erkenntnisse

### Am Gerät getestet (Python-Prototyp, 2026-11-10)
- Gerät: `FLUKE,8846A,4059015,08/02/10-11:53`
- Raw TCP auf Port 3490, jeder Befehl endet mit `\n`
- Vor allen Messbefehlen `SYST:REM` senden, sonst Fehler `+550 "Command not allowed in local"`
- Nur eine Socket-Verbindung gleichzeitig. Eine zweite wird mit „connection refused“ abgelehnt
- Beim Beenden `SYST:LOC` senden, damit die Tasten am Gerät wieder funktionieren
- `READ?` mit `TRIG:SOUR IMM`, `TRIG:COUN 1`, `SAMP:COUN 1` liefert einen Messwert
- Intervall 5 s wurde mit ± 15 ms eingehalten
- `FUNC?` liefert z. B. `"VOLT"`
- `SYST:ERR?` liefert den Fehlerspeicher

### Aus dem Programmers Manual, am Gerät noch zu prüfen
- Befehlssatz orientiert sich am Agilent 34401A
- Funktionen: `CONF:VOLT:DC`, `CONF:VOLT:AC`, `CONF:CURR:DC`, `CONF:CURR:AC`, `CONF:RES`, `CONF:FRES`, `CONF:FREQ`, `CONF:PER`, `CONF:CAP`, `CONF:TEMP:RTD`, `CONF:TEMP:FRTD`, `CONF:DIOD`, `CONF:CONT`
- Bereich: `<Funktion>:RANG <Wert>`, `<Funktion>:RANG:AUTO ON|OFF`
- Messzeit: `<Funktion>:NPLC <Wert>`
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

- Softkey-Beschriftungen je Messfunktion (liefert Joe bei Bedarf vom Gerät)
- Ob das 8846A nach einem Verbindungsabbruch den alten Socket sofort freigibt oder die neue Verbindung zunächst ablehnt (beim Prototyp war nach PuTTY ein Schließen der alten Verbindung nötig). Am Gerät testen
