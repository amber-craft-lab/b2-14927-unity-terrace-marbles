// Serves builds/WebGL locally, plays level 1 with real mouse and keyboard input in headless Chromium,
// and fails on any console error. No window is ever shown.
import { createServer } from "node:http";
import { readFile, mkdir, writeFile, readdir } from "node:fs/promises";
import { existsSync } from "node:fs";
import { fileURLToPath } from "node:url";
import path from "node:path";
import { chromium } from "playwright";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
const site = path.join(root, "builds", "WebGL");
const outDir = path.join(root, "out", "webgl");
const level = JSON.parse(await readFile(path.join(root, "reference", "Assets", "StreamingAssets", "levels", "L01.json"), "utf8"));

const types = {
  ".html": "text/html; charset=utf-8", ".js": "application/javascript", ".wasm": "application/wasm",
  ".json": "application/json", ".css": "text/css", ".png": "image/png"
};

const server = createServer(async (request, response) => {
  const url = decodeURIComponent(new URL(request.url, "http://localhost").pathname);
  const file = path.join(site, url === "/" ? "index.html" : url);
  if (!file.startsWith(site + path.sep)) { response.writeHead(403).end(); return; }
  try {
    const body = await readFile(file);
    response.writeHead(200, { "Content-Type": types[path.extname(file)] || "application/octet-stream" });
    response.end(body);
  } catch {
    response.writeHead(404).end();
  }
});

// Uses the browser Playwright expects, or any headless shell already installed on this machine.
async function launch() {
  const options = {
    headless: true,
    args: ["--use-angle=swiftshader", "--enable-unsafe-swiftshader", "--ignore-gpu-blocklist", "--mute-audio"]
  };
  try {
    return await chromium.launch(options);
  } catch (error) {
    const cache = path.join(process.env.LOCALAPPDATA || "", "ms-playwright");
    const folders = existsSync(cache) ? (await readdir(cache)).filter(n => n.startsWith("chromium_headless_shell-")) : [];
    for (const folder of folders.sort().reverse()) {
      const exe = path.join(cache, folder, "chrome-headless-shell-win64", "chrome-headless-shell.exe");
      if (existsSync(exe)) return chromium.launch({ ...options, executablePath: exe });
    }
    throw error;
  }
}

const errors = [];
const messages = [];
const checks = {};
let browser;

async function waitForLine(text, timeout = 60000) {
  const end = Date.now() + timeout;
  while (Date.now() < end) {
    if (messages.some(m => m.includes(text))) return true;
    await new Promise(r => setTimeout(r, 100));
  }
  throw new Error("timed out waiting for console line: " + text);
}

try {
  if (!existsSync(path.join(site, "index.html"))) throw new Error("builds/WebGL is missing");
  await mkdir(outDir, { recursive: true });
  await new Promise(r => server.listen(0, "127.0.0.1", r));
  browser = await launch();
  const page = await browser.newPage({ viewport: { width: 1280, height: 720 }, deviceScaleFactor: 1 });
  page.on("console", m => {
    messages.push(m.text());
    if (m.type() === "error") errors.push(m.text());
  });
  page.on("pageerror", e => errors.push("pageerror: " + e.message));
  page.on("requestfailed", r => errors.push("requestfailed: " + r.url().replace(/^https?:\/\/[^/]+/, "")));

  await page.goto(`http://127.0.0.1:${server.address().port}/`, { waitUntil: "load" });
  await waitForLine("[marble] ready", 180000);
  checks.loaded = true;
  const pause = ms => page.waitForTimeout(ms);
  const click = async (x, y) => { await page.mouse.move(x, y); await pause(150); await page.mouse.down(); await pause(120); await page.mouse.up(); await pause(300); };
  await pause(1000);
  await page.screenshot({ path: path.join(outDir, "1-select.png") });

  // The layout is a 1280x720 virtual screen with 72 pixels per world unit.
  await click(640, 197);
  await waitForLine("[marble] level L01 ready");
  checks.levelOpened = true;
  let angle = 0;
  let placed = 0;
  for (const move of level.solution) {
    await click(75, 26);
    while (angle !== move.angle) {
      const up = move.angle > angle;
      await page.keyboard.press(up ? "KeyQ" : "KeyE", { delay: 100 });
      angle += up ? 15 : -15;
      await pause(150);
    }
    await click(Math.round(640 + move.x * 72), Math.round(360 - move.y * 72));
    placed++;
    const end = Date.now() + 15000;
    while (messages.filter(m => m.includes("[marble] place " + move.item + " OK")).length < placed && Date.now() < end) await pause(100);
    if (messages.filter(m => m.includes("[marble] place " + move.item + " OK")).length < placed) throw new Error("placement " + placed + " was not accepted");
  }
  checks.placements = placed;
  await page.screenshot({ path: path.join(outDir, "2-build.png") });
  await click(828, 26);
  await waitForLine("[marble] run L01");
  await waitForLine("[marble] result Win", 120000);
  checks.firstLevelWon = true;
  await pause(500);
  await page.screenshot({ path: path.join(outDir, "3-win.png") });
} catch (error) {
  errors.push(error.message);
} finally {
  if (browser) await browser.close();
  server.close();
}

const passed = errors.length === 0 && checks.firstLevelWon === true;
await mkdir(outDir, { recursive: true });
await writeFile(path.join(outDir, "report.json"), JSON.stringify({ passed, checks, consoleErrors: errors, consoleLines: messages.filter(m => m.includes("[marble]")) }, null, 2));
console.log(`WEBGL loaded=${!!checks.loaded} levelOpened=${!!checks.levelOpened} placements=${checks.placements || 0} firstLevelWon=${!!checks.firstLevelWon} consoleErrors=${errors.length}`);
for (const e of errors.slice(0, 10)) console.log("  ERROR " + e);
console.log("WEBGL " + (passed ? "PASS" : "FAIL"));
process.exit(passed ? 0 : 1);
