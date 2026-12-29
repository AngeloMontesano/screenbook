<h1 align="center">Screenbook – Anleitung</h1>

<p align="center">
  <b>Aufnehmen. Erklären. Wiederfinden.</b><br>
  Schritt für Schritt durch die App. Alle Funktionen in Kurzform stehen in der <a href="FUNKTIONEN.md">Funktionsliste</a>.
</p>

<p align="center"><img src="img/de/demo.gif" alt="Screenbook in Aktion: im Bild suchen, sensible Daten verpixeln, beschriften" width="900"></p>

## In 60 Sekunden

| Schritt | So geht's |
|---|---|
| **1. Starten** | `Screenbook.exe` von der [Release-Seite](https://github.com/AngeloMontesano/screenbook/releases/latest) laden und doppelklicken. |
| **2. Aufnehmen** | **Druck** drücken und einen Rahmen ziehen. Das Bild ist gespeichert und liegt in der Zwischenablage. |
| **3. Wiederfinden** | Ins Suchfeld ein Wort tippen, das **im Bild** steht. |
| **4. Erklären** | Doppelklick aufs Bild, Pfeil und Nummern setzen, **Speichern**. |
| **5. Weitergeben** | **„Bild kopieren“** und mit Strg + V einfügen, oder das Bild direkt in Mail oder Chat ziehen. |

Mehr braucht es für den Alltag nicht. Alles Weitere steht unten zum Nachschlagen.

## Inhalt

1. [Installieren und starten](#1-installieren-und-starten)
2. [Erste Einrichtung](#2-erste-einrichtung)
3. [Screenshots aufnehmen](#3-screenshots-aufnehmen)
4. [Die Bibliothek](#4-die-bibliothek)
5. [Suchen, Tags, Notizen und Favoriten](#5-suchen-tags-notizen-und-favoriten)
6. [Bilder bearbeiten (Editor)](#6-bilder-bearbeiten-editor)
7. [Anleitungen erstellen (Klickfolge, Word, PDF)](#7-anleitungen-erstellen-klickfolge-word-pdf)
8. [Bilder weitergeben](#8-bilder-weitergeben)
9. [Duplikate finden und aufräumen](#9-duplikate-finden-und-aufräumen)
10. [Backup und Wiederherstellen](#10-backup-und-wiederherstellen)
11. [Updates](#11-updates)
12. [Tastenkürzel](#12-tastenkürzel)
13. [Wo liegen meine Daten?](#13-wo-liegen-meine-daten)
14. [Probleme lösen](#14-probleme-lösen)

---

## 1. Installieren und starten

### Variante A: Download von GitHub

1. Auf der [Release-Seite](https://github.com/AngeloMontesano/screenbook/releases/latest) die Datei **`Screenbook.exe`** herunterladen.
2. Die Datei an einen festen Ort legen, zum Beispiel `C:\Tools\Screenbook\`. Der Ordner „Downloads“ eignet sich nicht, weil er oft aufgeräumt wird.
3. Doppelklick auf die exe. Falls Windows SmartScreen warnt: **„Weitere Informationen“ → „Trotzdem ausführen“**. Das passiert nur bei Programmen ohne bekannte Signatur.
4. Das Dashboard öffnet sich, und unten rechts im Infobereich der Taskleiste erscheint das App-Symbol.

<p align="center"><img src="img/de/library.png" alt="Die Bibliothek mit einem ausgewählten Screenshot und seinen Details" width="860"></p>

Wer sichergehen will, dass die Datei unverändert ist, vergleicht die Prüfsumme mit der Datei `Screenbook.exe.sha256` von der Release-Seite:

```powershell
Get-FileHash .\Screenbook.exe -Algorithm SHA256
```

### Variante B: Microsoft Store

Im Store nach „Screenbook“ suchen und installieren. Updates kommen dann automatisch über den Store.

### Die App läuft im Hintergrund

Schließt man das Dashboard-Fenster, läuft die App im **Infobereich** weiter, damit die Tastenkürzel funktionieren.

- **Linksklick** auf das Symbol öffnet das Dashboard.
- **Rechtsklick** öffnet das Menü mit allen Aufnahmearten, Einstellungen, Backup und „Beenden“.

---

## 2. Erste Einrichtung

Einstellungen öffnen: Zahnrad oben rechts im Dashboard oder Rechtsklick auf das Tray-Symbol → **Einstellungen**.

### Quellen festlegen

Unter **Quellen** stehen die Ordner, deren Bilder in der Bibliothek erscheinen. Standardmäßig ist das `Bilder\Screenshots`, falls dieser Ordner existiert.

1. **„+ Ordner hinzufügen…“** klicken und einen Ordner wählen.
2. Mit dem Schalter **Unterordner** festlegen, ob Unterordner mit eingelesen werden.
3. Mit dem rechten Schalter lässt sich ein Ordner vorübergehend ausblenden, mit **✕** wird er aus der Liste entfernt. Die Dateien selbst bleiben dabei unberührt.

### Speicherort und Format für neue Aufnahmen

Unter **Aufnahme**:

- **Aufnahmen speichern in:** der Ordner für neue Screenshots. Die App trägt diesen Ordner bei der ersten Aufnahme automatisch als Quelle ein, damit neue Aufnahmen in der Bibliothek erscheinen.
- **Dateiformat:** PNG ist verlustfrei und eignet sich für Texte und Oberflächen, JPG ist kleiner und eignet sich für Fotos.
- **In die Zwischenablage kopieren:** Jede Aufnahme lässt sich sofort mit Strg + V einfügen.
- **Vorschau nach der Aufnahme zeigen:** kleine Karte mit Schnellaktionen.

### Tastenkürzel einrichten

1. In der Liste der Tastenkürzel auf ein Kürzel klicken.
2. Die gewünschte Tastenkombination drücken.
3. **Rücktaste** oder **Entf** entfernt das Kürzel, **Esc** bricht ab.

Ist ein Kürzel schon von einem anderen Programm belegt, wird es als „belegt“ markiert. Dann entweder ein anderes wählen oder das Kürzel im anderen Programm abschalten.

> [!IMPORTANT]
> **Druck-Taste unter Windows 11:** Windows öffnet mit der Druck-Taste standardmäßig das eigene Ausschneide-Tool. Damit Screenbook die Taste bekommt: **Einstellungen → Barrierefreiheit → Tastatur → „Druck-Taste zum Öffnen der Bildschirmausschnitterstellung verwenden“** ausschalten.

### Mit Windows starten

Unter **Allgemein**:

- **Mit Windows starten:** Die App läuft nach der Anmeldung im Infobereich.
- **Fenster beim Windows-Start öffnen:** Sonst wartet die App unsichtbar, bis man sie braucht.

Beides geht auch über **Mit Windows starten** im Tray-Menü; der Haken zeigt den aktuellen Stand. Wurde der Autostart der **Store-Version** in Windows selbst ausgeschaltet, lässt er sich nur dort wieder einschalten: **Einstellungen → Apps → Autostart → Screenbook**. Screenbook öffnet die Seite dann direkt.

### Texterkennung

Unter **Texterkennung (OCR)**:

- **Text in neuen Screenshots automatisch erkennen** einschalten. Damit wird die Suche nach Text im Bild möglich.
- **Sprache:** „Automatisch“ entscheidet pro Bild zwischen Deutsch und Englisch.

> [!NOTE]
> Zur Auswahl stehen nur die Sprachen, für die Windows eine Texterkennung installiert hat. Fehlt zum Beispiel Englisch, steht der Grund direkt unter der Auswahl. Nachrüsten: **Windows-Einstellungen → Zeit und Sprache → Sprache und Region → Sprache hinzufügen**, danach Screenbook neu starten.

### Sprache der Oberfläche

Die Oberfläche gibt es auf Deutsch und Englisch. Umschalten: **Einstellungen → Allgemein → „Sprache der Oberfläche“**. Die Seite lädt nach dem Speichern neu, das Tray-Menü wechselt sofort mit. Beim ersten Start richtet sich die Sprache nach Windows.

Zum Schluss **Speichern** klicken.

---

## 3. Screenshots aufnehmen

Es gibt drei Wege, eine Aufnahme zu starten:

- das **Tastenkürzel**, das am schnellsten ist und überall in Windows funktioniert
- **Rechtsklick auf das Tray-Symbol** und dann die Aufnahmeart wählen
- die Schaltfläche **„Aufnahme ▾“** oben links im Dashboard

<p align="center"><img src="img/de/capture-menu.png" alt="Das Aufnahme-Menü mit allen acht Aufnahmearten" width="330"></p>

**Esc** bricht jede Aufnahme ab.

### Bereich

1. **Druck** drücken. Der Bildschirm wird eingefroren.
2. Mit gedrückter Maustaste einen Rahmen ziehen.

   Alternativ nur **klicken**: Dann wird das Fenster oder Element unter der Maus übernommen, das gerade hervorgehoben ist.
3. Fertig. Das Bild ist gespeichert und je nach Einstellung in der Zwischenablage.

<p align="center"><img src="img/de/capture-region.png" alt="Der Auswahlrahmen über einem Diagramm, mit Größenangabe und Lupe" width="760"></p>

Am Rahmen steht die Größe in Pixeln, die Lupe an der Maus zeigt die genaue Stelle.

### Fenster

- Mit **Alt + Druck** wird sofort das **aktive** Fenster aufgenommen.
- Über das Menü wählt man das Fenster per Klick aus.

### Bildschirm

**Strg + Druck** nimmt den Bildschirm auf, auf dem die Maus steht.

### Scrollendes Fenster (lange Seiten)

Für Webseiten, lange Dokumente oder Chatverläufe, die nicht auf den Bildschirm passen.

1. **Strg + Umschalt + Druck** drücken.
2. Den Bereich markieren, der gescrollt werden soll, also zum Beispiel nur den Inhalt der Webseite ohne Browserleiste.
3. Die App scrollt zuerst ganz nach oben und dann Schritt für Schritt nach unten. Dabei nichts anfassen. Der Fortschritt wird angezeigt.
4. Am Ende entsteht ein einziges, langes Bild.

<p align="center"><img src="img/de/capture-scroll.png" alt="Die Scroll-Aufnahme läuft, die Leiste über dem Fenster zeigt den Fortschritt" width="760"></p>

Die Seite im Beispiel ist rund dreimal so hoch wie das Fenster. Heraus kommt ein einziges Bild:

<p align="center"><img src="img/de/capture-scroll-done.png" alt="Die Vorschaukarte zeigt das fertige, lange Bild" width="760"></p>

Tipps:

- Fest stehende Kopfzeilen und Menüleisten erkennt die App und nimmt sie nur einmal auf.
- Bei sehr langen Seiten endet die Aufnahme bei 32.000 Pixeln Höhe, weil der Editor größere Bilder nicht öffnen kann.
- Klappt das Zusammensetzen nicht, hilft meist ein kleinerer Bereich ohne animierte Inhalte wie Videos oder Werbung.

### Zeitverzögert

Für Menüs und Tooltips, die beim Drücken einer Taste verschwinden.

1. **Umschalt + Druck** drücken. Ein Countdown von 3, 5 oder 10 Sekunden läuft, einstellbar unter Einstellungen → Aufnahme.
2. In der Zeit das Menü öffnen.
3. Nach dem Countdown friert der Bildschirm ein, und man wählt den Bereich wie gewohnt.

### Text aufnehmen (OCR)

Für Text aus Bildern, Fehlermeldungen, PDFs oder Videos, den man nicht markieren kann.

1. **Strg + Alt + Druck** drücken.
2. Den Bereich mit dem Text markieren.
3. Der erkannte Text liegt jetzt **als Text** in der Zwischenablage und kann mit Strg + V eingefügt werden. Ein Bild wird nicht gespeichert.

<p align="center"><img src="img/de/capture-text.png" alt="Nach dem Markieren von drei Zeilen meldet Screenbook: Text kopiert, 130 Zeichen" width="760"></p>

Im Beispiel wurden die drei Zeilen unter „New“ markiert. Die Meldung unten rechts zeigt, was jetzt in der Zwischenablage liegt.

### Bildschirmvideo (GIF)

Für kurze Abläufe, die man zeigen statt beschreiben möchte.

1. Über das Menü **„Bildschirmvideo (GIF)“** wählen oder vorher in den Einstellungen ein Tastenkürzel festlegen.
2. Den Bereich markieren. Die Aufnahme startet, und eine kleine Leiste mit Zeit, **Pause**, **Fertig** und **Abbrechen** erscheint.
3. **Fertig** speichert das GIF. Die Aufnahme läuft höchstens 2 Minuten. **Esc** oder **Abbrechen** beendet sie, ohne zu speichern.

<p align="center"><img src="img/de/capture-gif.png" alt="Eine laufende GIF-Aufnahme: roter Rahmen um den Bereich, darüber die Leiste mit der Zeit" width="760"></p>

Der rote Rahmen zeigt, was aufgenommen wird. Rahmen und Leiste selbst kommen nicht ins Video. Das hier ist das GIF aus genau dieser Aufnahme, so wie Screenbook es gespeichert hat:

<p align="center"><img src="img/de/capture-gif-film.gif" alt="Das aufgenommene GIF: die Balken des Diagramms wachsen" width="560"></p>

### Nach der Aufnahme

Wenn die Vorschau eingeschaltet ist, erscheint unten rechts kurz eine Karte mit dem Bild:

<p align="center"><img src="img/de/capture-preview.png" alt="Die Vorschaukarte unten rechts mit dem gerade aufgenommenen Diagramm" width="760"></p>

Die Symbole darunter, von links nach rechts:

- **Bearbeiten** (öffnet den Editor)
- **Kopieren** (in die Zwischenablage)
- **Öffnen** (mit dem Standardprogramm)
- **Ordner** (im Explorer zeigen)
- **In Screenbook zeigen**
- **Löschen** (in den Papierkorb)

Die Karte schließt sich nach einigen Sekunden von selbst. Solange die Maus darauf steht, bleibt sie offen.

---

## 4. Die Bibliothek

### Aufbau

- **Oben:** Aufnahme-Menü, Suche, Filter nach Aufnahmemodus, **Aktualisieren** (F5), **Text erkennen** für alle Bilder ohne OCR, Hilfe und Einstellungen.
- **Links (Seitenleiste):**
  - Alle Screenshots, Mit Text (OCR), Mit Notiz, Favoriten, Duplikate
  - darunter jede Quelle einzeln, dann eine Zeitleiste nach Jahr und Monat
- **Mitte:** die Screenshots. Oberhalb kann man nach Datum, Name, Größe oder Quelle sortieren, zwischen **Kacheln** und **Liste** wechseln und mit dem Regler die Bildgröße ändern (auch mit **Strg + Mausrad**).
- **Rechts (Details):**
  - große Vorschau, Titel, Zeit, Programm, Quelle, Modus, Größe, Datei
  - Tags, Notiz, erkannter Text und Metadaten

Die Details rechts zeigen, **woher ein Bild stammt** (Programm, Fenstertitel, Quelle, Aufnahmeart) und **welcher Text darin erkannt wurde**:

<p align="center"><img src="img/de/detail.png" alt="Die Details zu einem Screenshot: Herkunft, Tags, Notiz und der erkannte Text" width="360"></p>

Der erkannte Text lässt sich mit **„Text kopieren“** übernehmen.

Wer lieber Zeilen als Kacheln mag, schaltet auf die **Liste** um:

<p align="center"><img src="img/de/list.png" alt="Die Bibliothek als Liste mit Details" width="860"></p>

### Bedienung

| Aktion | So geht's |
|---|---|
| Bild auswählen | Klick oder Pfeiltasten |
| Im Editor öffnen | Doppelklick, **Enter** oder „Bearbeiten“ |
| Mehrere auswählen | **Strg + Klick** (einzeln), **Umschalt + Klick** (Bereich), **Strg + A** (alle) |
| In den Papierkorb | **Entf** oder Papierkorb-Symbol |
| Bild kopieren | „Bild kopieren“ |
| Mit Standardprogramm öffnen | „Öffnen“ |
| Im Explorer zeigen | „Im Ordner zeigen“ |
| Dateipfad kopieren | „Pfad kopieren“ |

Gelöschte Bilder landen im **Windows-Papierkorb** und lassen sich dort wiederherstellen. Liegt ein Bild auf einem Netzlaufwerk oder USB-Stick ohne Papierkorb, löscht die App es nicht, sondern meldet das. Solche Dateien bitte bewusst im Explorer löschen.

---

## 5. Suchen, Tags, Notizen und Favoriten

### Suchen

Mit **Strg + F** in die Suche springen und lostippen. Gefunden werden Treffer in Titel, Dateipfad, Notizen, Tags **und im erkannten Text der Bilder**. So findet man zum Beispiel die Fehlermeldung von letzter Woche, auch wenn der Dateiname nichts verrät.

<p align="center"><img src="img/de/search.png" alt="Die Suche nach „weekly“ findet vier Bilder, in denen das Wort nur im Bild steht" width="860"></p>

Im Bild oben steht „weekly“ in keinem Titel. Gefunden werden die vier Screenshots, weil das Wort **im Bild** vorkommt.

**Esc** leert die Suche.

> [!TIP]
> Damit Text im Bild gefunden wird, muss er erkannt sein. Neue Bilder erkennt die App automatisch, wenn das eingeschaltet ist. Für ältere Bilder einmal oben **„Text erkennen“** klicken. Das läuft im Hintergrund, und der Fortschritt steht unten in der Statusleiste.

### Tags

1. Ein Bild auswählen.
2. Rechts unter **Tags** einen Begriff eingeben und **Enter** drücken. Bereits benutzte Tags werden vorgeschlagen.
3. Ein Tag entfernt man mit dem **✕** am Tag oder mit der Rücktaste im leeren Eingabefeld.

Für mehrere Bilder: auswählen und dann **„Tag hinzufügen“** klicken.

### Notizen

Unter **Notiz** freien Text eingeben, zum Beispiel eine Ticketnummer, den Zweck oder einen Kunden. Die Notiz wird automatisch gespeichert und ist durchsuchbar.

### Favoriten

Mit dem **☆** in den Details wird ein Bild zum Favoriten. Favoriten stehen in der Seitenleiste gesammelt und werden beim automatischen Archivieren nie verschoben.

---

## 6. Bilder bearbeiten (Editor)

Den Editor öffnet man per Doppelklick auf ein Bild, mit **Enter** oder über **„Bearbeiten“**.

### Werkzeuge

Die Werkzeuge stehen in der Leiste links, die Einstellungen des gewählten Werkzeugs rechts.

<p align="center"><img src="img/de/editor.png" alt="Der Editor mit Rahmen, Pfeil, Text, nummerierten Schritten und Textmarker" width="860"></p>

| Werkzeug | Taste | Wofür |
|---|---|---|
| Pfeil | A | Auf etwas zeigen, auch gebogen möglich |
| Rechteck / Ellipse | R / E | Bereiche einrahmen, wahlweise gefüllt |
| Linie | L | Unterstreichen, verbinden |
| Text | T | Beschriften, wahlweise mit Hintergrund |
| Nummer | N | Nummerierte Schritte (1, 2, 3 …) |
| Textmarker | H | Text hervorheben |
| Lupe | Z | Einen Ausschnitt vergrößert daneben zeigen |
| Verpixeln | X | Verpixeln oder weichzeichnen |
| Zuschneiden | C | Bild auf einen Ausschnitt verkleinern |
| Sensible Daten | D | Automatisch finden und verpixeln |
| Text kopieren | O | Text aus einem markierten Bereich in die Zwischenablage |
| Pipette | I | Farbe aus dem Bild übernehmen |

Für jedes Objekt lassen sich Farbe, Stärke, Größe und Schatten ändern. Neue Objekte übernehmen die zuletzt benutzten Werte.

### Objekte ändern

Alles, was man zeichnet, bleibt ein eigenes Objekt. Anklicken wählt es aus. Dann kann man es verschieben, an den Griffpunkten die Größe ändern, rechts die Eigenschaften anpassen oder es mit Entf löschen. Das geht auch noch **nach dem Speichern** und nach einem Neustart.

### Sensible Daten automatisch verpixeln

1. Werkzeug **Sensible Daten** (D) wählen.
2. Rechts festlegen, was gefunden werden soll:
   - E-Mail-Adressen
   - IP-Adressen
   - IBANs
   - Telefonnummern
3. **„Finden und verpixeln“** klicken. Die App erkennt den Text im Bild und legt Verpixelungen über alle Treffer.
4. **Kontrollieren!** Die Texterkennung ist gut, aber nicht perfekt. Was übersehen wurde, mit dem Werkzeug **Verpixeln** von Hand abdecken.

<p align="center"><img src="img/de/redact.png" alt="E-Mail-Adressen, Telefonnummer und IP-Adressen wurden automatisch verpixelt" width="860"></p>

> [!WARNING]
> Vor dem Weitergeben immer selbst prüfen, ob wirklich alles abgedeckt ist. Namen, Kundennummern und Ähnliches erkennt die Automatik nicht.

### Effekte

Über **„Effekte“** oben bekommt das ganze Bild Schatten, abgerundete Ecken, einen Rahmen oder eine abgerissene Kante unten. Das passt gut für Dokumentationen und Präsentationen.

### Speichern, kopieren, Original

- **Speichern** (Strg + S) überschreibt die Bilddatei mit der bearbeiteten Version. Beim **ersten** Speichern sichert die App das Original.
- **Kopieren** (Strg + C) legt das bearbeitete Bild in die Zwischenablage, ohne die Datei zu ändern.
- **„Original wiederherstellen“** setzt das Bild auf den Zustand vor der ersten Bearbeitung zurück. Alle Bearbeitungen gehen dabei verloren.
- Bearbeitete Bilder tragen in der Bibliothek den Hinweis **„bearbeitet“**.

### Weitere Bedienung

- Rückgängig mit **Strg + Z**, Wiederholen mit **Strg + Y**
- Zoomen mit **Strg + Mausrad**, Einpassen mit **Strg + 0**
- Die Leiste **„Zuletzt“** unten wechselt schnell zu einem anderen neuen Screenshot.
- **Esc** führt zurück zur Bibliothek. Bei ungespeicherten Änderungen fragt die App nach.

---

## 7. Anleitungen erstellen (Klickfolge, Word, PDF)

### Mit der Klickfolge, automatisch

Ideal für Schritt-für-Schritt-Anleitungen zu einem Programm.

1. Im Aufnahme-Menü **„Klickfolge aufnehmen (Anleitung)“** wählen. Oben erscheint eine kleine Leiste „Klickfolge: 0 Schritte“ mit **Pause**, **Fertig** und **Abbrechen**.
2. Den Ablauf ganz normal durchklicken. Jeder Klick wird ein Schritt mit:
   - Screenshot des Fensters
   - Markierung an der Klickstelle und Schrittnummer
   - automatischem Text, zum Beispiel „Klicken Sie auf **Speichern**“

   Doppelklicks und Rechtsklicks werden erkannt.

   <p align="center"><img src="img/de/capture-clicks.png" alt="Die Leiste der Klickfolge oben am Bildschirm zählt drei Schritte" width="760"></p>
3. In der Leiste auf **Fertig** klicken. Das Fenster **„Anleitung exportieren“** öffnet sich mit allen Schritten.
4. Titel eingeben und die Texte bei Bedarf anpassen. Mit den Pfeilen lässt sich die Reihenfolge ändern.
5. Als **Format** Word (.docx) oder PDF wählen und **Exportieren** klicken.

Die Leiste selbst erscheint nie auf den Screenshots. Markierung und Nummer sind normale Editor-Objekte und lassen sich später noch verschieben.

### Aus vorhandenen Screenshots

1. In der Bibliothek die Bilder in der richtigen Reihenfolge mit **Strg + Klick** auswählen.

<p align="center"><img src="img/de/multi-select.png" alt="Drei Screenshots sind ausgewählt, rechts stehen die Aktionen für die Auswahl" width="860"></p>

2. Rechts **„Als Anleitung exportieren“** klicken.
3. Zu jedem Schritt einen Text schreiben. Dieser Text wird auch als Notiz am Bild gespeichert.
4. Format wählen und **Exportieren** klicken.

<p align="center"><img src="img/de/guide.png" alt="Das Fenster „Anleitung exportieren“ mit drei Schritten" width="640"></p>

---

## 8. Bilder weitergeben

| Ziel | So geht's |
|---|---|
| In Mail, Chat, Word | **„Bild kopieren“** und dort mit Strg + V einfügen |
| Outlook, Teams, Explorer | Bild aus der Bibliothek **direkt hineinziehen** |
| Neue Outlook-Mail | **„Per Mail“**, auch für mehrere Bilder. Das geht nur mit dem **klassischen** Outlook, das neue Outlook erlaubt das Anhängen durch Programme nicht. |
| Mehrere Bilder als eins | Bilder auswählen und **„Kombinieren“** klicken (siehe unten) |
| Immer im Blick behalten | **„Anheften“** (siehe unten) |

### Kombinieren

1. Mindestens zwei Bilder auswählen und **„Kombinieren“** klicken.
2. Wählen:
   - Anordnung: nebeneinander, untereinander oder Raster
   - Abstand und Hintergrund
   - auf Wunsch gleiche Größe, Nummern und Rahmen
   - Reihenfolge und Titel
3. **„Als neues Bild speichern“** klicken (optional danach direkt im Editor öffnen) oder nur **„Kopieren“**.

<p align="center"><img src="img/de/combine.png" alt="Drei Bilder werden zu einem Bild kombiniert" width="760"></p>

### Anheften

**„Anheften“** zeigt den Screenshot als kleines Fenster, das über allen anderen schwebt, zum Beispiel als Vorlage beim Abtippen.

- Mit der Maus **verschieben**
- **Mausrad** zoomt
- **Strg + Mausrad** macht das Fenster durchsichtiger
- **Rechtsklick:** in die Zwischenablage kopieren, Originalgröße und Schließen (auch mit **Esc**)

---

## 9. Duplikate finden und aufräumen

### Duplikate

1. In der Seitenleiste **Duplikate** klicken. Die App vergleicht alle Bilder, was beim ersten Mal etwas dauern kann.
2. Gleiche Bilder werden in Gruppen angezeigt. Mit **„auch ähnliche Bilder“** werden zusätzlich Bilder gefunden, die sich nur in Kleinigkeiten unterscheiden.
3. Pro Gruppe prüfen, welche Bilder weg können, auswählen und mit **Entf** in den Papierkorb legen.

<p align="center"><img src="img/de/duplicates.png" alt="Die Duplikatsuche zeigt zwei Gruppen, das grün umrandete Bild bleibt" width="860"></p>

Ein Bild kommt nur dann in eine Gruppe, wenn es **allen** anderen Bildern darin ähnelt. Trotzdem vor dem Löschen kurz hinschauen, besonders bei „ähnlich“.

### Automatisch archivieren

Unter Einstellungen → **Aufräumen**:

1. **„Alte Screenshots automatisch archivieren“** einschalten.
2. Wählen, nach welcher Zeit archiviert wird: 30 Tage bis 1 Jahr.
3. Den **Archiv-Ordner** festlegen. Standard ist `Bilder\Screenshots-Archiv`.

Einmal am Tag wandern ältere Bilder in den Archiv-Ordner, sortiert nach `Jahr\Monat`. **Favoriten bleiben** an ihrem Platz, Notizen, Tags und erkannter Text ziehen mit um. Mit **„Jetzt aufräumen“** läuft es sofort.

> [!TIP]
> Den Archiv-Ordner als Quelle hinzufügen, wenn archivierte Bilder weiterhin in der Bibliothek erscheinen sollen.

---

## 10. Backup und Wiederherstellen

### Was wird gesichert?

Gesichert werden Einstellungen, erkannter Text (OCR), Notizen, Tags, Favoriten und das Aufnahmeprotokoll, als ZIP-Datei.

**Nicht** gesichert werden die Screenshots selbst und die Editor-Originale. Die Screenshots am besten über die normale Datensicherung mitsichern, etwa OneDrive, NAS oder externe Festplatte.

### Einrichten

Unter Einstellungen → **Backup**:

1. **„Tägliches automatisches Backup“** einschalten. Ein Backup wird nur angelegt, wenn sich seit dem letzten etwas geändert hat.
2. **Backup-Ordner** wählen. Am sichersten ist ein Ordner, der mitgesichert wird, also nicht auf derselben Platte ohne Kopie.
3. Festlegen, wie viele Backups **aufbewahrt** werden: 5 bis 90.

**„Jetzt sichern“** legt sofort ein Backup an, das geht auch über das Tray-Menü.

### Wiederherstellen

1. Einstellungen → Backup: In der Liste das gewünschte Backup suchen.
2. **„Wiederherstellen“** klicken.

Vorher sichert die App automatisch den aktuellen Stand als „vor Wiederherstellung“, ein Fehlgriff lässt sich also rückgängig machen.

---

## 11. Updates

<p align="center"><img src="img/de/settings-updates.png" alt="Einstellungen: Sprache und Updates" width="520"></p>

**GitHub-Version**

- **Automatische Prüfung:** Etwa eine Minute nach dem Start und danach einmal am Tag fragt die App bei GitHub nach, ob es eine neuere Version gibt. Abschalten lässt sich das unter **Einstellungen → Updates → „Automatisch nach Updates suchen“**.
- **Manuelle Prüfung:** **Einstellungen → Updates → „Jetzt nach Updates suchen“** oder im Tray-Menü **„Nach Updates suchen“**. Das funktioniert auch, wenn die automatische Prüfung aus ist.
- **Installieren:** Gibt es eine neue Version, erscheint eine Meldung, und im Tray-Menü steht **„Update auf Version … installieren…“**. In den Einstellungen erscheint der Knopf **„Update installieren“**. Nach der Bestätigung passiert Folgendes:
  1. Die App lädt die neue exe von der GitHub-Release-Seite.
  2. Sie vergleicht die Datei mit der SHA-256-Prüfsumme, die mit dem Release veröffentlicht ist. Stimmt sie nicht, wird nichts installiert.
  3. Sie ersetzt die alte exe durch die neue und startet neu.

  Einstellungen und Daten bleiben erhalten, weil sie nicht neben der exe liegen. Schlägt etwas fehl, läuft die bisherige Version unverändert weiter. Liegt die exe in einem schreibgeschützten Ordner, bitte die neue Version von der [Download-Seite](https://github.com/AngeloMontesano/screenbook/releases/latest) laden und von Hand ersetzen.

**Store-Version**

Sie wird vom Microsoft Store automatisch aktualisiert. Der Bereich „Updates“ zeigt dort nur die installierte Version.

Die Update-Abfrage und der Download schicken keine persönlichen Daten. Sie sind die einzigen Verbindungen der App ins Internet.

---

## 12. Tastenkürzel

Alle Kürzel stehen auch in der App: **?** oben rechts oder **F1**.

<p align="center"><img src="img/de/help.png" alt="Das Fenster „Hilfe und Info“ mit den Tastenkürzeln" width="520"></p>

### Überall in Windows (Standard, änderbar)

| Aufnahme | Kürzel |
|---|---|
| Bereich | Druck |
| Fenster | Alt + Druck |
| Bildschirm | Strg + Druck |
| Scrollendes Fenster | Strg + Umschalt + Druck |
| Zeitverzögert | Umschalt + Druck |
| Text aufnehmen (OCR) | Strg + Alt + Druck |
| Klickfolge | – (frei wählbar) |
| Bildschirmvideo (GIF) | – (frei wählbar) |
| Jede Aufnahme abbrechen | Esc |

### In der Bibliothek

| Aktion | Kürzel |
|---|---|
| Suchen | Strg + F |
| Suche leeren | Esc |
| Neu einlesen | F5 |
| Hilfe | F1 |
| Bild wechseln | Pfeiltasten |
| Im Editor öffnen | Enter |
| Alle auswählen | Strg + A |
| In den Papierkorb | Entf |
| Bildgröße | Strg + Mausrad |

### Im Editor

| Aktion | Kürzel |
|---|---|
| Pfeil / Rechteck / Ellipse / Linie | A / R / E / L |
| Text / Nummer / Textmarker | T / N / H |
| Lupe / Verpixeln / Zuschneiden | Z / X / C |
| Sensible Daten / Text kopieren / Pipette | D / O / I |
| Rückgängig / Wiederholen | Strg + Z / Strg + Y |
| Speichern / Bild kopieren | Strg + S / Strg + C |
| Zoom / Einpassen | Strg + Mausrad / Strg + 0 |
| Zurück zur Bibliothek | Esc |

---

## 13. Wo liegen meine Daten?

| Was | Wo |
|---|---|
| Screenshots | in den Ordnern, die du festgelegt hast (Standard: `Bilder\Screenshots`) |
| Einstellungen, OCR-Text, Notizen, Tags | `%APPDATA%\Screenbook` |
| Vorschaubilder, Editor-Originale, Fehlerprotokoll | `%LOCALAPPDATA%\Screenbook` |
| Backups | GitHub-Version: `%APPDATA%\Screenbook\backups`. Store-Version: `Dokumente\Screenbook\Backups`. Beides lässt sich ändern. |

Die genauen Pfade stehen auch unter **Hilfe und Info** (F1) im Abschnitt „System“.

> [!NOTE]
> Bis Version 1.2 hieß die Datei `ScreenshotDashboard.exe` und die Ordner hießen `%APPDATA%\ScreenshotDashboard` und `%LOCALAPPDATA%\ScreenshotDashboard`. Beim ersten Start ab Version 1.3 zieht Screenbook beide Ordner unter den neuen Namen um und benennt sich selbst in `Screenbook.exe` um. Autostart, Verknüpfungen auf dem Desktop und im Startmenü und alte Backups werden übernommen. Ein an die Taskleiste angeheftetes Symbol einmal lösen und neu anheften.

> [!NOTE]
> In der **Store-Version** verwaltet Windows die AppData-Ordner der App selbst und löscht sie bei der Deinstallation. Deshalb liegen dort die Backups standardmäßig unter „Dokumente“.

**Ganz entfernen (GitHub-Version):**

1. App über das Tray-Menü beenden.
2. „Mit Windows starten“ vorher ausschalten, falls aktiv.
3. Die exe löschen.
4. Die beiden Ordner oben löschen, wenn auch die Daten weg sollen.

Die Screenshots selbst bleiben dabei erhalten.

---

## 14. Probleme lösen

**Ein Tastenkürzel funktioniert nicht.**
Ein anderes Programm belegt es, zum Beispiel das Windows-Ausschneide-Tool, OneDrive, Teams oder ein anderes Screenshot-Programm. In den Einstellungen steht dann „belegt“ am Kürzel.

- Ein anderes Kürzel wählen oder es im anderen Programm abschalten.
- Für die Druck-Taste siehe den Hinweis in [Abschnitt 2](#tastenkürzel-einrichten).

**„Per Mail“ meldet, Outlook sei nicht installiert.**
Die Funktion braucht das **klassische** Outlook. Mit dem neuen Outlook stattdessen das Bild hineinziehen oder kopieren und einfügen.

**Die Suche findet Text im Bild nicht.**
Das Bild hat noch keinen erkannten Text: In den Details steht „Noch kein Text erkannt“. Rechts **„Text erkennen“** klicken oder oben für alle Bilder. Sehr kleine oder unscharfe Schrift erkennt Windows teilweise nicht.

**Die Texterkennung ist nicht verfügbar.**
Windows braucht für Deutsch oder Englisch das passende Sprachpaket mit Texterkennung. Unter **Einstellungen → Zeit und Sprache → Sprache und Region** die Sprache hinzufügen oder in ihren Sprachoptionen die Texterkennung nachinstallieren. Den genauen Grund nennt die App unter Einstellungen → Texterkennung.

**Ein Bild lässt sich nicht im Editor öffnen.**

- **GIF-Videos** kann der Editor nicht bearbeiten.
- Bilder über **32.000 Pixel** Kantenlänge sind für den Editor zu groß.

**Löschen meldet „liegt auf einem Netz- oder Wechsellaufwerk ohne Papierkorb“.**
Absicht: Dort würde Windows endgültig löschen. Die Datei bitte bewusst im Explorer löschen.

**Das Dashboard-Fenster öffnet sich nicht.**
Das Dashboard nutzt Microsoft Edge, das unter Windows 10 und 11 vorinstalliert ist. Hilfe kann sein:

- Linksklick auf das Tray-Symbol
- App über das Tray-Menü beenden und neu starten

**Die Scroll-Aufnahme setzt das Bild falsch zusammen.**
Einen kleineren Bereich ohne Videos, Animationen oder Werbung wählen und während der Aufnahme Maus und Tastatur nicht benutzen.

**Fehler melden:**

1. Unter [Issues auf GitHub](https://github.com/AngeloMontesano/screenbook/issues) ein neues Issue anlegen.
2. Beschreiben, was passiert ist, und die Version aus **Hilfe und Info** angeben.
3. Hilfreich ist oft der Inhalt von `%LOCALAPPDATA%\Screenbook\error.log`. Bitte vorher prüfen, dass darin nichts Privates steht.

---

Die Bilder in dieser Anleitung zeigen erfundene Beispieldaten. Die Bilder der Aufnahmefenster stammen von einem echten Windows-Desktop.
