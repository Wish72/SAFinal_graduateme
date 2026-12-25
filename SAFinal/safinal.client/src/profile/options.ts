import { useEffect, useState } from 'react';
import { displayName, t, type MsgKey } from '../i18n';
import { metaApi } from '../api/resources';
import type { AdmissionOptions, DepartmentMeta } from '../api/types';
import { collegeName } from '../timetable/labels';

/** 學制資料值（後端比對用，不是顯示文字）。畫面不顯示學制，學士班以外的學制在學系選單另列一項。 */
export const BACHELOR = '學士班';
const POST_BAC = '學士後';

/** 學系選單的值：學士班只有系名，其他學制為「系名|學制」。 */
export function deptValue(department: string, program?: string | null): string {
    if (!department) return '';
    return !program || program === BACHELOR ? department : `${department}|${program}`;
}

export function splitDeptValue(value: string): { department: string; program: string } {
    const i = value.indexOf('|');
    return i < 0 ? { department: value, program: BACHELOR } : { department: value.slice(0, i), program: value.slice(i + 1) };
}

/** 加修類別與不可加修學系是後端的資料值，不是顯示文字（顯示文字走 profile.val.*）。 */
export const ADDON_EXCLUDED = ['醫學系', '中醫學系'];

export interface DeptOption { value: string; label: string }

/** 依學院分組的學系選項；學士後護理等學制展開成獨立選項，排在原學系後面。 */
export function deptOptionGroups(depts: DepartmentMeta[]): [string, DeptOption[]][] {
    const groups = new Map<string, DeptOption[]>();
    for (const d of depts) {
        const name = displayName({ name: d.department, nameEn: d.nameEn });
        const list = groups.get(d.college) ?? [];
        const programs = d.programs.length ? d.programs.map(p => p.program) : [BACHELOR];
        if (programs.includes(BACHELOR)) list.push({ value: d.department, label: name });
        for (const p of programs.filter(p => p !== BACHELOR)) {
            list.push({
                value: deptValue(d.department, p),
                label: p === POST_BAC ? t('profile.deptPostBac', { dept: name }) : t('profile.deptWithProgram', { dept: name, program: p }),
            });
        }
        groups.set(d.college, list);
    }
    return [...groups.entries()].map(([college, list]) => [collegeName(college), list]);
}

/** 依入學年度預填年級：目前學年度－入學年度＋1，限 1～7。 */
export function suggestGrade(admissionYear: number, opts: AdmissionOptions): number {
    return Math.min(opts.maxGrade, Math.max(opts.minGrade, opts.currentYear - admissionYear + 1));
}

export function yearInRange(year: number, opts: AdmissionOptions): boolean {
    return year >= opts.minYear && year <= opts.maxYear;
}

export function gradeLabel(g: number): string {
    return t(`profile.grade${g}` as MsgKey);
}

/** 入學年度與年級選項（目前學年度由伺服器決定）。載入失敗時為 null。 */
export function useAdmissionOptions(): AdmissionOptions | null {
    const [opts, setOpts] = useState<AdmissionOptions | null>(null);
    useEffect(() => {
        let alive = true;
        metaApi.admissionOptions().then(o => alive && setOpts(o), () => undefined);
        return () => {
            alive = false;
        };
    }, []);
    return opts;
}
