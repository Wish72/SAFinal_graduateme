import type { Course, Slot } from './types';

export const DAY_NAMES = ['日', '一', '二', '三', '四', '五', '六'];

/** 節次 1~13 的上課時間（長庚：每節 08:10 起、每節 50 分） */
export const PERIODS = Array.from({ length: 13 }, (_, i) => {
    const h = 8 + i + (i >= 4 ? 1 : 0); // 第 5 節起跳過午休（12:10 無課）
    const pad = (n: number) => String(n).padStart(2, '0');
    return { no: i + 1, start: `${pad(h)}:10`, end: `${pad(h + 1)}:00` };
});

/** 選課實施辦法第 9 條：每學期最低 12 學分（最高年級 9 學分）、上限 25 學分 */
export const CREDIT_MIN = 12;
export const CREDIT_MIN_SENIOR = 9;
export const CREDIT_MAX = 25;

export function slotsOverlap(a: Slot, b: Slot): boolean {
    return a.day === b.day && a.start <= b.end && b.start <= a.end;
}

export function coursesOverlap(a: Course, b: Course): boolean {
    return a.slots.some(s => b.slots.some(t => slotsOverlap(s, t)));
}

/**
 * 把 incoming 放進課表時，會被取代的課：
 * 1. 時間衝突的課
 * 2. 同一科目代號的其他班（同一門課不能修兩次）
 */
export function findReplaced(plan: Course[], incoming: Course): Course[] {
    return plan.filter(c => c.id !== incoming.id && (c.code === incoming.code || coursesOverlap(c, incoming)));
}

/** 放入課程：直接置換衝突的課，回傳新課表與被換掉的課 */
export function placeCourse(plan: Course[], incoming: Course): { plan: Course[]; replaced: Course[] } {
    if (plan.some(c => c.id === incoming.id)) return { plan, replaced: [] };
    const replaced = findReplaced(plan, incoming);
    const ids = new Set(replaced.map(c => c.id));
    return { plan: [...plan.filter(c => !ids.has(c.id)), incoming], replaced };
}

export function totalCredits(plan: Course[]): number {
    return plan.reduce((sum, c) => sum + c.credits, 0);
}

/** 依科目代號給固定顏色，同一門課每次顏色一樣 */
const PALETTE = ['#4f7cff', '#e8833a', '#2fa36b', '#c2459a', '#8a63d2', '#d4a72c', '#2c9fb8', '#d9534f', '#5f8f3e', '#b5653d'];
export function courseColor(code: string): string {
    let h = 0;
    for (const ch of code) h = (h * 31 + ch.charCodeAt(0)) >>> 0;
    return PALETTE[h % PALETTE.length];
}

export function isRequired(c: Course): boolean {
    return c.type.includes('必修');
}
