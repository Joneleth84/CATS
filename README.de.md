[English](README.md) | **Deutsch**

# CATS

<img src="src/Cats/Assets/cats-logo.svg" width="96" alt="CATS-Logo" />

**C**ertificate & **A**CL **T**ool for http.**S**ys – Windows-Werkzeug zur Verwaltung von HTTP.SYS **URL-Reservierungen (URL ACL)** und **SSL-Zertifikatbindungen**. Vollständig neu konzipierter Nachfolger von *HttpSysConfig*.

## Laufzeit & Auslieferung

- **Eine einzelne EXE** (~270 KB) – keine weiteren Dateien, keine Installation.
- Zielplattform **.NET Framework 4.6.2** (WPF). Diese Version ist in **Windows 10 1607+, Windows 11 und Windows Server 2016/2019/2022/2025** bereits enthalten; es muss **kein** .NET 8/10 installiert werden.
- Direkter Zugriff auf die HTTP Server API (`httpapi.dll`) – kein Aufruf von `netsh`, daher schnell und unabhängig von der Systemsprache.

**Build:** `build-release.cmd` ausführen → `publish\CATS.exe`, oder `Cats.slnx` in Visual Studio 2026 öffnen.

## Funktionen

**URL-Reservierungen**
- Liste mit Sofortsuche (mehrere Begriffe), Sortierung, verschiebbare Spalten
- Anlegen, Bearbeiten, Duplizieren; Berechtigungen pro Konto: *Abhören* (GX) und *Delegieren* (GW)
- Kontoauflösung per Name oder SID, Schnellauswahl gängiger Konten
- Experten-Modus mit direkter SDDL-Bearbeitung (wird automatisch aktiviert, wenn die SDDL nicht verlustfrei vereinfacht werden kann)
- **Mehrere Einträge auf einmal löschen** (Strg/Umschalt + Klick, Strg+A, Entf)

**SSL-Bindungen**
- IP:Port, **Hostname:Port (SNI)** und **Central Certificate Store**
- Zertifikatstatus direkt in der Liste (gültig / läuft bald ab / abgelaufen / fehlt)
- Zertifikatauswahl aus allen Speichern des lokalen Computers, Windows-Zertifikatsanzeige
- Alle Optionen: Clientzertifikat-Prüfung, Sperrprüfung, CTL, sowie HTTP/2-, QUIC-, TLS-1.2/1.3-, Legacy-TLS- und OCSP-Schalter
- Bearbeiten ohne Ausfallfenster (`HttpUpdateServiceConfiguration`, Fallback mit Rollback)
- **Mehrere Einträge auf einmal löschen**

**Allgemein**
- **Oberfläche Englisch / Deutsch** – umschaltbar unter *Einstellungen & Hilfe*, wirkt sofort und wird gespeichert (`HKCU\Software\CATS\Language`). Standard: Englisch.
- **Design Hell / Dunkel / Wie Windows** – umschaltbar unter *Einstellungen & Hilfe*, wirkt sofort und wird gespeichert (`HKCU\Software\CATS\Theme`)
- Windows-11-Optik mit der Windows-Akzentfarbe
- Export der Auswahl (oder aller Einträge) als wiederherstellbares `netsh`-Skript; Kopieren als netsh-Befehl

## Benötigte Berechtigungen

| Aktion | Rechte |
|---|---|
| URL-Reservierungen und SSL-Bindungen **anzeigen**, Zertifikate lesen, exportieren | **Standardbenutzer** genügt |
| URL-Reservierung anlegen / ändern / löschen | **Administrator (erhöht)** – *Ausnahme:* Hat ein Konto auf einer Reservierung das Recht „Delegieren“, darf es darunterliegende Reservierungen ohne Adminrechte verwalten |
| SSL-Bindung anlegen / ändern / löschen | **Immer Administrator (erhöht)** – es gibt keine Delegierung |

CATS startet daher bewusst **ohne** UAC-Abfrage (`asInvoker`). Fehlen für eine Änderung die Rechte, bietet es den **Neustart als Administrator** an (UAC / `runas`) und öffnet danach wieder dieselbe Seite. Standardbenutzer geben dabei die Anmeldedaten eines Administratorkontos ein.

## Übersetzungen

Alle Oberflächentexte liegen in `src/Cats/Localization/Strings.en.xaml` und `Strings.de.xaml` (gleiche Schlüssel). Für eine weitere Sprache eine der Dateien kopieren, übersetzen und in `Loc.Normalize` sowie im Sprach-Auswahlfeld der Einstellungsseite ergänzen.

## Tastenkürzel

Strg+N Neu · Eingabe/Doppelklick Bearbeiten · Entf Löschen · Strg+F Suchen · F5 Aktualisieren · Strg+1/2 Seite wechseln

## Startparameter

`--page=url|ssl|info` Startseite · `--lang=en|de` Sprache · `--theme=dark|light` Design nur für diesen Start erzwingen

## Autor & Lizenz

**Autor:** © 2026 Johannes Gritsch · <office@gritsch.dev>

CATS ist freie Software unter der **GNU General Public License v3.0 oder später** (`GPL-3.0-or-later`, siehe [`LICENSE`](LICENSE)). Copyleft: Weitergegebene – auch veränderte – Fassungen müssen wieder unter der GPL stehen und mit ihrem Quelltext bereitgestellt werden. CATS wird OHNE JEDE GEWÄHRLEISTUNG bereitgestellt. Rechtsverbindlich ist der englische Lizenztext.

CATS ist der vollständig neu entwickelte Nachfolger von *HttpSysConfig*, das ebenfalls unter der GPL-3.0 steht.

Hinweise zur Einhaltung der Lizenz:
- Die EXE enthält den vollständigen Lizenztext und zeigt Autor, Lizenz und Gewährleistungsausschluss unter *Einstellungen & Hilfe → Über CATS* an (GPL-3.0 §0 „Appropriate Legal Notices“).
- Jede Quelldatei trägt einen Copyright-Kopf mit `SPDX-License-Identifier: GPL-3.0-or-later`.
- Wer die EXE weitergibt, muss den zugehörigen Quelltext mitliefern oder zugänglich machen (z. B. über ein öffentliches Repository).
