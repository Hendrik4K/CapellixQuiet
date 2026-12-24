# Setup demo GIF

Source of `docs/setup-demo-de.gif` and `docs/setup-demo-en.gif`. Built the same way as the IcueAuraBridge demo: the scene is plain HTML/SVG (`scene.html`), `timeline.js` places every element for a time `t`, so each frame can be rendered on its own. On the right is an empty case with the pump, two hoses and the radiator under the top panel; the impeller, the water in the hoses and the noise arcs follow the pump speed.

1. **Record** (only needed when a window changes). Start `rec.ps1 -Out <folder>` in Windows PowerShell 5, then run the setup wizard (Next, Next, Install, Finish with "Open app" ticked), switch the app off, wait until iCUE is back (about 15 s), and switch it on again. Write a marks file with one line per click, `<step> <frame> <x> <y>`, for the steps welcome, check, choose, done, off and on; the frame is the recorded file the click was aimed at. Do this once per language (`language = en` in `settings.ini` before the setup). `rec.ps1` uses PrintWindow, so it only captures the CapellixQuiet windows, even in the background. File names are `<ms>_<pid>.png`.
2. **Build the window images:** `python prep.py <setup-rec-de> <setup-pid-de> <marks-de> <app-rec-de> <app-pid-de> <setup-rec-en> <setup-pid-en> <marks-en> <app-rec-en> <app-pid-en>` writes `shots/de/`, `shots/en/`, `shots/win.js` (with the click targets) and `shots/app-icon.png` (from `src/logo.ico`).
3. **Render:** `node cap.mjs <frames-folder> 12 auto 0 de` (Node 22+, Microsoft Edge). `TIMES=1.5,9.8 node cap.mjs …` renders single moments.
4. **Encode** (ffmpeg):
   ```
   ffmpeg -framerate 12 -i <frames>/f%04d.png -vf "scale=1120:-1:flags=lanczos,palettegen=max_colors=96:stats_mode=diff" pal.png
   ffmpeg -framerate 12 -i <frames>/f%04d.png -i pal.png -lavfi "[0]scale=1120:-1:flags=lanczos[x];[x][1]paletteuse=dither=bayer:bayer_scale=5:diff_mode=rectangle" -loop 0 ../docs/setup-demo-de.gif
   ```

Simplified on purpose: in reality "Quick setup" already sets "Quiet" to 60 %. The GIF keeps the pump fast until the click in the app, so the app's switch is what you see working. No vendor logos, only stylised parts.
