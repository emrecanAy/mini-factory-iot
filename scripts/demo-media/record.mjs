// Records the README media from a running stack: broker + API + dashboard must already be up.
// SIMULATOR_DLL points at the built simulator; MEDIA_DIR is where the .webm/.png files go.
import { chromium } from 'playwright';
import { spawn, execFileSync } from 'node:child_process';
import { mkdirSync, readdirSync, renameSync } from 'node:fs';
import { join, resolve } from 'node:path';

const root = resolve(import.meta.dirname, '../..');
const out = resolve(process.env.MEDIA_DIR ?? 'media-raw');
const dashboard = process.env.DASHBOARD_URL ?? 'http://localhost:5173';
const api = process.env.API_URL ?? 'http://localhost:5080';
const simulatorDll = process.env.SIMULATOR_DLL;
const viewport = { width: 1280, height: 860 };
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
mkdirSync(out, { recursive: true });

let simulator;
function startSimulator(seed) {
  simulator = spawn('dotnet', [simulatorDll, '--interval-seconds', '1', '--seed', String(seed)], { stdio: 'inherit' });
}
async function stopSimulator() {
  if (!simulator) return;
  simulator.kill('SIGINT');
  await new Promise((r) => simulator.once('exit', r));
  simulator = undefined;
}

async function machine() {
  const res = await fetch(`${api}/api/machines/CONVEYOR-001`);
  return res.json();
}

// Publishes one message through the broker container, exactly like scripts/publish-sample.sh.
function publish(temperatureCelsius, totalProduced, isRunning = true) {
  const payload = JSON.stringify({
    messageId: crypto.randomUUID(),
    machineId: 'CONVEYOR-001',
    timestampUtc: new Date().toISOString().replace(/\.\d{3}Z$/, 'Z'),
    temperatureCelsius,
    isRunning,
    totalProduced,
    source: 'manual-test',
  });
  execFileSync('docker', ['compose', '-f', 'infrastructure/docker-compose.yml', 'exec', '-T', 'mosquitto',
    'mosquitto_pub', '-t', 'factory/line-1/conveyor-001/telemetry', '-q', '1', '-s'], { cwd: root, input: payload });
}

async function record(name, scene) {
  const browser = await chromium.launch();
  const context = await browser.newContext({ viewport, recordVideo: { dir: out, size: viewport } });
  const page = await context.newPage();
  await page.goto(dashboard);
  await page.waitForSelector('.grid', { timeout: 30_000 });
  await sleep(1500);
  await scene(page);
  const video = page.video();
  await context.close();
  renameSync(await video.path(), join(out, `${name}.webm`));
  await browser.close();
  console.log(`recorded ${name}`);
}

// Warm-up: some history so the chart is not empty.
startSimulator(7);
await sleep(45_000);

await record('01-live-dashboard', async (page) => {
  await sleep(12_000);
  await page.screenshot({ path: join(out, 'dashboard.png'), fullPage: true });
});

await stopSimulator();
let { totalProduced } = await machine();
const ramp = [79, 82, 84.5, 86.2, 88.4, 90.1, 92.6, 94.3, 96.1, 97.4, 96.8, 93.2, 89.5, 85.7, 82.4, 79.8, 77.1, 75.6];

await record('02-alarm', async () => {
  for (const t of ramp) {
    totalProduced += 2;
    publish(t, totalProduced);
    await sleep(t >= 95 ? 1600 : 1000);
  }
  await sleep(2500);
});

await record('03-offline-and-back', async () => {
  // No messages: after 10 s the machine is shown as offline.
  await sleep(14_000);
  startSimulator(11);
  await sleep(6_000);
});
await stopSimulator();

// Full page of the Swagger UI as a still.
{
  const browser = await chromium.launch();
  const page = await browser.newPage({ viewport: { width: 1280, height: 900 } });
  await page.goto(`${api}/swagger`);
  await page.waitForSelector('.opblock', { timeout: 30_000 });
  await page.screenshot({ path: join(out, 'swagger.png') });
  await browser.close();
}
console.log(readdirSync(out));
