// Records the README media from the real stack. Broker, database and dashboard must be up;
// this script starts and restarts the API and the simulator itself.
// Env: API_DIR (API build output), SIMULATOR_DLL, MEDIA_DIR. Needs ffmpeg, asciinema and agg on PATH.
import { chromium } from 'playwright';
import { spawn, execFileSync } from 'node:child_process';
import { mkdirSync, openSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const root = resolve(import.meta.dirname, '../..');
const out = resolve(process.env.MEDIA_DIR ?? 'media');
const raw = join(out, 'raw');
const dashboard = 'http://localhost:5173';
const api = 'http://localhost:5080';
const viewport = { width: 1280, height: 860 };
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
mkdirSync(raw, { recursive: true });

// ---------- processes ----------
let apiProcess;
async function startApi() {
  const log = openSync('/tmp/api.log', 'a');
  apiProcess = spawn('dotnet', ['MiniFactoryIoT.Api.dll'], {
    cwd: process.env.API_DIR,
    env: { ...process.env, ASPNETCORE_ENVIRONMENT: 'Development', ASPNETCORE_URLS: api },
    stdio: ['ignore', log, log],
  });
  for (let i = 0; i < 60; i++) {
    try {
      if ((await fetch(`${api}/health`)).ok) return;
    } catch { /* not up yet */ }
    await sleep(1000);
  }
  throw new Error('API did not start');
}
async function stopApi() {
  apiProcess.kill('SIGTERM');
  await new Promise((r) => apiProcess.once('exit', r));
}

let simulator;
function startSimulator(seed) {
  simulator = spawn('dotnet', [process.env.SIMULATOR_DLL, '--interval-seconds', '1', '--seed', String(seed)], { stdio: 'ignore' });
}
async function stopSimulator() {
  if (!simulator) return;
  simulator.kill('SIGINT');
  await new Promise((r) => simulator.once('exit', r));
  simulator = undefined;
}

// ---------- manual messages, exactly like scripts/publish-sample.sh ----------
let produced = 0;
async function syncCounter() {
  produced = (await (await fetch(`${api}/api/machines/CONVEYOR-001`)).json()).totalProduced ?? 0;
}
function publish(temperatureCelsius, { isRunning = true, step = 2 } = {}) {
  if (isRunning) produced += step;
  const payload = JSON.stringify({
    messageId: crypto.randomUUID(),
    machineId: 'CONVEYOR-001',
    timestampUtc: new Date().toISOString().replace(/\.\d{3}Z$/, 'Z'),
    temperatureCelsius,
    isRunning,
    totalProduced: produced,
    source: 'manual-test',
  });
  execFileSync('docker', ['compose', '-f', 'infrastructure/docker-compose.yml', 'exec', '-T', 'mosquitto',
    'mosquitto_pub', '-t', 'factory/line-1/conveyor-001/telemetry', '-q', '1', '-s'], { cwd: root, input: payload });
}
async function play(sequence, gapMs = 1000) {
  for (const item of sequence) {
    const [t, opts] = Array.isArray(item) ? item : [item, {}];
    publish(t, opts);
    await sleep(gapMs);
  }
}

// ---------- video ----------
function ffmpeg(args) {
  execFileSync('ffmpeg', ['-loglevel', 'error', '-y', ...args]);
}
function toGif(webm, gif, { start = 0, box, width = 880, fps = 10 }) {
  const crop = box ? `crop=${box.w}:${box.h}:${box.x}:${box.y},` : '';
  const scale = `scale='min(${width},iw)':-2:flags=lanczos`;
  const palette = join(raw, 'palette.png');
  ffmpeg(['-ss', String(start), '-i', webm, '-vf', `${crop}fps=${fps},${scale},palettegen=max_colors=128:stats_mode=diff`, palette]);
  ffmpeg(['-ss', String(start), '-i', webm, '-i', palette, '-lavfi',
    `${crop}fps=${fps},${scale}[x];[x][1:v]paletteuse=dither=none:diff_mode=rectangle`, join(out, gif)]);
  console.log(`  -> ${gif}`);
}

async function boxOf(page, selectors, pad = 10) {
  const boxes = [];
  for (const s of selectors) {
    const b = await page.locator(s).first().boundingBox();
    if (b) boxes.push(b);
  }
  if (!boxes.length) throw new Error(`nothing to crop for ${selectors}`);
  const x = Math.max(0, Math.min(...boxes.map((b) => b.x)) - pad);
  const y = Math.max(0, Math.min(...boxes.map((b) => b.y)) - pad);
  const right = Math.min(viewport.width, Math.max(...boxes.map((b) => b.x + b.width)) + pad);
  const bottom = Math.min(viewport.height, Math.max(...boxes.map((b) => b.y + b.height)) + pad);
  const even = (n) => Math.floor(n / 2) * 2;
  return { x: even(x), y: even(y), w: even(right - x), h: even(bottom - y) };
}

/**
 * Records one scene. `scene(page, ctx)` drives it; ctx.measure(name, selectors) remembers a crop box.
 * Output: <full>.gif of the whole viewport (if `full`), plus one GIF per crop.
 */
async function record(name, scene, { full, crops = [], url = dashboard, ready = '.kpis', retryIf } = {}) {
  for (let attempt = 1; attempt <= 4; attempt++) {
    const browser = await chromium.launch();
    const context = await browser.newContext({ viewport, recordVideo: { dir: raw, size: viewport } });
    const opened = Date.now();
    const page = await context.newPage();
    await page.goto(url);
    await page.waitForSelector(ready, { timeout: 30_000 });
    if (retryIf) await page.waitForFunction(retryIf.clear, null, { timeout: 90_000, polling: 500 });
    await sleep(800);
    const start = (Date.now() - opened) / 1000;
    const boxes = {};
    let spoiled = false;
    const watcher = retryIf && setInterval(async () => {
      spoiled ||= await page.evaluate(retryIf.clear).then((ok) => !ok).catch(() => false);
    }, 300);
    await scene(page, { measure: async (key, selectors) => { boxes[key] = await boxOf(page, selectors); } });
    if (watcher) clearInterval(watcher);
    const video = page.video();
    await context.close();
    await browser.close();
    if (spoiled) {
      console.log(`${name}: layout changed during the take, again (${attempt})`);
      continue;
    }
    const webm = await video.path();
    console.log(`recorded ${name}`);
    if (full) toGif(webm, full, { start, fps: 8 });
    for (const c of crops) toGif(webm, c.gif, { start, box: boxes[c.box], width: c.width ?? 880, fps: 12 });
    return;
  }
  throw new Error(`${name}: could not get a clean take`);
}

const noAlarmBanner = { clear: () => !document.querySelector('.alarm-line') };

// ---------- terminal recordings (real commands, typed out for readability) ----------
function terminal(name, script, { cols = 100, rows = 16 } = {}) {
  const cast = join(raw, `${name}.cast`);
  execFileSync('asciinema', ['rec', '--overwrite', '-q', '--cols', String(cols), '--rows', String(rows),
    '-c', `bash ${join(import.meta.dirname, script)}`, cast], { cwd: root, stdio: 'inherit', env: process.env });
  execFileSync('agg', ['--font-size', '15', '--theme', 'github-dark', '--idle-time-limit', '2', '--last-frame-duration', '4',
    cast, join(out, `${name}.gif`)]);
  console.log(`  -> ${name}.gif`);
}

// =====================================================================================

await startApi();
startSimulator(7);
await sleep(40_000); // some history for the chart

// 1. Live dashboard, plus close-ups of the key figures and the chart.
await record('live', async (page, ctx) => {
  await ctx.measure('kpis', ['.kpis']);
  await ctx.measure('chart', ['.chart']);
  await sleep(12_000);
  await page.screenshot({ path: join(out, 'dashboard.png') });
}, {
  full: '01-live-dashboard.gif',
  crops: [{ gif: 'tour-kpis.gif', box: 'kpis' }, { gif: 'tour-chart.gif', box: 'chart' }],
  retryIf: noAlarmBanner,
});

// 2. The simulator in a terminal, and a subscriber watching the topic.
terminal('term-simulator', 'term-simulator.sh', { cols: 92, rows: 19 });
terminal('term-subscribe', 'term-subscribe.sh', { cols: 120, rows: 17 });

await stopSimulator();
await syncCounter();
await play([76, 75.5]);

// 3. Temperature climbs through both limits and falls back.
await record('alarm', async () => {
  await play([79, 82, 84.5, 86.2, 88.4, 90.1, 92.6, 94.3, 96.1, 97.4, 96.8, 93.2, 89.5, 85.7, 82.4, 79.8, 77.1, 75.6]);
  await sleep(2500);
}, { full: '02-alarm.gif' });

// 4. Close-up: banner and cards while a Warning is open and it escalates to Critical.
await play([84, 87.6], 1500);
await record('escalation', async (page, ctx) => {
  await play([89.4, 91.2, 93.5]);
  await play([95.8, 97.1, 96.4], 1300);
  await ctx.measure('top', ['.alarm-line', '.kpis']);
  await ctx.measure('list', ['.alarms']);
  await play([94.2, 92.4, 90.6, 88.9, 87.7], 1300);
  await sleep(1500);
}, { crops: [{ gif: 'tour-alarm-banner.gif', box: 'top' }, { gif: 'tour-alarm-list.gif', box: 'list', width: 520 }] });
await play([81, 78.5, 76]);

// 5. The belt stops: state flips, counter holds, motor cools; then it starts again.
await record('stopped', async (page, ctx) => {
  await ctx.measure('kpis', ['.kpis']);
  await play([75.8, 76.1]);
  await play([[74.6, { isRunning: false }], [73.1, { isRunning: false }], [71.8, { isRunning: false }],
    [70.7, { isRunning: false }], [69.9, { isRunning: false }]]);
  await play([70.4, 71.2, 72.0]);
  await sleep(1000);
}, { crops: [{ gif: 'tour-stopped.gif', box: 'kpis' }] });

// 6. No data for 10 s: Offline and "last known"; then data again.
await record('offline', async (page, ctx) => {
  await ctx.measure('top', ['.machine', '.kpis']);
  await sleep(14_000);
  startSimulator(11);
  await sleep(6_000);
}, { full: '03-offline-and-back.gif', crops: [{ gif: 'tour-offline.gif', box: 'top' }] });

// 7. The API restarts: the dashboard shows the lost connection, reconnects and catches up.
await record('api-restart', async (page, ctx) => {
  await ctx.measure('top', ['.topbar', '.machine']);
  await sleep(2000);
  await stopApi();
  await sleep(9_000);
  await startApi();
  await page.waitForSelector('.feed--live', { timeout: 60_000 });
  await sleep(5_000);
}, { full: '04-api-restart.gif', crops: [{ gif: 'tour-connection.gif', box: 'top' }], retryIf: noAlarmBanner });

// 8. Duplicate handling, seen from a terminal.
terminal('term-duplicate', 'term-duplicate.sh', { cols: 100, rows: 18 });

// 9. Swagger: call GET /api/machines/{machineId}.
await record('swagger', async (page) => {
  const op = page.locator('.opblock-summary-path[data-path="/api/machines/{machineId}"]').first();
  await op.click();
  await sleep(800);
  const block = page.locator('.opblock.is-open').first();
  await block.locator('button.try-out__btn').click();
  await sleep(600);
  await block.locator('input[placeholder="machineId"]').pressSequentially('CONVEYOR-001', { delay: 60 });
  await sleep(500);
  await block.locator('button.execute').click();
  await block.locator('.responses-wrapper .highlight-code').first().waitFor();
  await sleep(500);
  await block.locator('.request-url').first().evaluate((el) => el.scrollIntoView({ block: 'start', behavior: 'smooth' }));
  await sleep(3500);
}, { full: '06-swagger.gif', url: `${api}/swagger`, ready: '.opblock' });

{
  const browser = await chromium.launch();
  const page = await browser.newPage({ viewport: { width: 1280, height: 900 } });
  await page.goto(`${api}/swagger`);
  await page.waitForSelector('.opblock');
  await page.screenshot({ path: join(out, 'swagger.png') });
  await browser.close();
}

await stopSimulator();
await stopApi();
writeFileSync(join(out, 'README.txt'), 'Recorded by .github/workflows/demo-media.yml\n');
