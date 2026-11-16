// Wrap the hand-drawn swimlane SVG with the same header/footer style as render.mjs and save the PNG.
import fs from 'node:fs/promises';
import path from 'node:path';
import os from 'node:os';
import { createRequire } from 'node:module';
import { fileURLToPath } from 'node:url';

const toolDir = path.dirname(fileURLToPath(import.meta.url));
const outputDir = path.dirname(toolDir);
const dependencyDir = process.env.UML_RENDERER_DIR || path.join(os.homedir(), '.cache', 'codex-diagrams', 'mermaid-12.3.0');
const puppeteer = createRequire(path.join(dependencyDir, 'package.json'))('puppeteer');
const chromeRoot = path.join(os.homedir(), '.cache', 'puppeteer', 'chrome');
const builds = (await fs.readdir(chromeRoot)).filter(s => s.startsWith('win64-')).sort().reverse();
const executablePath = process.env.UML_CHROME_PATH || path.join(chromeRoot, builds[0], 'chrome-win64', 'chrome.exe');

const file = '02-2b_活動圖_新增修課紀錄_泳道版';
// Kept here (not in diagrams.json) because this diagram is hand-laid-out SVG, not Mermaid.
const item = {
  type: '活動圖 2b（第 2 週學習單）',
  title: '新增修課紀錄（泳道版）',
  subtitle: '對應用例規格書第二份：左側學生泳道、右側系統泳道，例外 E1～E4 都走到明確結果。',
  footer: '由 02-2「個人修課紀錄管理」改寫：只保留新增流程，加入泳道與 E4 取消路徑；修改與刪除仍見 02-2。'
};
const svg = await fs.readFile(path.join(outputDir, 'SVG向量檔', `${file}.svg`), 'utf8');
const esc = v => String(v).replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;');

const browser = await puppeteer.launch({ executablePath, headless: true });
try {
  const page = await browser.newPage();
  await page.setViewport({ width: 1240, height: 1400, deviceScaleFactor: 2 });
  await page.setContent(`<!doctype html><html lang="zh-Hant"><meta charset="utf-8"><style>
    html, body { margin: 0; background: #fff; color: #172c43; font-family: "Microsoft JhengHei", Arial, sans-serif; }
    article { padding: 38px 44px 30px; width: 1208px; box-sizing: border-box; }
    .eyebrow { display: flex; justify-content: space-between; font-size: 15px; font-weight: 600; color: #536c85; }
    h1 { font-size: 31px; margin: 13px 0 7px; } .subtitle { margin: 0; font-size: 18px; line-height: 1.7; color: #52677d; }
    .rule { height: 3px; width: 56px; background: #28796d; margin: 21px 0 24px; }
    footer { border-top: 1px solid #dbe3ec; padding-top: 17px; margin-top: 17px; font-size: 16px; line-height: 1.7; color: #52677d; }
  </style><article><div class="eyebrow"><span>長庚大學畢業學分與門檻檢視系統</span><span>${esc(item.type)}</span></div>
  <h1>${esc(item.title)}</h1><p class="subtitle">${esc(item.subtitle)}</p><div class="rule"></div>
  ${svg}<footer>${esc(item.footer)}</footer></article></html>`, { waitUntil: 'load' });
  await page.evaluate(async () => { await document.fonts.ready; });
  const frame = await page.$('article');
  await frame.screenshot({ path: path.join(outputDir, `${file}.png`), type: 'png', captureBeyondViewport: true });
  console.log('saved', `${file}.png`);
} finally {
  await browser.close();
}
