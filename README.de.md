<p align="right"><a href="README.de.md"><img src="docs/flag-de.svg" height="22" alt="Deutsch" title="Deutsch"></a>&nbsp;<a href="README.md"><img src="docs/flag-gb.svg" height="22" alt="English" title="English"></a></p>

# CapellixQuiet – leise Pumpe für die iCUE ELITE CAPELLIX

**Die Pumpe deiner Corsair ELITE CAPELLIX in „Leise“ mit etwa 2000 statt 2250 U/min. Ein Schalter, an und aus.**

<p align="center"><img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6" alt="Windows 10 | 11"> <a href="https://github.com/Hendrik4K/CapellixQuiet/releases/latest"><img src="https://img.shields.io/github/v/release/Hendrik4K/CapellixQuiet?include_prereleases&label=Version&color=8a2be2" alt="Version"></a> <img src="https://img.shields.io/badge/iCUE-4%20%7C%205-ffcc00" alt="iCUE 4 | 5"> <img src="https://img.shields.io/badge/Adminrechte-nicht%20n%C3%B6tig-555" alt="Adminrechte nicht nötig"> <a href="LICENSE"><img src="https://img.shields.io/badge/Lizenz-GPL--2.0-blue" alt="Lizenz GPL-2.0"></a></p>

Selbst in der Stufe „Leise“ läuft die Pumpe der iCUE-ELITE-CAPELLIX-Kühler mit etwa 2250 U/min, und viele hören sie. Eine niedrigere Einstellung bietet iCUE nicht. Seit 2021 senken Nutzer im [Corsair-Forum](https://forum.corsair.com/forums/topic/164839-request-icue-elite-capellix-lower-rpm-2000-rpm-for-quiet-profile-via-firmware/page/10/#comment-997816) den Wert hinter „Leise“ von Hand in einer iCUE-Datei. CapellixQuiet erledigt genau das für dich: sauber, mit Sicherung, an- und ausschaltbar und komplett rückgängig zu machen.

<p align="center"><a href="https://github.com/Hendrik4K/CapellixQuiet/releases/latest/download/CapellixQuiet-Setup.exe"><img src="docs/badges/download-windows-de.svg" height="64" alt="Download für Windows 10 / 11"></a></p>

<p align="center"><img src="docs/setup-demo-de.gif" width="820" alt="Demo: CapellixQuiet-Setup.exe von GitHub laden, schnell einrichten, App öffnen und einschalten: die Pumpe läuft von etwa 2250 auf 2000 U/min herunter"></p>

> **Hinweis.** Corsair rät davon ab, die Pumpe langsamer laufen zu lassen. Viele fahren es seit 2021 ohne Probleme, behalte aber die Temperaturen im Blick. Bisher getestet mit einer H115i ELITE CAPELLIX und iCUE 4.33.

<details>
<summary><b>🚀 Schnellstart</b></summary>

1. **`CapellixQuiet-Setup.exe` herunterladen**, unter **Releases** (rechts).
2. **Starten.** Es prüft zuerst, ohne etwas zu ändern: Windows, iCUE, die Pumpe, den aktuellen Wert von „Leise“ und ob deine Pumpe „Leise“ nutzt.
3. **„Schnell einrichten (empfohlen)“ klicken.** Die Liste über dem Knopf sagt, was passiert. Keine Admin-Abfrage.
4. **Fertig.** Das Setup prüft selbst, ob alles läuft, und zeigt **„Läuft.“**. Das Symbol der App (gelber Wassertropfen im bunten Ring) sitzt unten rechts im Infobereich: farbig heißt an, grau heißt aus.
5. **In iCUE die Pumpe unter Kühlung auf „Leise“ stellen**, falls sie es noch nicht ist. Nur dort wirkt der neue Wert.

**Keine Lust auf Klicken?** Gib diesen Auftrag einfach deinem KI-Agenten (z. B. Claude Code oder Codex auf deinem PC). Er prüft erst nur und fragt dich vor jeder Änderung.

```text
Hilf mir, CapellixQuiet (github.com/Hendrik4K/CapellixQuiet) auf diesem Windows-PC einzurichten, damit meine Corsair-iCUE-ELITE-CAPELLIX-Pumpe in der Stufe „Leise“ leiser läuft.
Prüf erst nur und frag mich vor jeder Änderung:
1. Windows 10/11 und Corsair iCUE 4 oder 5 installiert? Gibt es einen Commander Core (USB VID_1B1C, PID 0C1C)?
2. Lies %APPDATA%\Corsair\CUE4\cooling\configurations (iCUE 5: CUE5): Welchen Wert hat die vordefinierte Pumpen-Stufe „Quiet“ in <fixedPercents>? Ab Werk sind es 75.
3. Erklär kurz, was CapellixQuiet ändert und dass Corsair davon abrät.
4. Lade CapellixQuiet-Setup.exe aus dem neuesten GitHub-Release und starte es erst nach meinem OK. Durch das Setup klicke ich selbst.
5. Lies danach %LOCALAPPDATA%\CapellixQuiet\capellixquiet.log und nenn mir die letzte „Status:“-Zeile.
```

**Entfernen:** Windows-Einstellungen → **Apps** → **Installierte Apps** → CapellixQuiet → **Deinstallieren**. Startest du die Setup-Datei erneut, bietet sie ebenfalls **Ändern · Reparieren · Entfernen** an.

</details>

<details open>
<summary><b>💡 Was es macht</b></summary>

- **Ein Schalter „Leise Pumpe“.** An stellt „Leise“ auf deine Stufe (Standard 60 %, etwa 1960 U/min). Aus setzt iCUEs Werkswert zurück (75 %, etwa 2250 U/min).
- **Stufe 50–70 %.** Unter etwa 1950 U/min geht die Pumpen-Firmware nicht, 50 % und 60 % klingen deshalb fast gleich.
- **iCUE startet kurz neu**, wenn sich der Wert wirklich ändert, wie in der Forum-Anleitung (iCUE wird beendet, nicht geschlossen, sonst schreibt es seinen alten Wert zurück). Lief iCUE nicht, bleibt es aus. Stimmt der Wert schon, startet nichts neu.
- **Passt auf Zurücksetzen auf.** iCUE schreibt manchmal den Werkswert zurück, etwa nach einem Update. Die App merkt das innerhalb einer Minute und bietet „Erneut anwenden“ an.
- **Übernimmt einen Fix von Hand.** Hast du den Wert schon selbst geändert, behält das Setup ihn und startet iCUE nicht neu.
- **Rückgängig machbar.** Vor jeder Änderung wird die iCUE-Datei gesichert (die neuesten 5 bleiben), und jede Änderung landet mit altem Wert in einem Protokoll. „Entfernen“ setzt „Leise“ auf den Wert von vor der Installation zurück und löscht alles, was das Setup angelegt hat.

</details>

<details>
<summary><b>🧰 Voraussetzungen</b></summary>

- Windows 10 oder 11
- Corsair iCUE 4 oder 5, mindestens einmal gestartet
- Ein iCUE-ELITE-CAPELLIX-Kühler (H100i, H115i, H150i, H170i ELITE CAPELLIX; iCUE zeigt ihn als Commander Core). Andere Pumpen bleiben unberührt: CapellixQuiet ändert nur „Leise“-Stufen der Pumpentypen, die es in deinen iCUE-Profilen findet.
- Keine Adminrechte. Alles liegt in deinem Benutzerprofil.

</details>

<details>
<summary><b>🧩 Zusammen mit IcueAuraBridge</b></summary>

Hast du auch [IcueAuraBridge](https://github.com/Hendrik4K/IcueAuraBridge) installiert (ASUS-Mainboard und -Grafikkarte in iCUE), wird CapellixQuiet zu **„RGB & Kühlung“**: ein Fenster, ein Tray-Symbol und ein Desktop-Symbol (das Puzzle) für beide.

- Oben zeigt die Karte **ASUS-RGB**, ob iCUE die Bridge geladen hat und welche Geräte sie gefunden hat. **Ändern / Reparieren** öffnet das Setup von IcueAuraBridge.
- Darunter liegt **Leise Pumpe** wie gewohnt.
- Beide bleiben eigene Programme: Jedes lässt sich einzeln installieren, aktualisieren und entfernen. Entfernst du eins, kommt beim anderen sein eigenes Symbol zurück.

</details>

<details>
<summary><b>⚙️ Einstellungen und Fehlersuche</b></summary>

Alles stellst du in der App ein: Schalter, Stufe, und über das Setup (**Ändern**) Autostart und Startmenü-Eintrag. Von Hand musst du nichts bearbeiten.

| Was | Wo |
|---|---|
| App | `%LOCALAPPDATA%\Programs\CapellixQuiet\CapellixQuiet.exe` |
| Einstellungen, Log, Protokoll, Sicherungen | `%LOCALAPPDATA%\CapellixQuiet\` |
| iCUE-Datei, die geändert wird | `%APPDATA%\Corsair\CUE4\cooling\configurations` (iCUE 5: `CUE5`) |

- **Die Pumpe ist immer noch laut.** In iCUE muss die Pumpe unter Kühlung auf **„Leise“** stehen. Der Bereich **Zustand** in der App sagt dir, ob das so ist.
- **Der Wert springt auf 75 % zurück.** iCUE hat ihn zurückgesetzt. Klick auf die Benachrichtigung oder in der App auf **Erneut anwenden**.
- **Etwas stimmt nicht.** Klick in App oder Setup auf **Problem melden**. Das öffnet ein GitHub-Issue, die letzten Log-Zeilen hängen schon dran (dein Benutzername wird entfernt).
- `capellixquiet.log` schreibt eine `Status:`-Zeile, wenn sich etwas ändert, z. B. `Status: iCUE 4.33.138 running, Quiet 60 % (target 60 %, fix on), pump uses Quiet: yes`.

</details>

<details>
<summary><b>⚡ Technik und Sicherheit</b></summary>

- **Was genau geändert wird:** In iCUEs Datei `cooling\configurations` nur die Zahl in `<fixedPercents>` der vordefinierten „Quiet“-Pumpenstufen (`pumpMode` 0) deines Pumpentyps. Profile, Lüfterkurven und alles andere bleiben, wie sie sind.
- **Wie:** iCUE wird beendet (nur wenn es lief), die Datei gesichert und geprüft, der neue Wert über eine Zwischendatei geschrieben und iCUE mit seinem eigenen Starter wieder gestartet.
- **Installation:** eine exe für Setup und App, kopiert in dein Benutzerprofil. Startmenü-Eintrag, Autostart (`HKCU\…\Run`) und der Eintrag unter „Apps“ (`HKCU\…\Uninstall\CapellixQuiet`) gelten nur für deinen Benutzer. Jede Änderung kommt in `journal.log`, „Entfernen“ arbeitet es rückwärts ab.
- **Online:** nur, wenn du **Nach Updates suchen** (GitHub-Releases-API) oder **Problem melden** klickst. Updates werden nur aus den Releases dieses Repos geladen.

**Selbst bauen:** Kein Visual Studio nötig, der C#-Compiler von .NET Framework 4 ist Teil von Windows:

```powershell
.\build.ps1            # -> bin\CapellixQuiet.exe
.\build.ps1 -Package   # -> dist\CapellixQuiet-Setup.exe (+ .sha256)
```

**Release:** `dist\CapellixQuiet-Setup.exe` und `.sha256` genau unter diesen Namen hochladen, ohne Versionsnummer im Dateinamen. Der Download-Knopf oben zeigt auf `releases/latest/download/CapellixQuiet-Setup.exe` und führt sonst ins Leere.

</details>

## Dank und Lizenz

Der Trick stammt von den Nutzern im [Thread im Corsair-Forum](https://forum.corsair.com/forums/topic/164839-request-icue-elite-capellix-lower-rpm-2000-rpm-for-quiet-profile-via-firmware/page/10/#comment-997816), die ihn gefunden und verfeinert haben. Danke!

GPL-2.0, siehe [LICENSE](LICENSE). Corsair, iCUE und ELITE CAPELLIX sind Marken von Corsair. CapellixQuiet ist ein privates Hobbyprojekt und steht in keiner Verbindung zu Corsair, wird von Corsair weder unterstützt noch empfohlen. Nutzung auf eigene Gefahr.
