import { t } from '../i18n';
/* 首屏舞台的幾何常數（viewBox 480 x 400）。JSX 與時間軸共用，避免兩邊對不上。 */

export const LOOP = 16000;
/** 三幕的起點（毫秒），點擊標記時跳到這裡。 */
export const SCENE_START = [0, 5600, 10100] as const;

export const RING = { cx: 170, cy: 200, r: 78, sw: 22 } as const;
export const RING_C = 2 * Math.PI * RING.r;
export const RING_GOAL = 86 / 128;

/* 一格一學分的小方塊：6 欄 x 3 列，從最下列往上疊 */
export const SQ_N = 18;
const SQ_SIZE = 18;
const SQ_STEP = 22;
const SQ_COLS = 6;
const SQ_X0 = RING.cx - (SQ_COLS * SQ_STEP - 4) / 2;
const SQ_Y0 = RING.cy - (3 * SQ_STEP - 4) / 2;
export const SQ = SQ_SIZE;
export function sqPos(i: number) {
    const r = Math.floor(i / SQ_COLS);
    const c = i % SQ_COLS;
    const x = SQ_X0 + c * SQ_STEP;
    const y = SQ_Y0 + (2 - r) * SQ_STEP;
    return { x, y, cx: x + SQ_SIZE / 2, cy: y + SQ_SIZE / 2 };
}

/* 三條類別橫條 */
export const BAR_X = 292;
export const BAR_W = 160;
export const BAR_H = 16;
export const BARS = [
    { y: 146, label: t('hero.required'), w: 128 },
    { y: 202, label: t('hero.elective'), w: 88 },
    { y: 258, label: t('hero.general'), w: 64 },
] as const;
export const BAR_PENDING_W = 48;

/* 週課表 */
export const GRID = { x: 40, y: 100, cw: 80, rh: 64, cols: 5, rows: 4 } as const;
export interface Block {
    c: number;
    r: number;
    span: number;
    tone: 'amber' | 'ink';
    /** -1 從左側滑入，1 從右側 */
    side: -1 | 1;
}
export const BLOCKS: readonly Block[] = [
    { c: 0, r: 0, span: 2, tone: 'amber', side: -1 },
    { c: 2, r: 0, span: 1, tone: 'ink', side: 1 }, // 這一塊會被新的置換掉
    { c: 1, r: 2, span: 1, tone: 'ink', side: -1 },
    { c: 3, r: 1, span: 2, tone: 'amber', side: 1 },
    { c: 4, r: 0, span: 1, tone: 'ink', side: 1 },
    { c: 2, r: 3, span: 1, tone: 'ink', side: -1 },
];
export const BLOCK_REPLACED = 1;
export const BLOCK_NEW: Block = { c: 2, r: 0, span: 1, tone: 'amber', side: 1 };

export function blockRect(b: Block) {
    const x = GRID.x + GRID.cw * b.c + 4;
    const y = GRID.y + GRID.rh * b.r + 4;
    const w = GRID.cw - 8;
    const h = GRID.rh * b.span - 8;
    return { x, y, w, h, cx: x + w / 2, cy: y + h / 2 };
}

/* 對話泡泡 */
export const TYPING = { x: 40, y: 150, w: 96, h: 56 } as const;
export const ANSWER = { x: 40, y: 140, w: 360, h: 150 } as const;
export const USER_Q = { x: 210, y: 70, w: 230, h: 48 } as const;
export const TAG = { x: 40, y: 304, w: 130, h: 36 } as const;
export const typingCenter = { x: TYPING.x + TYPING.w / 2, y: TYPING.y + TYPING.h / 2 };
export const answerCenter = { x: ANSWER.x + ANSWER.w / 2, y: ANSWER.y + ANSWER.h / 2 };
export const userCenter = { x: USER_Q.x + USER_Q.w / 2, y: USER_Q.y + USER_Q.h / 2 };

/* 預選學分數字的階段：[時間, 值]。給 rAF 直接改 textContent。 */
export const CREDIT_STEPS: ReadonlyArray<readonly [number, number]> = [
    [6830, 3],
    [6920, 6],
    [7010, 9],
    [7100, 12],
    [7190, 15],
    [7280, 18],
    [8500, 15],
    [8750, 18],
];
export const CREDIT_PULSES = [6830, 7280, 8500, 8750] as const;
