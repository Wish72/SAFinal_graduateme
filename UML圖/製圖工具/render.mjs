import fs from 'node:fs/promises';
import path from 'node:path';
import { createRequire } from 'node:module';
import { fileURLToPath, pathToFileURL } from 'node:url';
import os from 'node:os';

const toolDir = path.dirname(fileURLToPath(import.meta.url));
const outputDir = path.dirname(toolDir);
const dependencyDir = process.env.UML_RENDERER_DIR || path.join(os.homedir(), '.cache', 'codex-diagrams', 'mermaid-12.3.0');
const require = createRequire(path.join(dependencyDir, 'package.json'));
const puppeteer = require('puppeteer');
const { renderMermaid } = await import(pathToFileURL(require.resolve('@mermaid-js/mermaid-cli')).href);
const diagrams = JSON.parse(await fs.readFile(path.join(toolDir, 'diagrams.json'), 'utf8'));
const config = JSON.parse(await fs.readFile(path.join(toolDir, 'mermaid.config.json'), 'utf8'));
const selection = process.argv.slice(2);
const selected = selection.length ? diagrams.filter(d => selection.some(s => d.file.startsWith(s))) : diagrams;
const chromeRoot = path.join(os.homedir(), '.cache', 'puppeteer', 'chrome');
const chromeBuilds = (await fs.readdir(chromeRoot)).filter(s => s.startsWith('win64-')).sort().reverse();
const executablePath = process.env.UML_CHROME_PATH || path.join(chromeRoot, chromeBuilds[0], 'chrome-win64', 'chrome.exe');
const svgDir = path.join(outputDir, 'SVG向量檔');
await fs.mkdir(svgDir, { recursive: true });
const browser = await puppeteer.launch({ executablePath, headless: true });
const escape = value => String(value).replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;').replaceAll('"', '&quot;');
const records = [];

try {
  for (const item of selected) {
    console.log(`Rendering ${item.file}`);
    const definition = await fs.readFile(path.join(outputDir, 'Mermaid原始檔', `${item.file}.mmd`), 'utf8');
    const result = await renderMermaid(browser, definition, 'svg', {
      backgroundColor: 'white',
      fontEmbed: false,
      viewport: { width: 2000, height: 1400, deviceScaleFactor: 1 },
      mermaidConfig: config,
      svgId: `uml-${item.file.slice(0, 4).replace(/[^a-zA-Z0-9]/g, '')}`
    });
    let svg = new TextDecoder().decode(result.data);
    const svgPath = path.join(svgDir, `${item.file}.svg`);
    await fs.writeFile(svgPath, svg, 'utf8');
    const page = await browser.newPage();
    await page.setViewport({ width: 1800, height: 1400, deviceScaleFactor: 2 });
    await page.setContent(`<!doctype html><html lang="zh-Hant"><meta charset="utf-8"><style>
      * { box-sizing: border-box; }
      html, body { margin: 0; background: #ffffff; color: #172c43; font-family: "Microsoft JhengHei", Arial, sans-serif; }
      article { padding: 38px 44px 30px; width: 1200px; background: #ffffff; }
      .eyebrow { display: flex; justify-content: space-between; font-size: 15px; font-weight: 600; letter-spacing: .04em; color: #536c85; }
      h1 { font-size: 31px; font-weight: 700; line-height: 1.4; margin: 13px 0 7px; }
      .subtitle { margin: 0; font-size: 18px; line-height: 1.7; color: #52677d; }
      .rule { height: 3px; width: 56px; background: #28796d; margin: 21px 0 24px; }
      .diagram { width: 100%; padding: 10px 0 22px; text-align: center; }
      .diagram > svg { display: block; margin: 0 auto; overflow: hidden; max-width: none !important; }
      footer { border-top: 1px solid #dbe3ec; padding-top: 17px; margin-top: 17px; font-size: 16px; line-height: 1.7; color: #52677d; }
    </style><article><header>
    <div class="eyebrow"><span>長庚大學畢業學分與門檻檢視系統</span><span>${escape(item.type)}</span></div>
    <h1>${escape(item.title)}</h1><p class="subtitle">${escape(item.subtitle)}</p><div class="rule"></div></header>
    <div class="diagram">${svg}</div><footer>${escape(item.footer)}</footer></article></html>`, { waitUntil: 'load' });
    await page.evaluate(async () => { await document.fonts.ready; });
    const dimensions = await page.evaluate(() => {
      const svg = document.querySelector('.diagram > svg');
      const article = document.querySelector('article');
      const nativeWidth = svg.viewBox.baseVal.width;
      const nativeHeight = svg.viewBox.baseVal.height;
      const width = Math.ceil(Math.min(2200, Math.max(1180, nativeWidth + 100)));
      article.style.width = `${width}px`;
      const targetWidth = Math.min(nativeWidth, width - 104);
      svg.setAttribute('width', String(targetWidth));
      svg.setAttribute('height', String(targetWidth * nativeHeight / nativeWidth));
      svg.style.width = `${targetWidth}px`;
      svg.style.height = `${targetWidth * nativeHeight / nativeWidth}px`;
      return { width, nativeWidth, nativeHeight, renderedWidth: targetWidth };
    });
    await page.setViewport({ width: dimensions.width, height: 1400, deviceScaleFactor: 2 });
    const frame = await page.$('article');
    const box = await frame.boundingBox();
    const outputPath = path.join(outputDir, `${item.file}.png`);
    await frame.screenshot({ path: outputPath, type: 'png', captureBeyondViewport: true });
    // Inspect SVG text geometry while it is still rendered with the same fonts as the PNG.
    const textWarnings = await page.evaluate(() => {
      const svg = document.querySelector('.diagram > svg');
      const viewport = svg.getBoundingClientRect();
      return [...svg.querySelectorAll('text')].filter(t => t.textContent.trim()).flatMap(t => {
        const box = t.getBoundingClientRect();
        return box.left < viewport.left - 4 || box.top < viewport.top - 4 || box.right > viewport.right + 4 || box.bottom > viewport.bottom + 4
          ? [{ text: t.textContent, bounds: { left: box.left, top: box.top, right: box.right, bottom: box.bottom } }]
          : [];
      });
    });
    records.push({ file: `${item.file}.png`, ...dimensions, pixelWidth: Math.round(box.width * 2), pixelHeight: Math.round(box.height * 2), textWarnings });
    console.log(`Saved ${item.file}.png (${Math.round(box.width * 2)} x ${Math.round(box.height * 2)})`);
    await page.close();
  }
} finally {
  await browser.close();
}

const reportPath = path.join(toolDir, 'render-report.json');
let previous = [];
try { previous = JSON.parse(await fs.readFile(reportPath, 'utf8')).diagrams || []; } catch {}
const merged = [...previous.filter(p => !records.some(r => r.file === p.file)), ...records].sort((a, b) => a.file.localeCompare(b.file));
const mermaidVersion = JSON.parse(await fs.readFile(path.join(dependencyDir, 'node_modules', 'mermaid', 'package.json'), 'utf8')).version;
await fs.writeFile(reportPath, JSON.stringify({ mermaid: mermaidVersion, scale: 2, diagrams: merged }, null, 2) + '\n', 'utf8');
