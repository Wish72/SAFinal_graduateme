import type { CourseStatus, DeclaredCategory, ThresholdRecordStatus } from '../api/types';

/** 學分原樣顯示（12.5 就是 12.5），只去掉浮點誤差 */
export function fmt(n: number | null | undefined): string {
    if (n === null || n === undefined) return '—';
    return String(parseFloat(n.toPrecision(12)));
}

export const STATUS_LABEL: Record<CourseStatus, string> = {
    InProgress: '修習中',
    Passed: '已通過',
    Failed: '未通過',
    Unconfirmed: '尚未確認',
};
export const STATUS_ORDER: CourseStatus[] = ['Passed', 'InProgress', 'Failed', 'Unconfirmed'];

export const CATEGORY_LABEL: Record<DeclaredCategory, string> = {
    GeneralEd: '通識',
    OtherDept: '他系選修',
    PhysicalEd: '體育',
    Military: '全民國防',
    Other: '其他',
};
export const CATEGORY_ORDER = Object.keys(CATEGORY_LABEL) as DeclaredCategory[];

export const RECORD_STATUS_LABEL: Record<ThresholdRecordStatus, string> = {
    Completed: '已完成',
    InProgress: '進行中',
    Unconfirmed: '尚未確認',
};

export function termLabel(term: string): string {
    const m = /^(\d{3})-([12S])$/.exec(term);
    if (!m) return term;
    return m[2] === 'S' ? `${m[1]} 學年度 暑修` : `${m[1]} 學年度 第 ${m[2]} 學期`;
}

export function splitTerm(term: string): { year: string; sem: '1' | '2' | 'S' } {
    const m = /^(\d{3})-([12S])$/.exec(term);
    return m ? { year: m[1], sem: m[2] as '1' | '2' | 'S' } : { year: '', sem: '1' };
}

/** 目前學年（民國）：8 月起算新學年 */
export function currentAcademicYear(): string {
    const d = new Date();
    const y = d.getFullYear() - 1911;
    return String(d.getMonth() >= 7 ? y : y - 1);
}

/** 只接受站內路徑，避免 next 參數造成外部導向 */
export function safeNext(next: string | null | undefined, fallback = '/progress'): string {
    if (next && next.startsWith('/') && !next.startsWith('//') && !next.startsWith('/\\')) return next;
    return fallback;
}
