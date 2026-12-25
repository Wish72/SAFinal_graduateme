import type { Course, GeDomainRef, GeLimits, GeneralEdData, GeRuleSet, Slot } from './types';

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

/** 通識中心的開課單位代碼 */
export const GE_DEPT_ID = 'G000';

/** 課名正規化（與 ARCHITECTURE「GET /api/courses/general-ed」相同）：去空白、全半形括號、全形句點、間隔號、冒號、連字號與破折號 */
export function normalizeCourseName(name: string): string {
    return name.replace(/[\s\uFF08\uFF09()\uFF0E\u30FB:\uFF1A\-\uFF0D\u2014\u2500]/g, '');
}

/** 一門課的通識歸屬：核心或多元的某領域、領域待確認（通識中心開但對不到），或不是核心／多元（null，含規則檔明訂不屬核心或多元的課） */
export type GeTag = GeDomainRef | { group: 'unknown' };

/**
 * 依適用的通識架構建立「課 → 通識歸屬」查詢：先用學校課程查詢的開課序號對照（同一學期才用），
 * 對不到時只對通識中心開的課判斷：課名開頭符合 nonCoreDiverse（如英文專修學習）就不是核心／多元，
 * 否則用該架構的課名清單比對；仍對不到就是領域待確認。
 */
export function makeGeTagger(data: GeneralEdData, ruleSet: GeRuleSet, termId: number): (c: Course) => GeTag | null {
    const sections = data.termId === termId ? data.sections : {};
    const byName = new Map(ruleSet.courses.map(c => [normalizeCourseName(c.name), { group: c.group, domain: c.domain }]));
    const excluded = (ruleSet.perTermLimits.nonCoreDiverse ?? []).map(normalizeCourseName);
    return c => {
        const hit = sections[c.id];
        if (hit) return hit;
        if (c.deptId !== GE_DEPT_ID) return null;
        const name = normalizeCourseName(c.name);
        if (excluded.some(n => name.startsWith(n))) return null;
        return byName.get(name) ?? { group: 'unknown' };
    };
}

/** 依入學學年度選通識架構；找不到涵蓋的就用最後一組（與後端 CommonRulesProvider 相同） */
export function ruleSetForYear(sets: GeRuleSet[], year: number): GeRuleSet | undefined {
    return sets.find(r => (r.admissionYearFrom == null || year >= r.admissionYearFrom) && (r.admissionYearTo == null || year <= r.admissionYearTo))
        ?? sets[sets.length - 1];
}

export interface GeContext {
    tagOf: (c: Course) => GeTag | null;
    limits: GeLimits;
}

/** 一筆志願的推導結果 */
export type PrefReason =
    | { kind: 'same' | 'clash'; by: number }
    /** 核心超過上限（兩個核心領域合計） */
    | { kind: 'core'; by: number[]; max: number }
    /** 多元超過學分上限；credits 為已排入的多元學分 */
    | { kind: 'diverse'; by: number[]; max: number; credits: number };
export interface PrefEntry {
    course: Course;
    /** 志願序，從 1 開始 */
    rank: number;
    status: 'in' | 'alt';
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

const EPS = 1e-9;

/** 排入 course 會不會超過通識每學期上限（BR-07⑦）；超過時回傳原因 */
function geLimitReason(ge: GeContext | undefined, accepted: { course: Course; rank: number }[], course: Course): PrefReason | null {
    if (!ge) return null;
    const tag = ge.tagOf(course);
    if (!tag || tag.group === 'unknown') return null;
    const same = accepted.filter(a => {
        const t = ge.tagOf(a.course);
        return t && t.group === tag.group;
    });
    if (tag.group === 'core') {
        const max = ge.limits.coreMaxCourses;
        return same.length >= max ? { kind: 'core', by: same.map(a => a.rank), max } : null;
    }
    const credits = same.reduce((sum, a) => sum + a.course.credits, 0);
    if (credits + course.credits > ge.limits.diverseMaxCredits + EPS)
        return { kind: 'diverse', by: same.map(a => a.rank), max: ge.limits.diverseMaxCredits, credits: Math.round(credits * 10) / 10 };
    return null;
}

/**
 * 依志願序推導課表（BR-07①～③⑦）：從第 1 志願往下，與已排入的課同科目、衝堂，或排入後超過通識每學期上限就列為候補，
 * 候補的課不擋後面的志願、也不占通識名額；學分超過上限仍排入，只標記 overCap（BR-07④）。
 */
export function resolvePreferences(prefs: Course[], ge?: GeContext): Resolution {
    const accepted: { course: Course; rank: number }[] = [];
    const entries: PrefEntry[] = [];
    let credits = 0;
    let capLineBefore: number | null = null;
    prefs.forEach((course, i) => {
        const rank = i + 1;
        const same = accepted.find(a => a.course.code === course.code);
        const clash = same ? undefined : accepted.find(a => coursesOverlap(a.course, course));
        if (same || clash) {
            entries.push({ course, rank, status: 'alt', reason: { kind: same ? 'same' : 'clash', by: (same ?? clash)!.rank }, overCap: false });
            return;
        }
        const limit = geLimitReason(ge, accepted, course);
        if (limit) {
            entries.push({ course, rank, status: 'alt', reason: limit, overCap: false });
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
 * 拖進課表＝優先排入：放在能讓它排入的最後一個位置。只有衝堂、同科目時，就是插在它衝到的已排入課程中
 * 志願最前面的那一門之前；通識上限也一樣，會插在占用名額的志願之前。沒有衝到就接在最後。已在清單裡的課先拿掉再插。
 */
export function insertForPlacement(prefs: Course[], incoming: Course, ge?: GeContext): Course[] {
    const rest = prefs.filter(c => c.id !== incoming.id);
    for (let at = rest.length; at >= 0; at--) {
        const next = [...rest.slice(0, at), incoming, ...rest.slice(at)];
        if (resolvePreferences(next, ge).entries[at].status === 'in') return next;
    }
    return [incoming, ...rest];
}

/** 按「加入」接在最後時，這門課的推導結果（用來在開課清單預先提示會不會成為候補） */
export function previewAppend(prefs: Course[], course: Course, ge?: GeContext): PrefEntry {
    const next = [...prefs, course];
    return resolvePreferences(next, ge).entries[next.length - 1];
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
