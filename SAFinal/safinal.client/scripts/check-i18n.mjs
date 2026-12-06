// 掃描 src/ 裡殘留的中文字元（src/i18n/ 除外，那裡就是語系檔）。
// 略過註解；不在允許清單的中文會讓腳本以非零結束碼結束。
// 執行：npm run check:i18n
import { readdirSync, readFileSync, statSync } from 'node:fs';
import { join, relative, sep } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = fileURLToPath(new URL('..', import.meta.url));
const srcDir = join(root, 'src');

const HAN = /[㐀-鿿＀-￯　-〿]/;

/**
 * 允許清單：[檔案（相對 safinal.client，用 /）, 該行必須符合的片段, 原因]。
 * 每一筆都要說明為什麼這個中文不能改成 t()。
 */
const ALLOW = [
    ['src/auth/authContext.ts', /./, '開發者看的錯誤訊息（元件沒包在 AuthProvider 內），不是使用者介面文字'],
    ['src/layout/DisplayControls.tsx', /中文/, '語言切換鈕：語言名稱以該語言自稱（「中文」「繁體中文」），不隨介面語言變動'],
    ['src/pages/ProfilePage.tsx', /VALUE_KEYS|雙主修:|輔系:/, '修讀方式的資料值對照表（中文值 → 語系鍵），查表後才顯示'],
    ['src/profile/options.ts', /'學士班'|'學士後'/, '學制是後端的資料值，用來組學系選單的值與選擇顯示文字，不是顯示文字'],
    ['src/pages/ProgressPage.tsx', /沿用\|carried over/, '比對後端回傳的適用版本說明（中文或英文），不是顯示文字'],
    ['src/timetable/labels.ts', /系定必修|系定選修|校定必修|校定選修|醫學院|工學院|管理學院|智慧運算學院|通識中心/, '開課資料的課別與學院是中文資料值，這裡是「資料值 → 語系鍵」的對照鍵'],
    ['src/chat/ChatWidget.tsx', /學年度入學/, '比對聊天機器人回傳的反問選項（後端中文資料值），用來帶入年度，不是顯示文字'],
    ['src/timetable/schedule.ts', /'必修'/, '開課資料的課別資料值比對，不是顯示文字'],
];

function walk(dir) {
    const out = [];
    for (const name of readdirSync(dir)) {
        const p = join(dir, name);
        if (statSync(p).isDirectory()) {
            if (relative(srcDir, p).split(sep)[0] === 'i18n') continue;
            out.push(...walk(p));
        } else if (/\.(ts|tsx)$/.test(name)) {
            out.push(p);
        }
    }
    return out;
}

/** 去掉註解：區塊註解可跨行，行內 // 要避開字串裡的 // 。回傳每行去註解後的內容。 */
function stripComments(text) {
    const lines = [];
    let inBlock = false;
    for (const raw of text.split(/\r?\n/)) {
        let out = '';
        let quote = null;
        for (let i = 0; i < raw.length; i++) {
            const c = raw[i];
            const n = raw[i + 1];
            if (inBlock) {
                if (c === '*' && n === '/') {
                    inBlock = false;
                    i++;
                }
                continue;
            }
            if (quote) {
                out += c;
                if (c === '\\') {
                    out += n ?? '';
                    i++;
                } else if (c === quote) {
                    quote = null;
                }
                continue;
            }
            if (c === '/' && n === '*') {
                inBlock = true;
                i++;
                continue;
            }
            if (c === '/' && n === '/') break;
            if (c === "'" || c === '"' || c === '`') quote = c;
            out += c;
        }
        // 模板字串與 JSX 內文可能跨行；以單行為單位處理，已足夠這個專案
        lines.push(out);
    }
    return lines;
}

const bad = [];
let allowed = 0;
for (const file of walk(srcDir)) {
    const rel = relative(root, file).split(sep).join('/');
    const lines = stripComments(readFileSync(file, 'utf8'));
    lines.forEach((line, idx) => {
        // JSX 的 {/* ... */} 註解已被上面處理掉；剩下的才檢查
        if (!HAN.test(line)) return;
        if (ALLOW.some(([f, re]) => f === rel && re.test(line))) {
            allowed++;
            return;
        }
        bad.push(`${rel}:${idx + 1}: ${line.trim()}`);
    });
}

if (bad.length) {
    console.error(`發現 ${bad.length} 行不在允許清單的中文字元：`);
    for (const b of bad) console.error('  ' + b);
    console.error('請改用 t()（加到 src/i18n/zh-TW.ts 與 en.ts），或在 scripts/check-i18n.mjs 的 ALLOW 註明原因。');
    process.exit(1);
}
console.log(`check:i18n 通過：沒有殘留中文（允許清單內 ${allowed} 行）。`);
