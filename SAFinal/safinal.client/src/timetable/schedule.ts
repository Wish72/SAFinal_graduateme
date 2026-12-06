import type { Course, Slot } from './types';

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

export function totalCredits(plan: Course[]): number {
    return plan.reduce((sum, c) => sum + c.credits, 0);
}

/** 一筆志願的推導結果 */
export type PrefReason = { kind: 'same' | 'clash'; by: number };
export interface PrefEntry {
    course: Course;
    /** 志願序，從 1 開始 */
    rank: number;
    status: 'in' | 'out';
    /** 落選原因：被第 by 志願擋下 */
    reason?: PrefReason;
    /** 排入但累計學分已超過上限 */
    overCap: boolean;
}
export interface Resolution {
    entries: PrefEntry[];
    accepted: Course[];
    credits: number;
    /** 25 學分線畫在這個志願序之前；沒有超過時為 null */
    capLineBefore: number | null;
}

/**
 * 依志願序推導課表（BR-07①～③）：從第 1 志願往下，與已排入的課同科目或衝堂就落選，
 * 落選的課不擋後面的志願；學分超過上限仍排入，只標記 overCap（BR-07④）。
 */
export function resolvePreferences(prefs: Course[]): Resolution {
    const accepted: { course: Course; rank: number }[] = [];
    const entries: PrefEntry[] = [];
    let credits = 0;
    let capLineBefore: number | null = null;
    prefs.forEach((course, i) => {
        const rank = i + 1;
        const same = accepted.find(a => a.course.code === course.code);
        const clash = same ? undefined : accepted.find(a => coursesOverlap(a.course, course));
        if (same || clash) {
            entries.push({ course, rank, status: 'out', reason: { kind: same ? 'same' : 'clash', by: (same ?? clash)!.rank }, overCap: false });
            return;
        }
        credits += course.credits;
        if (credits > CREDIT_MAX && capLineBefore === null) capLineBefore = rank;
        accepted.push({ course, rank });
        entries.push({ course, rank, status: 'in', overCap: credits > CREDIT_MAX });
    });
    return { entries, accepted: accepted.map(a => a.course), credits, capLineBefore };
}

/**
 * 拖進課表＝優先排入：插在它衝到的已排入課程中志願最前面的那一門之前；
 * 沒有衝到就接在最後。已在清單裡的課先拿掉再插。
 */
export function insertForPlacement(prefs: Course[], incoming: Course): Course[] {
    const rest = prefs.filter(c => c.id !== incoming.id);
    const { accepted } = resolvePreferences(rest);
    const hit = new Set(findReplaced(accepted, incoming).map(c => c.id));
    const at = rest.findIndex(c => hit.has(c.id));
    if (at < 0) return [...rest, incoming];
    return [...rest.slice(0, at), incoming, ...rest.slice(at)];
}

/** 把第 from 筆移到第 to 筆的位置（0 起算） */
export function movePreference<T>(list: T[], from: number, to: number): T[] {
    if (from === to || from < 0 || from >= list.length) return list;
    const next = [...list];
    const [item] = next.splice(from, 1);
    next.splice(Math.max(0, Math.min(to, next.length)), 0, item);
    return next;
}

export function isRequired(c: Course): boolean {
    return c.type.includes('必修');
}
