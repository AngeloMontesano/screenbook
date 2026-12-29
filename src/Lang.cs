using System;
using System.Collections.Generic;
using System.Globalization;

namespace Screenbook
{
    // User interface language. The source texts are German; English is looked up here.
    // Texts without an entry stay German, so a missing translation never breaks anything.
    static class L
    {
        static volatile bool english;

        public static bool English { get { return english; } }
        public static string Code { get { return english ? "en" : "de"; } }

        public static void Set(string code) { english = code == "en"; }

        // Used until the user picks a language: German on a German Windows, English everywhere else.
        public static string Default
        {
            get { return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de" ? "de" : "en"; }
        }

        public static CultureInfo Culture
        {
            get { return CultureInfo.GetCultureInfo(english ? "en-GB" : "de-DE"); }
        }

        public static string T(string german)
        {
            if (!english) return german;
            string text;
            return En.TryGetValue(german, out text) ? text : german;
        }

        public static string F(string german, params object[] args)
        {
            return string.Format(T(german), args);
        }

        public static string Keys(string combo)
        {
            if (english) return combo.Replace("PrintScreen", "PrtSc").Replace("+", " + ");
            return combo.Replace("PrintScreen", "Druck").Replace("Ctrl", "Strg").Replace("Shift", "Umschalt").Replace("+", " + ");
        }

        static readonly Dictionary<string, string> En = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            // Tray menu
            { "Bereich aufnehmen", "Capture region" },
            { "Fenster aufnehmen", "Capture window" },
            { "Bildschirm aufnehmen", "Capture screen" },
            { "Scrollendes Fenster aufnehmen", "Capture scrolling window" },
            { "Zeitverzögert aufnehmen", "Capture with delay" },
            { "Text aufnehmen (OCR)", "Capture text (OCR)" },
            { "Klickfolge aufnehmen", "Record click sequence" },
            { "Klickfolge beenden", "Finish click sequence" },
            { "Bildschirmvideo (GIF) aufnehmen", "Record screen video (GIF)" },
            { "GIF-Aufnahme beenden", "Finish GIF recording" },
            { "Screenbook öffnen", "Open Screenbook" },
            { "Einstellungen...", "Settings..." },
            { "Hilfe und Info", "Help and about" },
            { "Quellen neu einlesen", "Rescan sources" },
            { "Jetzt sichern (Backup)", "Back up now" },
            { "Text automatisch erkennen (OCR)", "Recognise text automatically (OCR)" },
            { "Windows lässt die Änderung hier nicht zu. Bitte in den Windows-Einstellungen unter Autostart umschalten.",
              "Windows does not allow this change here. Please switch it in the Windows settings under Startup." },
            { "Mit Windows starten", "Start with Windows" },
            { "Nach Updates suchen", "Check for updates" },
            { "Update auf Version {0} installieren...", "Install update to version {0}..." },
            { "Beenden", "Exit" },
            { " (belegt)", " (in use)" },

            // Updates
            { "Version {0} ist verfügbar. Klicken, um das Update zu installieren.", "Version {0} is available. Click to install the update." },
            { "Screenbook ist aktuell (Version {0}).", "Screenbook is up to date (version {0})." },
            { "Die Update-Prüfung ist fehlgeschlagen: {0}", "The update check failed: {0}" },
            { "Update auf Version {0} wird heruntergeladen...", "Downloading the update to version {0}..." },
            { "Das Update konnte nicht installiert werden: {0}", "The update could not be installed: {0}" },
            { "Die Store-Version wird über den Microsoft Store aktualisiert.", "The Store version is updated through the Microsoft Store." },
            { "Zu dieser Version gibt es keine Installationsdatei.", "There is no installation file for this version." },
            { "Die Prüfsumme der heruntergeladenen Datei stimmt nicht. Das Update wurde nicht installiert.", "The checksum of the downloaded file does not match. The update was not installed." },
            { "Die heruntergeladene Datei ist nicht die erwartete Version.", "The downloaded file is not the expected version." },
            { "Es wurde noch kein Update gefunden.", "No update has been found yet." },
            { "Der Programmordner ist schreibgeschützt. Bitte die neue Version von der Download-Seite laden.", "The program folder is read-only. Please download the new version from the download page." },
            { "Es wurde noch keine Version veröffentlicht.", "No version has been published yet." },

            // Notifications and errors
            { "Unbekannter Aufnahmemodus", "Unknown capture mode" },
            { "Einige Aufnahme-Tastenkürzel sind schon von einem anderen Programm belegt (z. B. einem anderen Screenshot-Tool). ",
              "Some capture shortcuts are already used by another program (for example another screenshot tool). " },
            { "In den Einstellungen ändern oder die Kürzel im anderen Programm abschalten.",
              "Change them in the settings or switch the shortcuts off in the other program." },
            { "\nTexterkennung ", "\nText recognition " },
            { "\nQuellen werden eingelesen...", "\nScanning sources..." },
            { "Ungültige Einstellungen", "Invalid settings" },
            { "Backup gespeichert: ", "Backup saved: " },
            { "Backup fehlgeschlagen: ", "Backup failed: " },
            { "Unbekannter Fehler", "Unknown error" },
            { "Screenbook läuft bereits. Das Symbol ist im Infobereich der Taskleiste.",
              "Screenbook is already running. Its icon is in the notification area of the taskbar." },
            { "Ungültiger Backup-Name", "Invalid backup name" },
            { "Backup nicht gefunden", "Backup not found" },
            { "Das Backup enthält keine Daten", "The backup contains no data" },
            { "Leere Auswahl", "Empty selection" },
            { "Aufnahme fehlgeschlagen: ", "Capture failed: " },
            { "GIF-Aufnahme fehlgeschlagen: ", "GIF recording failed: " },
            { ", als Datei in der Zwischenablage", ", copied to the clipboard as a file" },
            { "GIF konnte nicht gespeichert werden: ", "The GIF could not be saved: " },
            { "Im ausgewählten Bereich wurde kein Text erkannt.", "No text was recognised in the selected area." },
            { "Text kopiert (", "Text copied (" },
            { " Zeichen): ", " characters): " },
            { "Das Fenster ist auf keinem Bildschirm sichtbar", "The window is not visible on any screen" },
            { " Bilder", " images" },
            { " alte Screenshots wurden ins Archiv verschoben.", " old screenshots were moved to the archive." },
            { "Ungültige Screenshot-ID", "Invalid screenshot ID" },
            { "Ungültige Bearbeitungsdaten", "Invalid edit data" },
            { "Leeres Bild", "Empty image" },
            { "Für dieses Bild gibt es kein gesichertes Original", "There is no saved original for this image" },
            { "Keine Screenshots ausgewählt", "No screenshots selected" },
            { "Unbekannter Screenshot", "Unknown screenshot" },
            { ": Datei nicht gefunden", ": file not found" },
            { ": liegt auf einem Netz- oder Wechsellaufwerk ohne Papierkorb, bitte im Explorer löschen",
              ": is on a network or removable drive without a recycle bin, please delete it in Explorer" },
            { "Bilddatei nicht gefunden: ", "Image file not found: " },
            { "Bilddatei nicht gefunden", "Image file not found" },
            { "Ungültige Tastenkombination", "Invalid key combination" },
            { "Von anderem Programm belegt", "Used by another program" },
            { "In Windows ist keine Sprache für die Texterkennung installiert (Einstellungen > Zeit und Sprache > Sprache).",
              "No language for text recognition is installed in Windows (Settings > Time & language > Language)." },
            { "Windows-Texterkennung nicht verfügbar: ", "Windows text recognition is not available: " },
            { "Texterkennung nicht verfügbar", "Text recognition is not available" },
            { "Der OCR-Index im Backup ist nicht lesbar", "The OCR index in the backup cannot be read" },
            { "Outlook (klassisch) ist nicht installiert. Das neue Outlook unterstützt das Anhängen per Programm nicht.",
              "Outlook (classic) is not installed. The new Outlook does not support attaching files from another program." },

            // Capture windows
            { "Scroll-Aufnahme...", "Scrolling capture..." },
            { "Fertig", "Done" },
            { "Abbrechen (Esc)", "Cancel (Esc)" },
            { "Abbrechen", "Cancel" },
            { "Weiter", "Resume" },
            { "Aufnahme in  •  Esc bricht ab", "Capture in  •  Esc cancels" },
            { "In Screenbook zeigen", "Show in Screenbook" },
            { "   •   in der Zwischenablage", "   •   on the clipboard" },
            { "Bearbeiten", "Edit" },
            { "In die Zwischenablage kopieren", "Copy to clipboard" },
            { "Öffnen", "Open" },
            { "Im Ordner zeigen", "Show in folder" },
            { "Löschen (Papierkorb)", "Delete (recycle bin)" },
            { "Scrolle zum Anfang...", "Scrolling to the top..." },
            { "Inhalt konnte nicht zugeordnet werden - Aufnahme beendet", "The content could not be matched - capture finished" },
            { "Scroll-Aufnahme: ", "Scrolling capture: " },
            { " Bilder, ", " frames, " },
            { "   Klicken startet die Scroll-Aufnahme  •  Esc bricht ab", "   Click starts the scrolling capture  •  Esc cancels" },
            { "   Klicken nimmt das Fenster auf  •  Esc bricht ab", "   Click captures the window  •  Esc cancels" },
            { "Angeheftet: ", "Pinned: " },
            { "Originalgröße (100 %)", "Original size (100 %)" },
            { "Schließen (Esc)", "Close (Esc)" },

            // Click sequences and guides
            { "Die Klick-Aufzeichnung konnte nicht gestartet werden (Fehler ", "The click recording could not be started (error " },
            { "Keine Klicks aufgezeichnet.", "No clicks recorded." },
            { " Schritt", " step" },
            { " Schritte", " steps" },
            { " aufgezeichnet. Die Anleitung wird vorbereitet.", " recorded. The guide is being prepared." },
            { "Klickfolge: 0 Schritte", "Click sequence: 0 steps" },
            { "Aufzeichnung verwerfen? ", "Discard the recording? " },
            { " Schritte werden gelöscht.", " steps will be deleted." },
            { "Pausiert: ", "Paused: " },
            { "Klickfolge: ", "Click sequence: " },
            { "Schritt ", "Step " }
        };
    }
}
