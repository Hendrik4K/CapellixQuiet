using System;
using System.Collections.Generic;
using System.Globalization;

namespace CapellixQuiet
{
    // German is the source, English is kept in step. Wording follows the shared Hendrik4K vocabulary.
    static class Text
    {
        public static string Lang = "de";
        public static event Action Changed;

        public static void Init(string saved)
        {
            Lang = saved == "de" || saved == "en" ? saved
                : CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de" ? "de" : "en";
        }

        public static void Set(string lang)
        {
            if (lang == Lang) return;
            Lang = lang;
            var h = Changed;
            if (h != null) h();
        }

        public static string T(string key)
        {
            string[] v;
            if (!D.TryGetValue(key, out v)) return key;
            return Lang == "de" ? v[0] : v[1];
        }

        public static string F(string key, params object[] args) { return string.Format(T(key), args); }

        static readonly Dictionary<string, string[]> D = new Dictionary<string, string[]>
        {
            // shared vocabulary
            { "quick", new[] { "Schnell einrichten (empfohlen)", "Quick setup (recommended)" } },
            { "customize", new[] { "Anpassen", "Customize" } },
            { "what_happens", new[] { "Das passiert jetzt:", "Here's what will happen:" } },
            { "fix", new[] { "Beheben", "Fix" } },
            { "running", new[] { "Läuft.", "Up and running." } },
            { "open_app", new[] { "App öffnen", "Open app" } },
            { "report", new[] { "Problem melden", "Report a problem" } },
            { "change", new[] { "Ändern", "Change" } },
            { "repair", new[] { "Reparieren", "Repair" } },
            { "remove", new[] { "Entfernen", "Remove" } },
            { "delete_settings", new[] { "Einstellungen auch löschen?", "Delete settings too?" } },

            // app
            { "tagline", new[] { "Leise Pumpe für die iCUE ELITE CAPELLIX.", "A quieter pump for the iCUE ELITE CAPELLIX." } },
            { "quiet_title", new[] { "Leise Pumpe", "Quiet pump" } },

            // together with IcueAuraBridge ("RGB & Kühlung")
            { "hub_title", new[] { "RGB & Kühlung", "RGB & Cooling" } },
            { "hub_tagline", new[] { "ASUS-RGB und leise Pumpe in iCUE.", "ASUS RGB and a quiet pump in iCUE." } },
            { "aura_title", new[] { "ASUS-RGB", "ASUS RGB" } },
            { "aura_desc", new[] { "IcueAuraBridge bringt Mainboard und Grafikkarte in iCUE, ohne Armoury Crate.",
                                   "IcueAuraBridge brings mainboard and graphics card into iCUE, without Armoury Crate." } },
            { "aura_board", new[] { "Mainboard", "Mainboard" } },
            { "aura_gpu", new[] { "Grafikkarte", "Graphics card" } },
            { "aura_device", new[] { "{0} · {1} LEDs", "{0} · {1} LEDs" } },
            { "aura_not_loaded", new[] { "Nicht in iCUE geladen", "Not loaded in iCUE" } },
            { "aura_not_loaded_detail", new[] { "Starte iCUE neu oder nimm „Ändern / Reparieren“.", "Restart iCUE or use “Change / Repair”." } },
            { "aura_icue_off", new[] { "Wartet auf iCUE", "Waiting for iCUE" } },
            { "aura_icue_off_detail", new[] { "Die Bridge startet, sobald iCUE läuft.", "The bridge starts as soon as iCUE runs." } },
            { "aura_none", new[] { "Keine Geräte gefunden", "No devices found" } },
            { "aura_none_detail", new[] { "Die Bridge läuft, hat aber nichts gefunden. Bitte melde das über „Ändern / Reparieren“.",
                                          "The bridge runs but found nothing. Please report it via “Change / Repair”." } },
            { "aura_open", new[] { "Ändern / Reparieren", "Change / Repair" } },
            { "aura_short_ok", new[] { "ASUS-RGB läuft", "ASUS RGB on" } },
            { "aura_short_wait", new[] { "ASUS-RGB wartet", "ASUS RGB waiting" } },
            { "pump_short_on", new[] { "Pumpe leise ({0} %)", "Pump quiet ({0} %)" } },
            { "pump_short_off", new[] { "Pumpe normal", "Pump normal" } },
            { "status_pump", new[] { "Zustand der Pumpe", "Pump status" } },
            { "quiet_desc", new[] { "Senkt die Pumpe in der iCUE-Stufe „Leise“ von 2250 auf etwa 2000 U/min. Beim Umschalten startet iCUE kurz neu.",
                                    "Lowers the pump in iCUE's “Quiet” preset from 2250 to about 2000 RPM. iCUE restarts briefly when you switch." } },
            { "level", new[] { "Stufe", "Level" } },
            { "level_hint", new[] { "Ab Werk {0} %. Unter etwa 1950 U/min geht die Pumpe nicht, kleinere Werte ändern dann nichts mehr.",
                                    "Factory setting {0} %. The pump doesn't go below about 1950 RPM, so smaller values make no further difference." } },
            { "on", new[] { "An", "On" } },
            { "off", new[] { "Aus", "Off" } },
            { "busy", new[] { "Einen Moment …", "One moment …" } },
            { "status", new[] { "Zustand", "Status" } },
            { "all_good", new[] { "Alles in Ordnung", "All good" } },
            { "needs_look", new[] { "Bitte ansehen", "Needs a look" } },
            { "row_icue", new[] { "iCUE", "iCUE" } },
            { "row_icue_ok", new[] { "Version {0}, läuft.", "Version {0}, running." } },
            { "row_icue_off", new[] { "Version {0}, läuft gerade nicht.", "Version {0}, not running right now." } },
            { "row_icue_missing", new[] { "iCUE ist nicht installiert.", "iCUE is not installed." } },
            { "row_pump", new[] { "Pumpe", "Pump" } },
            { "row_pump_ok", new[] { "{0} gefunden.", "{0} found." } },
            { "row_pump_missing", new[] { "Keine Pumpe gefunden. Ist die Wasserkühlung in iCUE zu sehen?", "No pump found. Does the cooler show up in iCUE?" } },
            { "row_value", new[] { "Wert in iCUE", "Value in iCUE" } },
            { "row_value_detail", new[] { "„Leise“ steht auf {0} % (ab Werk {1} %).", "“Quiet” is set to {0} % (factory {1} %)." } },
            { "row_value_reset", new[] { "„Leise“ steht auf {0} %, eingestellt sind {1} %. iCUE hat den Wert wohl zurückgesetzt.",
                                         "“Quiet” is at {0} %, you chose {1} %. iCUE probably reset it." } },
            { "row_assign", new[] { "Pumpe nutzt „Leise“", "Pump uses “Quiet”" } },
            { "row_assign_ok", new[] { "Im Profil „{0}“.", "In the profile “{0}”." } },
            { "row_assign_no", new[] { "Stell die Pumpe in iCUE unter Kühlung auf „Leise“, sonst wirkt der Wert nicht.",
                                       "In iCUE, set the pump to “Quiet” under Cooling, otherwise the value has no effect." } },
            { "row_assign_unknown", new[] { "Konnte ich nicht erkennen. Prüf in iCUE, ob die Pumpe auf „Leise“ steht.",
                                            "Couldn't tell. Check in iCUE that the pump is set to “Quiet”." } },
            { "reapply", new[] { "Erneut anwenden", "Apply again" } },
            { "check_updates", new[] { "Nach Updates suchen", "Check for updates" } },
            { "upd_none", new[] { "Du hast die neueste Version ({0}).", "You're up to date ({0})." } },
            { "upd_norelease", new[] { "Noch keine Veröffentlichung gefunden.", "No release published yet." } },
            { "upd_failed", new[] { "Update-Suche hat nicht geklappt: {0}", "Update check failed: {0}" } },
            { "upd_available", new[] { "Version {0} ist da. Jetzt aktualisieren? Deine Einstellungen bleiben erhalten.",
                                       "Version {0} is available. Update now? Your settings are kept." } },
            { "upd_loading", new[] { "Lade Version {0} …", "Downloading version {0} …" } },
            { "tray_on", new[] { "CapellixQuiet: Leise Pumpe an ({0} %)", "CapellixQuiet: quiet pump on ({0} %)" } },
            { "tray_off", new[] { "CapellixQuiet: Leise Pumpe aus", "CapellixQuiet: quiet pump off" } },
            { "tray_open", new[] { "Öffnen", "Open" } },
            { "tray_quit", new[] { "Beenden", "Quit" } },
            { "menu_open", new[] { "{0} öffnen", "Open {0}" } },
            { "menu_quiet_on", new[] { "Leise Pumpe einschalten", "Turn quiet pump on" } },
            { "menu_quiet_off", new[] { "Leise Pumpe ausschalten", "Turn quiet pump off" } },
            { "menu_checking", new[] { "Suche nach Updates …", "Checking for updates …" } },
            { "menu_offline", new[] { "Prüfung nicht möglich (offline?)", "Check not possible (offline?)" } },
            { "menu_update", new[] { "Update auf {0}", "Update to {0}" } },
            { "menu_aura_update", new[] { "ASUS-RGB-Update {0}", "ASUS RGB update {0}" } },
            { "menu_aura_tip", new[] { "Knopf rechts: IcueAuraBridge-Setup laden und starten", "Button on the right: download and start the IcueAuraBridge setup" } },
            { "menu_check_tip", new[] { "Klicken: nach Updates suchen", "Click: check for updates" } },
            { "menu_update_tip", new[] { "Knopf rechts: Update laden und installieren", "Button on the right: download and install the update" } },
            { "reset_title", new[] { "iCUE hat die Pumpe zurückgesetzt", "iCUE reset the pump" } },
            { "reset_body", new[] { "„Leise“ steht wieder auf {0} %. Klick hier, um {1} % erneut anzuwenden (iCUE startet kurz neu).",
                                    "“Quiet” is back at {0} %. Click to apply {1} % again (iCUE restarts briefly)." } },
            { "err", new[] { "Das hat nicht geklappt: {0}", "That didn't work: {0}" } },
            { "err_no_config", new[] { "Die iCUE-Kühlungsdatei fehlt. Starte iCUE einmal, dann noch mal versuchen.",
                                       "iCUE's cooling file is missing. Start iCUE once, then try again." } },
            { "err_icue_stop", new[] { "iCUE ließ sich nicht beenden.", "iCUE could not be stopped." } },
            { "step_icue_stop", new[] { "iCUE beenden", "Stopping iCUE" } },
            { "step_icue_start", new[] { "iCUE wieder starten", "Starting iCUE again" } },
            { "step_icue_wait", new[] { "Warten, bis iCUE fertig gestartet ist", "Waiting for iCUE to finish starting" } },
            { "warning", new[] { "Hinweis", "Note" } },
            { "warning_text", new[] { "Corsair rät davon ab, die Pumpe langsamer laufen zu lassen. Viele fahren es seit 2021 ohne Probleme. Behalte die Temperaturen im Blick.",
                                      "Corsair advises against running the pump slower. Many people have done so since 2021 without trouble. Keep an eye on your temperatures." } },

            // setup
            { "back_btn", new[] { "< Zurück", "< Back" } },
            { "next", new[] { "Weiter >", "Next >" } },
            { "cancel", new[] { "Abbrechen", "Cancel" } },
            { "install", new[] { "Installieren", "Install" } },
            { "welcome_title", new[] { "Willkommen beim Setup von CapellixQuiet", "Welcome to the CapellixQuiet setup" } },
            { "welcome_text", new[] { "Damit läuft die Pumpe deiner iCUE ELITE CAPELLIX in „Leise“ mit etwa 2000 statt 2250 U/min.",
                                      "This makes the pump of your iCUE ELITE CAPELLIX run at about 2000 instead of 2250 RPM in “Quiet”." } },
            { "welcome_text2", new[] { "Zuerst prüft das Setup, ob alles passt. Geändert wird erst, wenn du auf „Installieren“ klickst.",
                                       "First the setup checks that everything fits. Nothing changes until you click “Install”." } },
            { "welcome_next", new[] { "Klicke auf „Weiter“, um fortzufahren.", "Click “Next” to continue." } },
            { "check_title", new[] { "Voraussetzungen", "Requirements" } },
            { "check_sub", new[] { "Das Setup prüft, ob alles passt. Dabei wird nichts geändert.", "The setup checks that everything fits. Nothing is changed." } },
            { "choose_title", new[] { "Installationsart", "Setup type" } },
            { "choose_sub", new[] { "Wie soll CapellixQuiet eingerichtet werden?", "How should CapellixQuiet be set up?" } },
            { "quick_desc", new[] { "Übernimmt die empfohlenen Einstellungen.", "Uses the recommended settings." } },
            { "customize_desc", new[] { "Stufe, Autostart und Symbole selbst wählen.", "Choose the level, autostart and icons yourself." } },
            { "customize_sub", new[] { "Wähle, was eingerichtet wird.", "Choose what gets set up." } },
            { "opt_fix_hint", new[] { "Senkt „Leise“ in iCUE auf die Stufe darunter.", "Lowers “Quiet” in iCUE to the level below." } },
            { "icue_note", new[] { "iCUE startet dabei kurz neu, damit der neue Wert gilt.", "iCUE restarts briefly so the new value takes effect." } },
            { "icue_note_maybe", new[] { "Ändert sich „Leise“, startet iCUE dabei kurz neu.", "If “Quiet” changes, iCUE restarts briefly." } },
            { "icue_note_remove", new[] { "iCUE startet dabei kurz neu, um den alten Wert zu laden.", "iCUE restarts briefly to load the old value." } },
            { "working_sub", new[] { "Einen Moment, CapellixQuiet wird eingerichtet.", "One moment while CapellixQuiet is set up." } },
            { "removing_sub", new[] { "Einen Moment, CapellixQuiet wird entfernt.", "One moment while CapellixQuiet is removed." } },
            { "remove_sub", new[] { "CapellixQuiet wird von diesem PC entfernt.", "CapellixQuiet will be removed from this PC." } },
            { "maint_ask", new[] { "Was möchtest du tun?", "What would you like to do?" } },
            { "open_folder", new[] { "Log-Ordner öffnen", "Open log folder" } },
            { "done_later", new[] { "Ändern, Reparieren oder Entfernen: unter „Apps“ oder mit dieser Setup-Datei.",
                                    "Change, repair or remove: under “Apps” or with this setup file." } },
            { "chk_windows", new[] { "Windows", "Windows" } },
            { "chk_value", new[] { "Wert „Leise“", "“Quiet” value" } },
            { "chk_value_mod", new[] { "Steht schon auf {0} % (ab Werk {1} %). Wird übernommen.", "Already at {0} % (factory {1} %). Will be kept." } },
            { "chk_value_factory", new[] { "Steht auf {0} %, wie ab Werk.", "At {0} %, the factory setting." } },
            { "chk_readonly", new[] { "Die Datei ist schreibgeschützt (alter Forum-Trick). CapellixQuiet kommt damit klar.", "The file is read-only (old forum trick). CapellixQuiet handles that." } },
            { "chk_installed", new[] { "Version {0} ist schon installiert.", "Version {0} is already installed." } },
            { "blocked_icue", new[] { "Ohne iCUE gibt es nichts einzurichten. Installiere zuerst iCUE.", "Without iCUE there's nothing to set up. Install iCUE first." } },
            { "blocked_pump", new[] { "Ohne gefundene Pumpe gibt es nichts einzurichten.", "Without a pump there's nothing to set up." } },
            { "wh_copy", new[] { "App in deinen Benutzerordner kopieren (keine Adminrechte)", "Copy the app into your user folder (no admin rights)" } },
            { "wh_startmenu", new[] { "Eintrag im Startmenü", "Start menu entry" } },
            { "wh_desktop", new[] { "Symbol auf dem Desktop", "Desktop icon" } },
            { "wh_links_both", new[] { "Symbol auf dem Desktop und Eintrag im Startmenü", "Desktop icon and start menu entry" } },
            { "wh_autostart", new[] { "Mit Windows starten (Symbol unten rechts)", "Start with Windows (icon in the notification area)" } },
            { "wh_apps", new[] { "Eintrag unter „Apps“ zum Ändern und Entfernen", "Entry under “Apps” to change or remove it" } },
            { "wh_fix", new[] { "„Leise“ auf {0} % stellen (iCUE startet kurz neu)", "Set “Quiet” to {0} % (iCUE restarts briefly)" } },
            { "wh_fix_same", new[] { "„Leise“ bleibt bei {0} % (schon so, kein Neustart)", "“Quiet” stays at {0} % (already set, no restart)" } },
            { "wh_fix_off", new[] { "Pumpe nicht ändern", "Leave the pump as it is" } },
            { "opt_startmenu", new[] { "Eintrag im Startmenü", "Start menu entry" } },
            { "opt_startmenu_hint", new[] { "Damit findet die Windows-Suche die App.", "This is how Windows search finds the app." } },
            { "opt_desktop", new[] { "Symbol auf dem Desktop", "Desktop icon" } },
            { "opt_autostart", new[] { "Mit Windows starten", "Start with Windows" } },
            { "opt_autostart_hint", new[] { "Nur damit merkt die App, wenn iCUE den Wert zurücksetzt.", "Only then can the app notice when iCUE resets the value." } },
            { "opt_fix", new[] { "Leise Pumpe einschalten", "Turn on quiet pump" } },
            { "btn_setup", new[] { "Einrichten", "Set up" } },
            { "btn_apply", new[] { "Übernehmen", "Apply" } },
            { "back", new[] { "Zurück", "Back" } },
            { "close", new[] { "Schließen", "Close" } },
            { "working", new[] { "Wird eingerichtet …", "Setting up …" } },
            { "removing", new[] { "Wird entfernt …", "Removing …" } },
            { "step_stop_app", new[] { "App beenden, falls sie läuft", "Close the app if it's running" } },
            { "step_backup", new[] { "Einstellungen sichern", "Back up settings" } },
            { "step_copy", new[] { "App kopieren", "Copy app" } },
            { "step_links", new[] { "Verknüpfungen", "Shortcuts" } },
            { "link_desktop", new[] { "Desktop", "Desktop" } },
            { "link_startmenu", new[] { "Startmenü", "Start menu" } },
            { "step_autostart", new[] { "Autostart", "Autostart" } },
            { "step_apps", new[] { "Eintrag unter „Apps“", "Entry under “Apps”" } },
            { "step_fix", new[] { "Leise Pumpe einstellen", "Set the quiet pump" } },
            { "step_start_app", new[] { "App starten", "Start app" } },
            { "step_verify", new[] { "Prüfen, ob alles läuft", "Check that everything runs" } },
            { "step_restore", new[] { "Wert „Leise“ zurücksetzen", "Restore the “Quiet” value" } },
            { "step_unregister", new[] { "Startmenü, Autostart und Apps-Eintrag entfernen", "Remove start menu, autostart and Apps entry" } },
            { "step_files", new[] { "App-Dateien löschen", "Delete app files" } },
            { "step_data", new[] { "Einstellungen löschen", "Delete settings" } },
            { "done_detail", new[] { "„Leise“ steht auf {0} %, iCUE läuft. Das Symbol der App sitzt unten rechts im Infobereich.",
                                     "“Quiet” is at {0} %, iCUE is running. The app's icon sits in the notification area." } },
            { "done_detail_off", new[] { "Die App ist eingerichtet, die Pumpe bleibt bei {0} %.", "The app is set up, the pump stays at {0} %." } },
            { "done_check_failed", new[] { "Eingerichtet, aber die Prüfung passt nicht: {0}", "Set up, but the check doesn't match: {0}" } },
            { "finish", new[] { "Fertig", "Done" } },
            { "maint_title", new[] { "CapellixQuiet ist installiert", "CapellixQuiet is installed" } },
            { "maint_detail", new[] { "Installierte Version {0}.", "Installed version {0}." } },
            { "update_to", new[] { "Auf {0} aktualisieren", "Update to {0}" } },
            { "change_desc", new[] { "Stufe, Autostart und Startmenü einstellen", "Adjust level, autostart and start menu" } },
            { "repair_desc", new[] { "Alles neu einrichten, Einstellungen bleiben", "Set everything up again, settings are kept" } },
            { "update_desc", new[] { "Neue Version einspielen, Einstellungen bleiben", "Install the new version, settings are kept" } },
            { "remove_desc", new[] { "Alles rückgängig machen", "Undo everything" } },
            { "rm_value", new[] { "„Leise“ zurück auf {0} % (wie vor der Installation)", "“Quiet” back to {0} % (as before installing)" } },
            { "rm_value_keep", new[] { "„Leise“ bleibt bei {0} % (vorheriger Wert unbekannt)", "“Quiet” stays at {0} % (previous value unknown)" } },
            { "rm_files", new[] { "App, Desktop-Symbol, Startmenü, Autostart und Apps-Eintrag entfernen", "Remove app, desktop icon, start menu, autostart and Apps entry" } },
            { "removed", new[] { "Entfernt.", "Removed." } },
            { "removed_detail", new[] { "CapellixQuiet ist weg. „Leise“ steht auf {0} %.", "CapellixQuiet is gone. “Quiet” is at {0} %." } },
            { "removed_kept", new[] { "Deine Einstellungen liegen noch in {0}.", "Your settings are still in {0}." } },
            { "failed", new[] { "Etwas ist schiefgegangen.", "Something went wrong." } },
            { "reboot_note", new[] { "Datei noch in Benutzung, wird beim nächsten Start gelöscht.", "File still in use, will be deleted on next start." } },
        };
    }
}
