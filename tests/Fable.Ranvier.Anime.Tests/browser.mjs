import fs from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { rolldown } from 'rolldown';
import { chromium } from 'playwright';

const here = path.dirname(fileURLToPath(import.meta.url));
const bundle = await rolldown({ input: path.join(here, 'browser-checks.mjs'), logLevel: 'silent' });
const { output: [chunk] } = await bundle.generate({ format: 'iife', name: 'CssBridge', exports: 'named' });
await bundle.close();
let executablePath = process.env.CSS_CHROMIUM_EXECUTABLE;
if (!executablePath) {
  try { await fs.access(chromium.executablePath()); }
  catch {
    const cache = process.env.LOCALAPPDATA ? path.join(process.env.LOCALAPPDATA, 'ms-playwright') : null;
    if (cache) {
      const versions = (await fs.readdir(cache)).filter(name => /^chromium-\d+$/.test(name)).sort((a, b) => Number(b.split('-')[1]) - Number(a.split('-')[1]));
      for (const version of versions) {
        const candidate = path.join(cache, version, 'chrome-win64/chrome.exe');
        try { await fs.access(candidate); executablePath = candidate; break; } catch {}
      }
    }
  }
}
const browser = await chromium.launch({ headless: true, ...(executablePath ? { executablePath } : {}) });
try {
  const page = await browser.newPage();
  await page.setContent('<!doctype html><html><head></head><body></body></html>');
  await page.addScriptTag({ content: chunk.code });
  if (process.argv.includes('--benchmark')) {
    for (const reactive of [false, true]) {
      const median = await page.evaluate(reactive => globalThis.CssBridge.benchmarkRetargets(reactive, set => {
        const times = [];
        for (let sample = 0; sample < 26; sample++) {
          const start = performance.now();
          for (let i = 1; i <= 16384; i++) set(i);
          if (sample >= 5) times.push((performance.now() - start) * 1e6 / 16384);
        }
        return times.sort((a, b) => a - b)[10];
      }), reactive);
      console.log(reactive ? 'driveCss' : 'Follow.css', median, 'ns/retarget');
    }
  }
  await page.evaluate(() => globalThis.CssBridge.browserExpressions());
  await page.evaluate(() => Promise.race([
    globalThis.CssBridge.waapiCompletion(),
    new Promise((_, reject) => setTimeout(() => reject(new Error('WAAPI completion timed out')), 10000)),
  ]));
  console.log('Chromium: typed CSS expressions and WAAPI completion passed.');
} finally { await browser.close(); }
