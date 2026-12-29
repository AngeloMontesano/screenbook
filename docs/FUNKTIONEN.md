# Screenbook – Funktionsliste

Screenbook nimmt Screenshots auf, bearbeitet sie und verwaltet sie in einer durchsuchbaren Bibliothek. Die App ist eine einzelne exe-Datei für Windows 10 und 11, braucht keine Installation und hat eine Oberfläche auf Deutsch oder Englisch (umschaltbar in den Einstellungen).

Wie man die Funktionen bedient, steht in der [bebilderten Anleitung](ANLEITUNG.md).

<p align="center"><img src="img/de/library.png" alt="Die Bibliothek von Screenbook" width="860"></p>

## Aufnehmen

| Modus | Was passiert | Standard-Tastenkürzel |
|---|---|---|
| **Bereich** | Der Bildschirm wird eingefroren. Ziehen wählt einen Bereich, ein einfacher Klick nimmt das hervorgehobene Fenster oder Element unter der Maus. | Druck |
| **Fenster** | Per Tastenkürzel wird sofort das aktive Fenster aufgenommen. Über das Menü wählt man das Fenster per Klick aus. | Alt + Druck |
| **Bildschirm** | Nimmt den ganzen Bildschirm auf, bei mehreren Monitoren den, auf dem gerade die Maus steht. | Strg + Druck |
| **Scrollendes Fenster** | Scrollt den Inhalt unter dem gewählten Bereich automatisch von oben nach unten und setzt alles zu einem langen Bild zusammen. Funktioniert mit Browsern, Office und Teams. Fest stehende Kopf- und Fußzeilen werden erkannt und nur einmal übernommen. | Strg + Umschalt + Druck |
| **Zeitverzögert** | Zählt 3, 5 oder 10 Sekunden herunter, damit man vorher etwa ein Menü öffnen kann, und friert dann den Bildschirm zur Bereichsauswahl ein. | Umschalt + Druck |
| **Text aufnehmen (OCR)** | Erkennt den Text im gewählten Bereich und legt ihn als Text in die Zwischenablage. Es wird kein Bild gespeichert. | Strg + Alt + Druck |
| **Klickfolge** | Zeichnet nacheinander Klicks auf. Jeder Klick ergibt einen Schritt mit Screenshot, Markierung, Nummer und einem automatisch erzeugten Text („Klicken Sie auf …“). Daraus entsteht eine Anleitung als Word oder PDF. | frei wählbar |
| **Bildschirmvideo (GIF)** | Nimmt einen Bereich als animiertes GIF auf, mit 10 Bildern pro Sekunde und bis zu 2 Minuten lang. Die Aufnahme lässt sich pausieren, der Mauszeiger ist sichtbar. | frei wählbar |

- **Esc** bricht jede Aufnahme ab.
- Alle Tastenkürzel lassen sich in den Einstellungen ändern oder abschalten.
- Jede Aufnahme kann automatisch in die **Zwischenablage** kopiert werden.
- Nach der Aufnahme erscheint auf Wunsch eine **Vorschau-Karte** mit Kopieren, Öffnen, Ordner und Löschen.
- **Format:** PNG (verlustfrei) oder JPG (kleiner).
- **Dateiname:** Datum, Uhrzeit und Fenstertitel, damit die Bibliothek Zeit und Programm wieder auslesen kann.

## Bibliothek

- **Quellen:** beliebig viele Ordner, auf Wunsch mit Unterordnern. Neue, geänderte und gelöschte Dateien werden automatisch erkannt. Unterstützt werden PNG, JPG, BMP, GIF und TIFF.
- **Ansichten:** Kacheln mit stufenloser Größe (Regler oder Strg + Mausrad) oder eine Liste mit Details.
- **Sortieren:** nach Datum, Name, Größe oder Quelle.
- **Seitenleiste:**
  - Alle Screenshots, Mit Text (OCR), Mit Notiz, Favoriten, Duplikate
  - jede Quelle einzeln
  - Zeitleiste nach Jahr und Monat
- **Filter:** nach Aufnahmemodus (Bereich, Fenster, Bildschirm, Scrollend, GIF, Kombiniert …).
- **Suche** über Titel, Dateipfad, Notizen, Tags und den **erkannten Text im Bild**.
- **Details** zu jedem Bild:
  - Vorschau, Titel, Zeit, Programm, Quelle, Modus, Größe und Datei
  - vorhandene Metadaten, etwa der Fenstertitel
- **Favoriten, Tags und Notizen** pro Screenshot. Tags werden beim Tippen vorgeschlagen.
- **Mehrfachauswahl:** Strg + Klick, Umschalt + Klick und Strg + A. Für mehrere Bilder auf einmal:
  - als Anleitung exportieren
  - kombinieren
  - per Mail senden
  - als Favorit markieren
  - taggen
  - löschen
- **Duplikate finden:** gleiche Bilder, auf Wunsch auch sehr ähnliche. Ein Bild kommt nur in eine Gruppe, wenn es allen anderen darin ähnelt.
- **Löschen** verschiebt Dateien in den Papierkorb. Auf Netz- und Wechsellaufwerken ohne Papierkorb wird das Löschen verweigert, damit nichts ungewollt endgültig verschwindet.

## Texterkennung (OCR)

- Nutzt die in Windows eingebaute Texterkennung. Es wird nichts ins Internet geschickt.
- Deutsch und Englisch werden pro Bild automatisch erkannt. Die Sprache lässt sich auch fest einstellen.
- Neue Screenshots werden auf Wunsch automatisch im Hintergrund erkannt. Für vorhandene Bilder startet „Text erkennen“ die Erkennung.
- Der erkannte Text lässt sich durchsuchen und kopieren.

## Editor

- **Werkzeuge:**
  - Pfeil (auch gebogen), Rechteck, Ellipse, Linie
  - Text, nummerierte Schritte, Textmarker, Lupe
  - Verpixeln oder Weichzeichnen, Zuschneiden
- **Sensible Daten automatisch verpixeln:** erkennt per OCR E-Mail-Adressen, IP-Adressen, IBANs und Telefonnummern. Welche Kategorien geschwärzt werden, ist einstellbar.
- **Text aus einem Bereich kopieren** (OCR) und **Pipette**, um eine Farbe aus dem Bild zu übernehmen.
- **Effekte für das ganze Bild:** Schatten, abgerundete Ecken, Rahmen, abgerissene Kante unten.
- Farbe, Linienstärke, Füllung, Texthintergrund und Schatten sind pro Objekt einstellbar. Die zuletzt benutzten Werte merkt sich der Editor.
- **Alles bleibt bearbeitbar:** Pfeile, Texte und so weiter sind Objekte und lassen sich auch nach dem Speichern noch verschieben, ändern oder löschen.
- **Das Original bleibt erhalten:** Beim ersten Speichern wird es gesichert und lässt sich jederzeit wiederherstellen. Bei JPG verliert das Bild auch durch mehrfaches Speichern keine Qualität.
- Rückgängig und Wiederholen, Zoom, Einpassen.
- Leiste „Zuletzt“ zum schnellen Wechsel zwischen den neuesten Screenshots.

## Weitergeben

- **Als Anleitung exportieren:** mehrere Screenshots mit Text pro Schritt als **Word (.docx)** oder **PDF**. Die Reihenfolge ist änderbar, und die Schritt-Texte werden als Notizen gespeichert.
- **Kombinieren:** mehrere Bilder zu einem neuen Bild zusammensetzen.
  - Anordnung nebeneinander, untereinander oder im Raster
  - Abstand und Hintergrund einstellbar (weiß, hellgrau, dunkel, transparent)
  - auf Wunsch gleiche Größe, Nummern und Rahmen
- **Per Mail:** öffnet eine neue Outlook-Mail mit den Bildern als Anhang. Das geht nur mit dem klassischen Outlook.
- **Ziehen und Ablegen** direkt aus der Bibliothek nach Outlook, Teams oder in den Explorer.
- **Anheften:** zeigt den Screenshot als schwebendes Fenster über allen anderen.
  - Mit der Maus verschieben, Mausrad zoomt, Strg + Mausrad ändert die Transparenz.
  - Kontextmenü mit Kopieren und Originalgröße.
- Bild kopieren, Pfad kopieren, im Ordner zeigen, mit dem Standardprogramm öffnen.

## Ordnung halten

- **Tägliches Backup** von Einstellungen, Ansicht, OCR-Text, Notizen, Tags und Aufnahmeprotokoll als ZIP-Datei, nur wenn sich etwas geändert hat.
  - Der Ordner ist wählbar, ebenso die Zahl der aufbewahrten Backups.
  - Ein Backup wird mit einem Klick wiederhergestellt. Vorher legt die App automatisch eine Sicherheitskopie des aktuellen Stands an.
- **Automatisch archivieren:** Screenshots, die älter als 30 Tage bis 1 Jahr sind, wandern in einen Archivordner, sortiert nach Jahr und Monat. Favoriten bleiben, Notizen, Tags und OCR-Text ziehen mit um.
- **Infobereich (Tray):** Die App läuft im Hintergrund, mit allen Aufnahmearten im Menü. Optional startet sie mit Windows.
- **Updates:** Die direkt heruntergeladene Version prüft kurz nach dem Start und danach einmal am Tag, ob es auf GitHub eine neue Version gibt. Die automatische Prüfung lässt sich abschalten, „Jetzt nach Updates suchen“ prüft auf Wunsch sofort. Ein Update wird nach einer Bestätigung heruntergeladen, mit der veröffentlichten SHA-256-Prüfsumme verglichen und installiert; danach startet die App neu. Die Store-Version wird über den Microsoft Store aktualisiert.
- **Sprache:** Deutsch oder Englisch, umschaltbar unter Einstellungen → Allgemein. Beim ersten Start richtet sich die Sprache nach Windows.

## Datenschutz und Sicherheit

- Alles bleibt auf dem eigenen PC. Die einzige Verbindung nach außen ist die Update-Abfrage bei GitHub. Die Store-Version fragt nicht.
- Die Oberfläche läuft über einen lokalen Server, der nur vom eigenen PC erreichbar ist und für jeden Start einen neuen Zugangsschlüssel verwendet.
- Beim Löschen eines Screenshots werden auch das gesicherte Original, die Notiz und der erkannte Text entfernt, damit zum Beispiel unverpixelte Passwörter nicht liegen bleiben.
