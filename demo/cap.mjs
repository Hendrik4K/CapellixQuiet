// Renders scene.html frame by frame with headless Edge over the DevTools protocol (no npm packages).
//   node cap.mjs <outDir> <fps> <seconds|auto> [startSeconds] [lang]     (TIMES=1,2.5 captures only those moments)
import { spawn } from 'node:child_process';
import { mkdirSync, writeFileSync, rmSync } from 'node:fs';
import { pathToFileURL, fileURLToPath } from 'node:url';
import { join, dirname } from 'node:path';
import { tmpdir } from 'node:os';

const [outDir, fps = '15', secsArg = 'auto', start = '0', lang = 'en'] = process.argv.slice(2);
const here = dirname(fileURLToPath(import.meta.url));
const page = pathToFileURL(join(here, 'scene.html')).href;
const profile = join(tmpdir(), 'cq-demo-edge');
mkdirSync(outDir, { recursive: true });
const port = 9334;
const edge = spawn('C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',
  ['--headless=new', '--disable-gpu', '--hide-scrollbars', `--remote-debugging-port=${port}`, `--user-data-dir=${profile}`, 'about:blank'],
  { stdio: 'ignore' });

const sleep = ms => new Promise(r => setTimeout(r, ms));
let targets;
for (let i = 0; i < 50; i++) { try { targets = await (await fetch(`http://127.0.0.1:${port}/json/list`)).json(); break; } catch { await sleep(200); } }
const ws = new WebSocket(targets.find(t => t.type === 'page').webSocketDebuggerUrl);
await new Promise(r => ws.addEventListener('open', r, { once: true }));
let id = 0; const pending = new Map();
ws.addEventListener('message', e => { const m = JSON.parse(e.data); if (m.id && pending.has(m.id)) { pending.get(m.id)(m); pending.delete(m.id); } });
const send = (method, params = {}) => new Promise(r => { const i = ++id; pending.set(i, r); ws.send(JSON.stringify({ id: i, method, params })); });

await send('Emulation.setDeviceMetricsOverride', { width: 1280, height: 720, deviceScaleFactor: 1, mobile: false });
await send('Page.enable');
await send('Page.navigate', { url: page + '?lang=' + lang });
await sleep(1500);
const dur = secsArg === 'auto' ? (await send('Runtime.evaluate', { expression: 'window.DURATION', returnByValue: true })).result.result.value : Number(secsArg);
const times = process.env.TIMES ? process.env.TIMES.split(',').map(Number) : Array.from({ length: Math.round(dur * Number(fps)) }, (_, i) => Number(start) + i / Number(fps));
const n = times.length;
for (let i = 0; i < n; i++) {
  const t = times[i];
  const r = await send('Runtime.evaluate', { expression: `render(${t}); new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r)))`, awaitPromise: true });
  if (r.result?.exceptionDetails) { console.error(JSON.stringify(r.result.exceptionDetails)); break; }
  const shot = await send('Page.captureScreenshot', { format: 'png', clip: { x: 0, y: 0, width: 1280, height: 720, scale: 1 } });
  writeFileSync(join(outDir, `f${String(i).padStart(4, '0')}.png`), Buffer.from(shot.result.data, 'base64'));
}
console.log(`${n} frames -> ${outDir}`);
ws.close(); edge.kill();
await sleep(500); try { rmSync(profile, { recursive: true, force: true }); } catch {}
