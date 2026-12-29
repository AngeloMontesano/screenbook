// User interface language. The page is written in German; for English every text that reaches the
// screen is looked up here: fixed texts in DICT, texts with numbers or names in PATTERNS.
// A text without an entry simply stays German.
(function () {
  'use strict';
  const lang = document.documentElement.lang === 'en' ? 'en' : 'de';
  const I18N = window.I18N = { lang, locale: lang === 'en' ? 'en-GB' : 'de-DE', t: (s) => s };
  if (lang !== 'en') return;

  const DICT = {
    // Toolbar
    'Aufnahme': 'Capture', 'Neue Aufnahme': 'New capture',
    'Bereich': 'Region', 'Fenster': 'Window', 'Bildschirm': 'Screen', 'Scrollendes Fenster': 'Scrolling window',
    'Zeitverzögert': 'Delayed', 'Text aufnehmen (OCR)': 'Capture text (OCR)',
    'Klickfolge aufnehmen (Anleitung)': 'Record click sequence (guide)', 'Bildschirmvideo (GIF)': 'Screen video (GIF)',
    'Titel, Text im Bild, Pfad suchen... (Strg+F)': 'Search title, text in image, path... (Ctrl+F)',
    'Alle Modi': 'All modes', 'Aktualisieren': 'Refresh', 'Alle Quellen neu einlesen (F5)': 'Rescan all sources (F5)',
    'Text erkennen': 'Recognise text', 'Text in allen Screenshots ohne OCR erkennen': 'Recognise text in all screenshots without OCR',
    'Erkennung stoppen': 'Stop recognition', 'Hilfe und Info': 'Help and about', 'Einstellungen': 'Settings',
    // Sort bar
    'Datum': 'Date', 'Name': 'Name', 'Größe': 'Size', 'Quelle': 'Source', 'Kacheln': 'Tiles', 'Liste mit Details': 'List with details',
    'Bildgröße (Strg + Mausrad)': 'Image size (Ctrl + mouse wheel)', 'Screenshots werden geladen...': 'Loading screenshots...',
    // Sidebar
    'Bibliothek': 'Library', 'Alle Screenshots': 'All screenshots', 'Mit Text (OCR)': 'With text (OCR)', 'Mit Notiz': 'With note',
    'Favoriten': 'Favourites', 'Duplikate': 'Duplicates', 'Gleiche oder fast gleiche Screenshots finden': 'Find identical or nearly identical screenshots',
    'Quellen': 'Sources', 'Ordner hinzufügen...': 'Add folder...', 'Nach Datum': 'By date', 'Weniger anzeigen': 'Show less',
    'Januar': 'January', 'Februar': 'February', 'März': 'March', 'Mai': 'May', 'Juni': 'June', 'Juli': 'July',
    'Oktober': 'October', 'Dezember': 'December',
    // Library
    'Keine Screenshots passen zum aktuellen Filter': 'No screenshots match the current filter',
    'In deinen Quellen wurden noch keine Screenshots gefunden': 'No screenshots were found in your sources yet',
    'Keine Quellen eingerichtet. In den Einstellungen einen Ordner hinzufügen.': 'No sources set up. Add a folder in the settings.',
    'Text erkannt': 'Text recognised', 'Favorit': 'Favourite', 'bearbeitet': 'edited', 'unbekannt': 'unknown',
    'Scrollend': 'Scrolling', 'Datei': 'File', 'GIF-Video': 'GIF video', 'Kombiniert': 'Combined', 'Klickfolge': 'Click sequence',
    'Zusammengesetzt aus': 'Combined from', 'Dauer': 'Duration', 'Fenstertitel': 'Window title', 'Programm': 'Program',
    'Prozess': 'Process', 'Dateiname': 'File name', 'Ordner': 'Folder',
    // Duplicates
    'Suche läuft... Beim ersten Mal dauert das etwas.': 'Searching... The first time takes a while.',
    'Noch nicht gesucht.': 'Not searched yet.', 'Keine Duplikate gefunden.': 'No duplicates found.',
    'auch ähnliche Bilder': 'similar images too', 'Doppelte markieren': 'Select duplicates', 'Neu suchen': 'Search again',
    // Detail panel
    'Screenshot auswählen, um Details zu sehen': 'Select a screenshot to see its details',
    'Als Anleitung exportieren': 'Export as guide', 'Kombinieren': 'Combine',
    'Mehrere Screenshots zu einem Bild zusammensetzen': 'Put several screenshots together into one image',
    'Per Mail': 'By mail', 'Tag hinzufügen': 'Add tag', 'In den Papierkorb': 'To the recycle bin', 'Auswahl aufheben': 'Clear selection',
    'Strg+Klick wählt einzelne Bilder, Umschalt+Klick einen Bereich, Strg+A alle. Entf löscht die Auswahl. Für eine Anleitung einfach die Schritte nacheinander markieren.':
      'Ctrl+click selects single images, Shift+click a range, Ctrl+A all. Del deletes the selection. For a guide simply select the steps one after the other.',
    'Titel': 'Title', 'Zeit': 'Time', 'Modus': 'Mode',
    'Bearbeiten': 'Edit', 'Im Editor bearbeiten (Enter)': 'Edit in the editor (Enter)', 'Bild kopieren': 'Copy image',
    'Bild in die Zwischenablage': 'Copy the image to the clipboard', 'Neue Outlook-Mail mit diesem Bild': 'New Outlook mail with this image',
    'Anheften': 'Pin', 'Als schwebendes Fenster anheften': 'Pin as a floating window', 'In den Papierkorb (Entf)': 'To the recycle bin (Del)',
    'Öffnen': 'Open', 'Im Ordner zeigen': 'Show in folder', 'Pfad kopieren': 'Copy path',
    'Tag hinzufügen + Enter': 'Add tag + Enter', 'Notiz': 'Note',
    'Notiz zu diesem Screenshot, z. B. Ticketnummer, Zweck, Kontext…': 'Note on this screenshot, e.g. ticket number, purpose, context…',
    'Text im Bild (OCR)': 'Text in image (OCR)', 'Noch kein Text erkannt': 'No text recognised yet', 'Text kopieren': 'Copy text',
    'Text wird erkannt...': 'Recognising text...', 'In diesem Bild wurde kein Text gefunden': 'No text was found in this image',
    'Wird erkannt...': 'Recognising...', 'Erneut erkennen': 'Recognise again', 'Metadaten': 'Metadata',
    'Bereit': 'Ready', 'Quellen werden eingelesen...': 'Scanning sources...',
    'Keine Verbindung zu Screenbook. Läuft die App noch im Infobereich?': 'No connection to Screenbook. Is the app still running in the notification area?',
    'Gespeichert': 'Saved', 'Speichern fehlgeschlagen': 'Saving failed', 'Bild kopiert': 'Image copied',
    'Outlook-Mail geöffnet': 'Outlook mail opened', 'Pfad kopiert': 'Path copied', 'Text kopiert': 'Text copied',
    'Quellen werden neu eingelesen...': 'Rescanning sources...',
    // Guide export
    'Anleitung exportieren': 'Export guide', 'Schließen': 'Close', 'Format': 'Format',
    'Reihenfolge mit den Pfeilen ändern. Der Text unter jedem Schritt wird auch als Notiz am Screenshot gespeichert.':
      'Change the order with the arrows. The text under each step is also saved as a note on the screenshot.',
    'Abbrechen': 'Cancel', 'Exportieren': 'Export', 'Wird erstellt...': 'Creating...',
    'Wird in Dokumente\\Screenshot-Anleitungen gespeichert': 'Saved to Documents\\Screenshot-Anleitungen',
    'Was passiert in diesem Schritt?': 'What happens in this step?', 'Im Editor anpassen': 'Adjust in the editor',
    'Nach oben': 'Move up', 'Nach unten': 'Move down', 'Schritt entfernen': 'Remove step',
    // Combine
    'Bilder kombinieren': 'Combine images', 'Anordnung': 'Layout', 'Nebeneinander': 'Side by side', 'Untereinander': 'Stacked',
    'Raster': 'Grid', 'Abstand': 'Spacing', 'Hintergrund': 'Background', 'Weiß': 'White', 'Hellgrau': 'Light grey', 'Dunkel': 'Dark',
    'Transparent': 'Transparent', 'Gleich groß machen': 'Make the same size', 'Nummern einblenden': 'Show numbers',
    'Rahmen um jedes Bild': 'Border around each image', 'Reihenfolge': 'Order', 'danach im Editor öffnen': 'then open in the editor',
    'Kopieren': 'Copy', 'Als neues Bild speichern': 'Save as new image', 'Speichert...': 'Saving...',
    'Nach vorne': 'Bring forward', 'Nach hinten': 'Send backward',
    'Für das Kombinieren mindestens zwei Bilder markieren (keine GIFs)': 'Select at least two images to combine (no GIFs)',
    'Höchstens 12 Bilder auf einmal kombinieren': 'Combine at most 12 images at once', 'Bilder werden geladen...': 'Loading images...',
    'Kombiniertes Bild gespeichert': 'Combined image saved',
    'Kombiniertes Bild in die Zwischenablage kopiert': 'Combined image copied to the clipboard', 'Bild zu groß': 'Image too large',
    // Help
    'Entwickler': 'Developer', 'Tastenkürzel (überall in Windows)': 'Shortcuts (anywhere in Windows)', 'Im Editor': 'In the editor',
    'Pfeil / Rechteck / Ellipse / Linie': 'Arrow / rectangle / ellipse / line', 'Text / Nummer / Textmarker': 'Text / number / highlighter',
    'Lupe / Verpixeln / Zuschneiden': 'Magnifier / pixelate / crop',
    'Sensible Daten / Text kopieren / Pipette': 'Sensitive data / copy text / colour picker',
    'Rückgängig / Wiederholen': 'Undo / redo', 'Speichern / Bild kopieren': 'Save / copy image', 'Zoom / Einpassen': 'Zoom / fit',
    'Zurück zur Bibliothek': 'Back to the library', 'Tipps': 'Tips', 'System': 'System', 'nicht belegt': 'not assigned',
    'Strg + Z / Strg + Y': 'Ctrl + Z / Ctrl + Y', 'Strg + S / Strg + C': 'Ctrl + S / Ctrl + C',
    'Strg + Mausrad / Strg + 0': 'Ctrl + mouse wheel / Ctrl + 0',
    'Daten und Sicherungen': 'Data and backups', 'Laufzeit': 'Runtime',
    'Bereich, zeitverzögert': 'Region, delayed', 'Fenster (aktives Fenster)': 'Window (active window)',
    'Bildschirm (Monitor mit Mauszeiger)': 'Screen (monitor with the mouse pointer)',
    'Klickfolge starten / beenden': 'Start / finish click sequence', 'Bildschirmvideo (GIF) starten / beenden': 'Start / finish screen video (GIF)',
    // Settings
    'PNG-, JPG-, BMP-, GIF- und TIFF-Dateien aus diesen Ordnern erscheinen in der Bibliothek.':
      'PNG, JPG, BMP, GIF and TIFF files from these folders appear in the library.',
    'Aufnahmen speichern in': 'Save captures to', 'Ändern...': 'Change...', 'Dateiformat': 'File format',
    'PNG (verlustfrei)': 'PNG (lossless)', 'JPG (kleiner)': 'JPG (smaller)',
    'Verzögerung für „Zeitverzögert“': 'Delay for “Delayed”',
    'In die Zwischenablage kopieren': 'Copy to the clipboard',
    'Jede Aufnahme liegt auch in der Zwischenablage, bereit zum Einfügen': 'Every capture is also on the clipboard, ready to paste',
    'Vorschau nach der Aufnahme zeigen': 'Show a preview after the capture',
    'Gilt beim Kopieren. Die gespeicherte Datei bleibt ohne Effekte.': 'Applies when copying. The saved file stays without effects.',
    'Effekte beim Kopieren': 'Effects when copying', 'Unten rechts': 'Bottom right', 'Rundum': 'All around',
    'Unten rechts lässt das Bild oben und links bündig': 'Bottom right keeps the image flush at the top and left',
    'Gilt für jedes Kopieren in die Zwischenablage (nach der Aufnahme, „Bild kopieren“, Vorschau, angeheftete Bilder). Die gespeicherte Datei bleibt ohne Effekte. Im Editor kann jedes Bild eigene Effekte bekommen.':
      'Applies to every copy to the clipboard (after a capture, “Copy image”, preview, pinned images). The saved file stays without effects. In the editor each image can get effects of its own.',
    'Als Standard für alle Kopien': 'Use as default for all copies', 'Als Standard gespeichert': 'Saved as default',
    'Kleine Karte mit Kopieren, Öffnen, Ordner und Löschen': 'Small card with copy, open, folder and delete',
    'Tastenkürzel anklicken und neue Tastenkombination drücken. Rücktaste entfernt das Kürzel. Ein Kürzel, das schon ein anderes Programm belegt, kann nicht registriert werden.':
      'Click a shortcut and press the new key combination. Backspace removes the shortcut. A shortcut that another program already uses cannot be registered.',
    'Keins': 'None', 'Tasten drücken...': 'Press keys...',
    'Texterkennung (OCR)': 'Text recognition (OCR)',
    'Text in neuen Screenshots automatisch erkennen': 'Recognise text in new screenshots automatically',
    'Sprache': 'Language',
    '„Automatisch“ erkennt je Bild, ob der Text deutsch oder englisch ist. Gilt für neu erkannte Bilder.':
      '“Automatic” detects per image whether the text is German or English. Applies to newly recognised images.',
    'Automatisch': 'Automatic', 'Manuell': 'Manual', 'Vor Wiederherstellung': 'Before restore',
    'Tägliches automatisches Backup': 'Daily automatic backup',
    'Einstellungen, OCR-Text, Notizen und Tags als eine ZIP-Datei, nur wenn sich etwas geändert hat':
      'Settings, OCR text, notes and tags as one ZIP file, only when something has changed',
    'Backup-Ordner': 'Backup folder', 'Aufbewahren': 'Keep', 'Jetzt sichern': 'Back up now', 'Backup-Ordner öffnen': 'Open backup folder',
    'Wird gesichert...': 'Backing up...', 'Wiederherstellen': 'Restore', 'Noch keine Backups': 'No backups yet',
    'Backup wiederhergestellt': 'Backup restored',
    'Aufräumen': 'Clean-up', 'Alte Screenshots automatisch archivieren': 'Archive old screenshots automatically',
    'Einmal am Tag. Favoriten bleiben, Notizen, Tags und OCR-Text ziehen mit um.':
      'Once a day. Favourites stay; notes, tags and OCR text move along.',
    'Archivieren nach': 'Archive after', '6 Monaten': '6 months', '1 Jahr': '1 year', 'Archiv-Ordner': 'Archive folder',
    'Jetzt aufräumen': 'Clean up now', 'Nichts zu archivieren.': 'Nothing to archive.', 'Wird archiviert...': 'Archiving...',
    'Allgemein': 'General', 'Mit Windows starten': 'Start with Windows',
    'Läuft im Infobereich der Taskleiste': 'Runs in the notification area of the taskbar',
    'Eingeschaltet. Lässt sich nur in den Windows-Einstellungen ändern.': 'On. Can only be changed in the Windows settings.',
    'Ausgeschaltet. Lässt sich nur in den Windows-Einstellungen ändern.': 'Off. Can only be changed in the Windows settings.',
    'Windows-Einstellungen': 'Windows settings',
    'Fenster beim Windows-Start öffnen': 'Open the window when Windows starts',
    'Sonst wartet die App im Infobereich': 'Otherwise the app waits in the notification area',
    'Sprache der Oberfläche': 'Interface language', 'Deutsch oder Englisch. Die Seite lädt nach dem Speichern neu.': 'German or English. The page reloads after saving.',
    'Speichern': 'Save', 'Unterordner': 'Subfolders', 'Unterordner einbeziehen': 'Include subfolders',
    'Diesen Ordner anzeigen': 'Show this folder', 'Ordner entfernen': 'Remove folder',
    'Einstellungen gespeichert. Quellen werden neu eingelesen...': 'Settings saved. Rescanning sources...',
    // Updates
    'Automatisch nach Updates suchen': 'Check for updates automatically',
    'Kurz nach dem Start und danach einmal am Tag. Installiert wird erst nach deiner Bestätigung.':
      'Shortly after start and then once a day. Nothing is installed without your confirmation.',
    'Jetzt nach Updates suchen': 'Check for updates now', 'Update installieren': 'Install update',
    'Download-Seite öffnen': 'Open download page', 'Suche nach Updates...': 'Checking for updates...',
    'Update wird heruntergeladen und installiert...': 'Downloading and installing the update...',
    'Update installiert. Screenbook startet neu...': 'Update installed. Screenbook is restarting...',
    // Editor
    'Auswählen und verschieben': 'Select and move', 'Pfeil': 'Arrow', 'Rechteck': 'Rectangle', 'Linie': 'Line',
    'Nummer / Schritt': 'Number / step', 'Textmarker': 'Highlighter', 'Lupe': 'Magnifier',
    'Verpixeln / Weichzeichnen': 'Pixelate / blur', 'Zuschneiden': 'Crop', 'Sensible Daten schwärzen': 'Redact sensitive data',
    'Text erkennen und kopieren': 'Recognise and copy text', 'Farbpipette': 'Colour picker',
    'E-Mail-Adressen': 'E-mail addresses', 'IP-Adressen': 'IP addresses', 'Telefonnummern': 'Phone numbers',
    'Zurück zur Bibliothek (Esc)': 'Back to the library (Esc)', 'Original wiederherstellen': 'Restore original',
    'Rückgängig (Strg+Z)': 'Undo (Ctrl+Z)', 'Wiederholen (Strg+Y)': 'Redo (Ctrl+Y)', 'Verkleinern (Strg+-)': 'Zoom out (Ctrl+-)',
    'Einpassen (Strg+0)': 'Fit (Ctrl+0)', 'Vergrößern (Strg++)': 'Zoom in (Ctrl++)',
    'Schatten, Rand, runde Ecken, abgerissene Kante': 'Shadow, border, rounded corners, torn edge', 'Effekte': 'Effects',
    'In die Zwischenablage (Strg+C)': 'Copy to the clipboard (Ctrl+C)', 'Speichern (Strg+S)': 'Save (Ctrl+S)',
    'Beschriftung ausblenden': 'Hide labels', 'Beschriftung einblenden': 'Show labels',
    'Ungespeicherte Änderungen verwerfen?': 'Discard unsaved changes?',
    'GIF-Videos lassen sich nicht im Editor bearbeiten': 'GIF videos cannot be edited in the editor',
    'Bild konnte nicht geladen werden': 'The image could not be loaded',
    'Das Bild ist zu groß für den Editor (max. 32.000 Pixel Kantenlänge)': 'The image is too large for the editor (max. 32,000 pixels per side)',
    'Erkennt den Text im Bild und verpixelt die gewählten Daten automatisch. Danach lässt sich jede Stelle einzeln anpassen oder mit Strg+Z zurücknehmen.':
      'Recognises the text in the image and pixelates the selected data automatically. Afterwards every spot can be adjusted or undone with Ctrl+Z.',
    'Finden und verpixeln': 'Find and pixelate', 'Ins Bild klicken: Der Farbwert wird als HEX kopiert.': 'Click into the image: the colour value is copied as HEX.',
    'Als Zeichenfarbe verwenden': 'Use as drawing colour', 'HEX kopieren': 'Copy HEX', 'RGB kopieren': 'Copy RGB', 'Zuletzt': 'Recent',
    'Rahmen um den Text ziehen. Der erkannte Text landet sofort in der Zwischenablage und lässt sich hier noch korrigieren.':
      'Drag a frame around the text. The recognised text goes straight to the clipboard and can still be corrected here.',
    'Noch kein Bereich gewählt': 'No area selected yet', 'Ganzes Bild': 'Whole image',
    'Bereich aufziehen, an den Ecken anpassen und mit Enter übernehmen.': 'Drag an area, adjust it at the corners and apply with Enter.',
    'Zuschnitt entfernen': 'Remove crop',
    'Objekt anklicken, um es zu verschieben, in der Größe zu ändern oder zu löschen. Text per Doppelklick bearbeiten.':
      'Click an object to move, resize or delete it. Double-click text to edit it.',
    'Rahmen und Effekte': 'Frame and effects', 'Gilt für das gespeicherte und kopierte Bild.': 'Applies to the saved and copied image.',
    'Schatten': 'Shadow', 'Abgerundete Ecken': 'Rounded corners', 'Rand': 'Border', 'Abgerissene Kante unten': 'Torn bottom edge',
    'Tasten: A Pfeil, R Rechteck, E Ellipse, L Linie, T Text, N Nummer, H Marker, Z Lupe, X Verpixeln, C Zuschneiden, O Text kopieren, I Pipette.':
      'Keys: A arrow, R rectangle, E ellipse, L line, T text, N number, H highlighter, Z magnifier, X pixelate, C crop, O copy text, I colour picker.',
    'Farbe': 'Colour', 'Linienstärke': 'Line width', 'Vergrößerung': 'Magnification',
    'Kleinen Kreis über die Stelle ziehen. Die Lupe lässt sich am Mittelpunkt verschieben und am Rand vergrößern.':
      'Drag a small circle over the spot. The magnifier can be moved at its centre and enlarged at its edge.',
    'Schriftgröße': 'Font size', 'Nummer': 'Number', 'Art': 'Type', 'Verpixeln': 'Pixelate', 'Weichzeichnen': 'Blur',
    'Stärke': 'Strength', 'Füllung': 'Fill', 'Gebogen': 'Curved', 'Löschen (Entf)': 'Delete (Del)',
    'Alles Gefundene ist schon verpixelt.': 'Everything found is already pixelated.', 'Keine passenden Daten gefunden.': 'No matching data found.',
    'In diesem Bereich wurde kein Text erkannt': 'No text was recognised in this area',
    'Bild konnte nicht erzeugt werden': 'The image could not be created', 'In die Zwischenablage kopiert': 'Copied to the clipboard',
    'Das Original wiederherstellen? Alle Bearbeitungen an diesem Bild gehen verloren.': 'Restore the original? All edits to this image will be lost.',
    'Original wiederhergestellt': 'Original restored',
  };

  // Elements whose content mixes text and markup are replaced as a whole.
  const HTML = {
    '#helpModal .help-tips':
      '<li><b>Esc</b> cancels any running capture.</li>' +
      '<li>Change the image size in the library with the slider at the top right or <b>Ctrl + mouse wheel</b>; next to it tiles or list.</li>' +
      '<li><b>Ctrl + click</b> and <b>Shift + click</b> select several images, <b>Del</b> moves them to the recycle bin.</li>' +
      '<li><b>Double-click</b> opens an image in the editor. The original is kept and can be restored.</li>' +
      '<li>Images can be <b>dragged</b> straight from the library into Outlook, Teams or Explorer.</li>' +
      '<li>The search also finds text <b>inside</b> the images (OCR), notes and tags.</li>' +
      '<li>The <b>click sequence</b> turns several clicks into a guide as Word or PDF.</li>',
  };

  const NOUNS = {
    'Duplikatsuche': 'Duplicate search', 'Löschen': 'Deleting', 'Texterkennung': 'Text recognition', 'Kopieren': 'Copying',
    'Mail': 'Mail', 'Anheften': 'Pinning', 'Export': 'Export', 'Speichern': 'Saving', 'Wiederherstellen': 'Restoring',
    'Backup': 'Backup', 'Aufnahme': 'Capture', 'Ordnerauswahl': 'Folder selection', 'Prüfung': 'Check', 'Update': 'Update',
  };
  const KEYS = { 'Druck': 'PrtSc', 'Strg': 'Ctrl', 'Umschalt': 'Shift', 'Leertaste': 'Space', 'Entf': 'Del', 'Einfg': 'Ins',
    'Pos1': 'Home', 'Ende': 'End', 'Bild auf': 'PgUp', 'Bild ab': 'PgDn' };
  const s = (n, one, many) => (String(n) === '1' ? one : many);

  const PATTERNS = [
    [/^Fehler: ([\s\S]*)$/, (m) => `Error: ${t(m[1])}`],
    [/^(Fehlgeschlagen|Prüfung fehlgeschlagen): ([\s\S]*)$/, (m) => `${m[1] === 'Fehlgeschlagen' ? 'Failed' : 'Check failed'}: ${m[2]}`],
    [/^([A-ZÄÖÜ][\wäöüß-]*) fehlgeschlagen: ([\s\S]*)$/, (m) => `${NOUNS[m[1]] || m[1]} failed: ${m[2]}`],
    [/^Alle (\d+) Apps anzeigen$/, (m) => `Show all ${m[1]} apps`],
    [/^(\d+) Grupp(?:e|en) gefunden, (\d+) Bild(?: ist|er sind) doppelt\. Grün umrandet bleibt\.$/,
      (m) => `${m[1]} ${s(m[1], 'group', 'groups')} found, ${m[2]} ${s(m[2], 'image is a duplicate', 'images are duplicates')}. The one framed in green stays.`],
    [/^Gruppe (\d+) · (\d+) Bilder$/, (m) => `Group ${m[1]} · ${m[2]} images`],
    [/^(\d+) Screenshots ausgewählt$/, (m) => `${m[1]} screenshots selected`],
    [/^„([\s\S]*)“ in den Papierkorb verschieben\?$/, (m) => `Move “${m[1]}” to the recycle bin?`],
    [/^(\d+) Screenshots in den Papierkorb verschieben\?$/, (m) => `Move ${m[1]} screenshots to the recycle bin?`],
    [/^(\d+) gelöscht, (\d+) fehlgeschlagen \(([\s\S]*)\)$/, (m) => `${m[1]} deleted, ${m[2]} failed (${m[3]})`],
    [/^(\d+) Screenshots? in den Papierkorb verschoben$/, (m) => `${m[1]} ${s(m[1], 'screenshot', 'screenshots')} moved to the recycle bin`],
    [/^(\d+) von (\d+) Screenshots$/, (m) => `${m[1]} of ${m[2]} screenshots`],
    [/^(\d+) Einträge$/, (m) => `${m[1]} entries`],
    [/^OCR nicht verfügbar: ([\s\S]*)$/, (m) => `OCR not available: ${m[1]}`],
    [/^OCR: automatisch( \(.*\))?$/, (m) => `OCR: automatic${m[1] || ''}`],
    [/^Öffnen nicht möglich: ([\s\S]*)$/, (m) => `Cannot open: ${m[1]}`],
    [/^Bearbeiten nicht möglich: ([\s\S]*)$/, (m) => `Cannot edit: ${m[1]}`],
    [/^Tags konnten nicht gespeichert werden: ([\s\S]*)$/, (m) => `The tags could not be saved: ${m[1]}`],
    [/^Favorit konnte nicht gesetzt werden: ([\s\S]*)$/, (m) => `The favourite could not be set: ${m[1]}`],
    [/^Tag für (\d+) Screenshots:$/, (m) => `Tag for ${m[1]} screenshots:`],
    [/^Tag „([\s\S]*)“ hinzugefügt$/, (m) => `Tag “${m[1]}” added`],
    [/^Anleitung erstellt: ([\s\S]*)$/, (m) => `Guide created: ${m[1]}`],
    [/^Ordner kann nicht geöffnet werden: ([\s\S]*)$/, (m) => `The folder cannot be opened: ${m[1]}`],
    [/^Bild konnte nicht geladen werden: ([\s\S]*)$/, (m) => `The image could not be loaded: ${m[1]}`],
    [/^Version (\S+) · Build vom ([\s\S]*)$/, (m) => `Version ${m[1]} · built ${m[2]}`],
    [/^Infos nicht verfügbar: ([\s\S]*)$/, (m) => `Information not available: ${m[1]}`],
    [/^Zeitverzögert \((\d+) s\)$/, (m) => `Delayed (${m[1]} s)`],
    [/^Einstellungen konnten nicht geladen werden: ([\s\S]*)$/, (m) => `The settings could not be loaded: ${m[1]}`],
    [/^Noch keine Backups – letzter Versuch fehlgeschlagen: ([\s\S]*)$/, (m) => `No backups yet – the last attempt failed: ${m[1]}`],
    [/^\+ (\d+) ältere im Backup-Ordner$/, (m) => `+ ${m[1]} older ones in the backup folder`],
    [/^Backup vom ([\s\S]*?) wiederherstellen\?\s+Deine aktuellen[\s\S]*$/,
      (m) => `Restore the backup from ${m[1]}?\n\nYour current settings and the OCR text are replaced by the backup. A safety copy of the current state is made automatically first.`],
    [/^(\d+) Screenshots \(([^)]*)\) sind älter als (\d+) Tage und keine Favoriten\.\s+Sie werden nach „([\s\S]*)“ verschoben[\s\S]*$/,
      (m) => `${m[1]} screenshots (${m[2]}) are older than ${m[3]} days and not favourites.\n\nThey are moved to “${m[4]}” (not deleted) and no longer appear in the library afterwards.`],
    [/^(\d+) Screenshots archiviert\.$/, (m) => `${m[1]} screenshots archived.`],
    [/^(\d+) Sekunden$/, (m) => `${m[1]} seconds`],
    [/^(\d+) Tagen$/, (m) => `${m[1]} days`],
    [/^die letzten (\d+)$/, (m) => `the last ${m[1]}`],
    [/^Nutzt die Windows-Texterkennung( \(.*\))?\. Läuft im Hintergrund\.$/, (m) => `Uses Windows text recognition${m[1] || ''}. Runs in the background.`],
    [/^Für (Englisch|Deutsch) ist in Windows keine Texterkennung installiert\.[\s\S]*$/,
      (m) => `Windows has no text recognition installed for ${m[1] === 'Englisch' ? 'English' : 'German'}. To add it: Windows Settings → Time & language → Language & region → Add a language, then restart Screenbook.`],
    [/^Installierte Version (\S+)$/, (m) => `Installed version ${m[1]}`],
    [/^Installierte Version (\S+)\. Updates kommen über den Microsoft Store\.$/, (m) => `Installed version ${m[1]}. Updates come through the Microsoft Store.`],
    [/^Version (\S+) ist verfügbar\.$/, (m) => `Version ${m[1]} is available.`],
    [/^Screenbook ist aktuell \(Version (\S+)\)\.$/, (m) => `Screenbook is up to date (version ${m[1]}).`],
    [/^Version (\S+) jetzt installieren\? Screenbook startet danach neu\.$/, (m) => `Install version ${m[1]} now? Screenbook restarts afterwards.`],
    [/^([\s\S]+) \(ausgewählt\)$/, (m) => `${t(m[1])} (selected)`],
    [/^([\s\S]+) kopiert$/, (m) => `${m[1]} copied`],
    [/^(\S+) ist jetzt die Zeichenfarbe$/, (m) => `${m[1]} is now the drawing colour`],
    [/^(\d+) Stellen? verpixelt\.$/, (m) => `${m[1]} ${s(m[1], 'spot', 'spots')} pixelated.`],
    [/^Text kopiert \((\d+) Zeilen?\)$/, (m) => `Text copied (${m[1]} ${s(m[1], 'line', 'lines')})`],
    [/^(Anleitung|Kombiniert) (\d{1,2}\.\d{1,2}\.\d{2,4}|\d{1,2}\/\d{1,2}\/\d{2,4})$/, (m) => `${m[1] === 'Anleitung' ? 'Guide' : 'Combined'} ${m[2]}`],
    // "Pfeil (A)": tool tips made of a label and its key.
    [/^([\s\S]+) \(([A-Z])\)$/, (m) => (DICT[m[1]] ? `${DICT[m[1]]} (${m[2]})` : null)],
    // Key combinations: "Strg + Umschalt + Druck".
    [/^[\wäöüÄÖÜ↑↓←→ ]+( \+ [\wäöüÄÖÜ↑↓←→ ]+)+$/, (m) => {
      const parts = m[0].split(' + ');
      if (!parts.some(p => KEYS[p])) return null;
      return parts.map(p => KEYS[p] || p).join(' + ');
    }],
    [/^(Druck|Entf|Einfg|Pos1|Ende|Leertaste|Bild auf|Bild ab)$/, (m) => KEYS[m[1]]],
  ];

  const LETTER = /[A-Za-zÄÖÜäöüß]/;

  function core(text) {
    if (Object.prototype.hasOwnProperty.call(DICT, text)) return DICT[text];
    for (const [re, fn] of PATTERNS) {
      const m = re.exec(text);
      if (m) {
        const out = fn(m);
        if (out != null) return out;
      }
    }
    return null;
  }

  // Returns the English text, or the input unchanged when there is nothing to translate.
  function t(text) {
    if (typeof text !== 'string' || !LETTER.test(text)) return text;
    const lead = /^\s*/.exec(text)[0];
    const trail = /\s*$/.exec(text.slice(lead.length))[0];
    const body = text.slice(lead.length, text.length - trail.length);
    let out = core(body);
    if (out == null && body.includes('   |   ')) {
      const parts = body.split('   |   ').map(p => core(p) ?? p);
      out = parts.join('   |   ');
    }
    if (out == null) {
      // "📸 Aufnahme", "+ Ordner hinzufügen...", "★ Favorit": symbols around a known text.
      const m = /^([^A-Za-zÄÖÜäöüß„]*)([\s\S]*?)([^A-Za-zÄÖÜäöüß.…?!)“]*)$/.exec(body);
      if (m && (m[1] || m[3])) {
        const inner = core(m[2].trim());
        if (inner != null) out = m[1] + inner + m[3];
      }
    }
    return out == null ? text : lead + out + trail;
  }
  I18N.t = t;

  const ATTRS = ['title', 'placeholder', 'aria-label'];
  // Text the user typed or that was read from an image is never touched.
  const SKIP = 'textarea, script, style, #ocrText, #tagChips, #dTitle, #dFile, #dApp, #dSource, .thumb-title, .source-path';

  function translateNode(node) {
    if (node.nodeType === Node.TEXT_NODE) {
      const parent = node.parentElement;
      if (!parent || parent.closest(SKIP)) return;
      const out = t(node.nodeValue);
      if (out !== node.nodeValue) node.nodeValue = out;
      return;
    }
    if (node.nodeType !== Node.ELEMENT_NODE) return;
    translateAttrs(node);
    const walker = document.createTreeWalker(node, NodeFilter.SHOW_ELEMENT | NodeFilter.SHOW_TEXT);
    for (let n = walker.nextNode(); n; n = walker.nextNode()) {
      if (n.nodeType === Node.TEXT_NODE) translateNode(n);
      else translateAttrs(n);
    }
  }

  function translateAttrs(el) {
    for (const a of ATTRS) {
      const v = el.getAttribute(a);
      if (!v) continue;
      const out = t(v);
      if (out !== v) el.setAttribute(a, out);
    }
  }

  function start() {
    for (const [selector, html] of Object.entries(HTML)) {
      const el = document.querySelector(selector);
      if (el) el.innerHTML = html;
    }
    translateNode(document.body);
    new MutationObserver((records) => {
      for (const r of records) {
        if (r.type === 'childList') r.addedNodes.forEach(translateNode);
        else if (r.type === 'characterData') translateNode(r.target);
        else if (r.type === 'attributes') translateAttrs(r.target);
      }
    }).observe(document.body, { childList: true, subtree: true, characterData: true, attributes: true, attributeFilter: ATTRS });
  }

  // Native dialogs take plain text.
  const nativeConfirm = window.confirm.bind(window), nativePrompt = window.prompt.bind(window);
  window.confirm = (msg) => nativeConfirm(t(String(msg)));
  window.prompt = (msg, value) => nativePrompt(t(String(msg)), value);

  if (document.body) start();
  else document.addEventListener('DOMContentLoaded', start);
})();
