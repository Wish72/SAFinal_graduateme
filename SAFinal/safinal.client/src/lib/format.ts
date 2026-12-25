import { t } from '../i18n';
import type { CommonStatus, CourseStatus, DeclaredCategory } from '../api/types';

/** 學分原樣顯示（12.5 就是 12.5），只去掉浮點誤差 */
export function fmt(n: number | null | undefined): string {
    if (n === null || n === undefined) return '—';
    return String(parseFloat(n.toPrecision(12)));
}

export const STATUS_LABEL: Record<CourseStatus, string> = {
    InProgress: t('status.InProgress'),
    Passed: t('status.Passed'),
    Failed: t('status.Failed'),
    Unconfirmed: t('status.Unconfirmed'),
};
export const STATUS_ORDER: CourseStatus[] = ['Passed', 'InProgress', 'Failed', 'Unconfirmed'];

export const CATEGORY_LABEL: Record<DeclaredCategory, string> = {
    GeneralEd: t('cat.GeneralEd'),
    OtherDept: t('cat.OtherDept'),
    DeptElective: t('cat.DeptElective'),
    PhysicalEd: t('cat.PhysicalEd'),
    Military: t('cat.Military'),
    Other: t('cat.Other'),
};
export const CATEGORY_ORDER = Object.keys(CATEGORY_LABEL) as DeclaredCategory[];

export const COMMON_STATUS_LABEL: Record<CommonStatus, string> = {
    InProgress: t('status.InProgress'),
    Passed: t('status.Passed'),
    Waived: t('status.Waived'),
};
export const COMMON_STATUS_ORDER: CommonStatus[] = ['InProgress', 'Passed', 'Waived'];

export function termLabel(term: string): string {
    const m = /^(\d{3})-([12S])$/.exec(term);
    if (!m) return term;
    return m[2] === 'S' ? t('term.summer', { year: m[1] }) : t('term.sem', { year: m[1], sem: m[2] });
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
