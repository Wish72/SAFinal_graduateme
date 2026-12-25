// 簡報版 UML 渲染：只輸出圖本身（白底、留白），不加標題列與頁尾。
// 用法：node render_present.mjs [檔名前綴...]，例如 node render_present.mjs P04 P05
import fs from 'node:fs/promises';
import path from 'node:path';
import { createRequire } from 'node:module';
import { fileURLToPath, pathToFileURL } from 'node:url';
import os from 'node:os';

const toolDir = path.dirname(fileURLToPath(import.meta.url));
const baseDir = path.dirname(toolDir);
const sourceDir = path.join(baseDir, 'Mermaid原始檔');
const pngDir = path.join(baseDir, 'PNG');
const svgDir = path.join(baseDir, 'SVG向量檔');
const dependencyDir = process.env.UML_RENDERER_DIR || path.join(os.homedir(), '.cache', 'codex-diagrams', 'mermaid-12.3.0');
const require = createRequire(path.join(dependencyDir, 'package.json'));
const puppeteer = require('puppeteer');
const { renderMermaid } = await import(pathToFileURL(require.resolve('@mermaid-js/mermaid-cli')).href);
const config = JSON.parse(await fs.readFile(path.join(toolDir, 'mermaid.config.json'), 'utf8'));
const chromeRoot = path.join(os.homedir(), '.cache', 'puppeteer', 'chrome');
const chromeBuilds = (await fs.readdir(chromeRoot)).filter(s => s.startsWith('win64-')).sort().reverse();
const executablePath = process.env.UML_CHROME_PATH || path.join(chromeRoot, chromeBuilds[0], 'chrome-win64', 'chrome.exe');

const selection = process.argv.slice(2);
const files = (await fs.readdir(sourceDir)).filter(f => f.endsWith('.mmd')).map(f => f.slice(0, -4)).sort()
  .filter(f => !selection.length || selection.some(s => f.startsWith(s)));
await fs.mkdir(pngDir, { recursive: true });
await fs.mkdir(svgDir, { recursive: true });

const browser = await puppeteer.launch({ executablePath, headless: true });
let failed = 0;
try {
  // 沒有 .mmd 的 SVG（swimlane_present.py 手繪的泳道圖）直接截圖成 PNG。
  const handDrawn = (await fs.readdir(svgDir)).filter(f => f.endsWith('.svg')).map(f => f.slice(0, -4))
    .filter(f => !files.includes(f) && (!selection.length || selection.some(s => f.startsWith(s))));
  for (const file of [...files, ...handDrawn].sort()) {
    try {
      let svg;
      if (handDrawn.includes(file)) {
        svg = await fs.readFile(path.join(svgDir, `${file}.svg`), 'utf8');
      } else {
        const definition = await fs.readFile(path.join(sourceDir, `${file}.mmd`), 'utf8');
        const result = await renderMermaid(browser, definition, 'svg', {
          backgroundColor: 'white',
          fontEmbed: false,
          viewport: { width: 2000, height: 1400, deviceScaleFactor: 1 },
          mermaidConfig: config,
          svgId: `p-${file.slice(0, 3)}`
        });
        svg = new TextDecoder().decode(result.data);
        await fs.writeFile(path.join(svgDir, `${file}.svg`), svg, 'utf8');
      }
      const page = await browser.newPage();
      await page.setViewport({ width: 2400, height: 1400, deviceScaleFactor: 2 });
      await page.setContent(`<!doctype html><html lang="zh-Hant"><meta charset="utf-8"><style>
        html, body { margin: 0; background: #fff; font-family: "Microsoft JhengHei", Arial, sans-serif; }
        #frame { display: inline-block; padding: 36px; background: #fff; }
        #frame > svg { display: block; max-width: none !important; }
      </style><div id="frame">${svg}</div></html>`, { waitUntil: 'load' });
      await page.evaluate(async () => { await document.fonts.ready; });
      const frame = await page.$('#frame');
      const box = await frame.boundingBox();
      await frame.screenshot({ path: path.join(pngDir, `${file}.png`), type: 'png', captureBeyondViewport: true });
      console.log(`Saved ${file}.png (${Math.round(box.width * 2)} x ${Math.round(box.height * 2)})`);
      await page.close();
    } catch (error) {
      failed++;
      console.error(`FAILED ${file}: ${error.message.split('\n')[0]}`);
    }
  }
} finally {
  await browser.close();
}
process.exitCode = failed ? 1 : 0;
