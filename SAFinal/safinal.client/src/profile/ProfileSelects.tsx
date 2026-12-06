import { useMemo } from 'react';
import { t } from '../i18n';
import type { AdmissionOptions, DepartmentMeta } from '../api/types';
import type { ControlProps } from '../ui/Field';
import { deptOptionGroups, gradeLabel } from './options';

interface DeptProps extends ControlProps {
    depts: DepartmentMeta[] | null;
    value: string;
    onChange: (value: string) => void;
}

/** 學系選單（註冊頁與基本資料頁共用）：依學院分組，學士後護理列為獨立學系。 */
export function DepartmentSelect({ depts, value, onChange, ...p }: DeptProps) {
    const groups = useMemo(() => deptOptionGroups(depts ?? []), [depts]);
    return (
        <select {...p} className="ui-select" value={value} onChange={e => onChange(e.target.value)} disabled={!depts}>
            <option value="">{depts ? t('profile.errDept') : t('common.loading')}</option>
            {groups.map(([college, list]) => (
                <optgroup key={college} label={college}>
                    {list.map(o => <option key={o.value} value={o.value}>{o.label}</option>)}
                </optgroup>
            ))}
        </select>
    );
}

interface YearProps extends ControlProps {
    opts: AdmissionOptions | null;
    value: number | null;
    onChange: (value: number | null) => void;
}

/** 入學年度下拉：107～目前學年度，新的在前。已存值不在範圍內時多列一個「已存」選項，提醒重新選擇。 */
export function AdmissionYearSelect({ opts, value, onChange, ...p }: YearProps) {
    const years = opts ? Array.from({ length: opts.maxYear - opts.minYear + 1 }, (_, i) => opts.maxYear - i) : [];
    const outOfRange = value != null && opts != null && !years.includes(value);
    return (
        <select
            {...p} className="ui-select" value={value ?? ''} disabled={!opts}
            onChange={e => onChange(e.target.value ? Number(e.target.value) : null)}
        >
            <option value="">{opts ? t('profile.yearChoose') : t('common.loading')}</option>
            {outOfRange && <option value={value}>{t('profile.yearSaved', { year: value })}</option>}
            {years.map(y => <option key={y} value={y}>{t('profile.yearOption', { year: y })}</option>)}
        </select>
    );
}

interface GradeProps extends ControlProps {
    opts: AdmissionOptions | null;
    value: number | null;
    onChange: (value: number | null) => void;
}

/** 目前年級下拉：大一～大七。 */
export function GradeSelect({ opts, value, onChange, ...p }: GradeProps) {
    const grades = opts ? Array.from({ length: opts.maxGrade - opts.minGrade + 1 }, (_, i) => opts.minGrade + i) : [];
    return (
        <select
            {...p} className="ui-select" value={value ?? ''} disabled={!opts}
            onChange={e => onChange(e.target.value ? Number(e.target.value) : null)}
        >
            <option value="">{opts ? t('profile.yearChoose') : t('common.loading')}</option>
            {grades.map(g => <option key={g} value={g}>{gradeLabel(g)}</option>)}
        </select>
    );
}
