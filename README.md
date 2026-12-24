<p align="right"><a href="README.de.md"><img src="docs/flag-de.svg" height="22" alt="Deutsch" title="Deutsch"></a>&nbsp;<a href="README.md"><img src="docs/flag-gb.svg" height="22" alt="English" title="English"></a></p>

# CapellixQuiet – a quieter pump for the iCUE ELITE CAPELLIX

**Your Corsair ELITE CAPELLIX pump at about 2000 instead of 2250 RPM in "Quiet". One switch, on and off.**

<p align="center"><img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6" alt="Windows 10 | 11"> <a href="https://github.com/Hendrik4K/CapellixQuiet/releases/latest"><img src="https://img.shields.io/github/v/release/Hendrik4K/CapellixQuiet?include_prereleases&label=Version&color=8a2be2" alt="Version"></a> <img src="https://img.shields.io/badge/iCUE-4%20%7C%205-ffcc00" alt="iCUE 4 | 5"> <img src="https://img.shields.io/badge/Admin%20rights-not%20needed-555" alt="Admin rights not needed"> <a href="LICENSE"><img src="https://img.shields.io/badge/License-GPL--2.0-blue" alt="License GPL-2.0"></a></p>

Even in its "Quiet" preset, the pump of the iCUE ELITE CAPELLIX coolers runs at about 2250 RPM, and many people hear it. iCUE offers no lower setting. Since 2021, users in the [Corsair forum](https://forum.corsair.com/forums/topic/164839-request-icue-elite-capellix-lower-rpm-2000-rpm-for-quiet-profile-via-firmware/page/10/#comment-997816) have lowered the value behind "Quiet" in an iCUE file by hand. CapellixQuiet does exactly that for you: cleanly, with a backup, switchable on and off, and fully undoable.

<p align="center"><a href="https://github.com/Hendrik4K/CapellixQuiet/releases/latest/download/CapellixQuiet-Setup.exe"><img src="docs/badges/download-windows.svg" height="64" alt="Download for Windows 10 / 11"></a></p>

<p align="center"><img src="docs/setup-demo-en.gif" width="820" alt="Demo: download CapellixQuiet-Setup.exe from GitHub, run the quick setup, open the app and switch it on: the pump slows from about 2250 to 2000 RPM"></p>

> **Note.** Corsair advises against running the pump slower. Many people have done so since 2021 without trouble, but keep an eye on your temperatures. Tested so far with an H115i ELITE CAPELLIX and iCUE 4.33.

<details>
<summary><b>🚀 Quick start</b></summary>

1. **Download `CapellixQuiet-Setup.exe`** under **Releases** (on the right).
2. **Start it.** It checks first, without changing anything: Windows, iCUE, the pump, the current "Quiet" value and whether your pump uses "Quiet".
3. **Click "Quick setup (recommended)".** The list above the button says what will happen. No admin prompt.
4. **Done.** The setup checks that everything runs and shows **"Up and running."**. The app's icon (a yellow water drop in a coloured ring) sits in the notification area: in colour means on, grey means off.
5. **In iCUE, set the pump to "Quiet"** under Cooling if it isn't already. The new value only takes effect there.

**Feeling laid-back?** Just hand this prompt to your AI agent (e.g. Claude Code or Codex on your PC). It only checks first and asks you before changing anything.

```text
Help me set up CapellixQuiet (github.com/Hendrik4K/CapellixQuiet) on this Windows PC so that my Corsair iCUE ELITE CAPELLIX pump runs quieter in the "Quiet" preset.
Only check first, and ask me before every change:
1. Windows 10/11 and Corsair iCUE 4 or 5 installed? Is there a Commander Core (USB VID_1B1C, PID 0C1C)?
2. Read %APPDATA%\Corsair\CUE4\cooling\configurations (iCUE 5: CUE5): which value does the predefined "Quiet" pump preset have in <fixedPercents>? Factory is 75.
3. Explain briefly what CapellixQuiet changes, and that Corsair advises against it.
4. Download CapellixQuiet-Setup.exe from the latest GitHub release and only start it after my OK. I'll click through the setup myself.
5. Afterwards read %LOCALAPPDATA%\CapellixQuiet\capellixquiet.log and tell me the last "Status:" line.
```

**Remove:** Windows Settings → **Apps** → **Installed apps** → CapellixQuiet → **Uninstall**. Starting the setup file again also offers **Change · Repair · Remove**.

</details>

<details open>
<summary><b>💡 What it does</b></summary>

- **One switch "Quiet pump".** On sets "Quiet" to your level (default 60 %, about 1960 RPM). Off puts back iCUE's factory value (75 %, about 2250 RPM).
- **Level 50–70 %.** The pump firmware doesn't go below about 1950 RPM, so 50 % and 60 % sound almost the same.
- **iCUE restarts briefly** when the value really changes, like in the forum guide (iCUE is ended, not closed, otherwise it writes its old value back). If iCUE wasn't running, it stays closed. If the value is already right, nothing restarts.
- **Watches for resets.** iCUE sometimes writes the factory value back, e.g. after an update. The app notices within a minute and offers "Apply again".
- **Takes over a hand-made fix.** If you already changed the value yourself, the setup keeps it and doesn't restart iCUE.
- **Undoable.** Before every change the iCUE file is backed up (the newest 5 are kept), and each change is written to a journal with its old value. "Remove" puts "Quiet" back to the value from before installing and deletes everything the setup created.

</details>

<details>
<summary><b>🧰 Requirements</b></summary>

- Windows 10 or 11
- Corsair iCUE 4 or 5, started at least once
- An iCUE ELITE CAPELLIX cooler (H100i, H115i, H150i, H170i ELITE CAPELLIX; iCUE shows it as a Commander Core). Other pumps are left untouched: CapellixQuiet only changes "Quiet" presets of the pump types it finds in your iCUE profiles.
- No admin rights. Everything lives in your user profile.

</details>

<details>
<summary><b>🧩 Together with IcueAuraBridge</b></summary>

If you also have [IcueAuraBridge](https://github.com/Hendrik4K/IcueAuraBridge) installed (ASUS mainboard and graphics card in iCUE), CapellixQuiet becomes **"RGB & Cooling"**: one window, one tray icon and one desktop icon (the puzzle) for both.

- The **ASUS RGB** card on top shows whether iCUE loaded the bridge and which devices it found. **Change / Repair** opens IcueAuraBridge's setup.
- **Quiet pump** sits below it as usual.
- Both stay separate programs: each can be installed, updated and removed on its own. Remove one, and the other gets its own icon back.

</details>

<details>
<summary><b>⚙️ Settings and troubleshooting</b></summary>

Everything is set in the app: switch, level, and via the setup (**Change**) autostart and the start menu entry. There's nothing to edit by hand.

| What | Where |
|---|---|
| App | `%LOCALAPPDATA%\Programs\CapellixQuiet\CapellixQuiet.exe` |
| Settings, log, journal, backups | `%LOCALAPPDATA%\CapellixQuiet\` |
| iCUE file that gets changed | `%APPDATA%\Corsair\CUE4\cooling\configurations` (iCUE 5: `CUE5`) |

- **The pump is still loud.** In iCUE under Cooling, the pump must be set to **"Quiet"**. The app's **Status** section says whether it is.
- **The value jumps back to 75 %.** iCUE reset it. Click the notification or **Apply again** in the app.
- **Something looks wrong.** Click **Report a problem** in the app or setup. It opens a GitHub issue with the last log lines already attached (your user name is removed).
- `capellixquiet.log` writes a `Status:` line when something changes, e.g. `Status: iCUE 4.33.138 running, Quiet 60 % (target 60 %, fix on), pump uses Quiet: yes`.

</details>

<details>
<summary><b>⚡ Technology and safety</b></summary>

- **What exactly changes:** in iCUE's `cooling\configurations` file, only the number in `<fixedPercents>` of the predefined "Quiet" pump presets (`pumpMode` 0) of your pump type. Profiles, fan curves and everything else stay as they are.
- **How:** iCUE is ended (only if it was running), the file is backed up and checked, the new value is written via a temporary file, and iCUE is started again with its own launcher.
- **Installation:** one exe for setup and app, copied to your user profile. Start menu entry, autostart (`HKCU\…\Run`) and the "Apps" entry (`HKCU\…\Uninstall\CapellixQuiet`) are created per user. Every change goes into `journal.log`, and "Remove" works through it backwards.
- **Online:** only when you click **Check for updates** (GitHub releases API) or **Report a problem**. Updates are only downloaded from this repo's releases.

**Build it yourself:** no Visual Studio needed, the C# compiler of .NET Framework 4 is part of Windows:

```powershell
.\build.ps1            # -> bin\CapellixQuiet.exe
.\build.ps1 -Package   # -> dist\CapellixQuiet-Setup.exe (+ .sha256)
```

**Release:** upload `dist\CapellixQuiet-Setup.exe` and `.sha256` under exactly these names, with no version number in the file name. The download button at the top points to `releases/latest/download/CapellixQuiet-Setup.exe` and breaks otherwise.

</details>

## Credits and license

The workaround comes from the users in the [Corsair forum thread](https://forum.corsair.com/forums/topic/164839-request-icue-elite-capellix-lower-rpm-2000-rpm-for-quiet-profile-via-firmware/page/10/#comment-997816) who found and refined it. Thanks!

GPL-2.0, see [LICENSE](LICENSE). Corsair, iCUE and ELITE CAPELLIX are trademarks of Corsair. CapellixQuiet is a private hobby project and is not affiliated with, endorsed by, or supported by Corsair. Use at your own risk.
