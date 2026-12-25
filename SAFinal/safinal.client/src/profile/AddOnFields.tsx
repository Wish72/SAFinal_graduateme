import { displayName, t } from '../i18n';
import { collegeName } from '../timetable/labels';
import type { DepartmentMeta } from '../api/types';
import Field from '../ui/Field';
import { emptyAddOn, type AddOnValue } from './addOnValue';

type Kind = 'doubleMajor' | 'minor';

interface Props {
    kind: Kind;
    value: AddOnValue;
    onChange: (v: AddOnValue) => void;
    depts: DepartmentMeta[] | null;
    /** 學生目前的學系：不能加修自己的學系 */
    ownDept: string;
    /** 另一個加修項目已選的學系：兩項學系不可重複 */
    otherDept: string;
    /** 入學年度（民國）；申請學年度只能選之後的年度 */
    admissionYear: number | null;
    currentYear: number | null;
    errs: Record<string, string>;
}

/** 可被加修的學系：不含本系與另一項已選的學系；輔系須有輔系規則，雙主修須可被雙主修。已儲存但不再符合的學系仍保留在清單，避免選單被悄悄清空。 */
function candidates(kind: Kind, depts: DepartmentMeta[], ownDept: string, otherDept: string, saved: string): DepartmentMeta[] {
    const taken = (name: string) => name === ownDept || (otherDept !== '' && name === otherDept);
    const list = depts.filter(d => !taken(d.department) && (kind === 'minor' ? d.minorYears.length > 0 : d.acceptsDoubleMajor));
    if (saved && !list.some(d => d.department === saved)) {
        const s = depts.find(d => d.department === saved);
        if (s && !taken(s.department)) list.push(s);
    }
    return list;
}

export default function AddOnFields({ kind, value, onChange, depts, ownDept, otherDept, admissionYear, currentYear, errs }: Props) {
    const isDm = kind === 'doubleMajor';
    const k = (suffix: string) => `${kind}${suffix}`;
    const name = `addon-${kind}`;
    const deptMeta = depts?.find(d => d.department === value.dept);

    const groups = (() => {
        const map = new Map<string, DepartmentMeta[]>();
        for (const d of candidates(kind, depts ?? [], ownDept, otherDept, value.dept)) map.set(d.college, [...(map.get(d.college) ?? []), d]);
        return [...map.entries()];
    })();
    const years = admissionYear != null && currentYear != null
        ? Array.from({ length: Math.max(0, currentYear - admissionYear) }, (_, i) => currentYear - i)
        : [];
    const curYears = [...(deptMeta?.curriculumYears ?? [])].sort((a, b) => b - a);

    function toggle(on: boolean) {
        onChange(on ? { ...value, on: true } : emptyAddOn);
    }
    function changeDept(dept: string) {
        const ys = depts?.find(d => d.department === dept)?.curriculumYears ?? [];
        // 科目表年度：保留仍有效的選擇，否則預填入學年度（不在選項內時不預填）
        const cur = value.curYear != null && ys.includes(value.curYear) ? value.curYear : admissionYear != null && ys.includes(admissionYear) ? admissionYear : null;
        onChange({ ...value, dept, curYear: isDm ? cur : null });
    }

    const title = isDm ? t('profile.addOnDouble') : t('profile.addOnMinor');
    const groupError = errs[kind];

    return (
        <fieldset className="ui-fieldset pg-addon-item">
            <legend>{title}</legend>
            <div className="ui-choices">
                <label className="ui-choice">
                    <input type="radio" name={name} checked={!value.on} onChange={() => toggle(false)} />
                    <span>{t('profile.addOnNone')}</span>
                </label>
                <label className="ui-choice">
                    <input type="radio" name={name} checked={value.on} onChange={() => toggle(true)} />
                    <span>{t('profile.addOnHave')}</span>
                </label>
            </div>
            {groupError && <p className="ui-error" role="alert">{groupError}</p>}
            {value.on && (
                <>
                    <Field label={t('profile.addOnDept')} error={errs[k('Department')]}>
                        {p => (
                            <select {...p} className="ui-select" value={value.dept} disabled={!depts} onChange={e => changeDept(e.target.value)}>
                                <option value="">{depts ? t('profile.addOnDeptChoose') : t('common.loading')}</option>
                                {groups.map(([college, list]) => (
                                    <optgroup key={college} label={collegeName(college)}>
                                        {list.map(d => <option key={d.department} value={d.department}>{displayName({ name: d.department, nameEn: d.nameEn })}</option>)}
                                    </optgroup>
                                ))}
                            </select>
                        )}
                    </Field>
                    <div className="ui-row">
                        <Field
                            label={t('profile.addOnYear')} error={errs[k('Year')]}
                            hint={!isDm && deptMeta && deptMeta.minorYears.length > 0
                                ? t('profile.addOnMinorYears', {
                                    dept: displayName({ name: deptMeta.department, nameEn: deptMeta.nameEn }),
                                    years: [...deptMeta.minorYears].sort((a, b) => a - b).join(t('addon.yearsSep')),
                                })
                                : t('profile.addOnYearHint')}
                        >
                            {p => (
                                <select
                                    {...p} className="ui-select" value={value.year ?? ''} disabled={admissionYear == null}
                                    onChange={e => onChange({ ...value, year: e.target.value ? Number(e.target.value) : null })}
                                >
                                    <option value="">{t('profile.yearChoose')}</option>
                                    {value.year != null && !years.includes(value.year) && (
                                        <option value={value.year}>{t('profile.yearSaved', { year: value.year })}</option>
                                    )}
                                    {years.map(y => <option key={y} value={y}>{t('profile.yearOption', { year: y })}</option>)}
                                </select>
                            )}
                        </Field>
                        {isDm && (
                            <Field label={t('profile.addOnCurYear')} error={errs.doubleMajorCurriculumYear} hint={t('profile.addOnCurYearHint')}>
                                {p => (
                                    <select
                                        {...p} className="ui-select" value={value.curYear ?? ''} disabled={!value.dept}
                                        onChange={e => onChange({ ...value, curYear: e.target.value ? Number(e.target.value) : null })}
                                    >
                                        <option value="">{t('profile.yearChoose')}</option>
                                        {value.curYear != null && !curYears.includes(value.curYear) && (
                                            <option value={value.curYear}>{t('profile.yearSaved', { year: value.curYear })}</option>
                                        )}
                                        {curYears.map(y => <option key={y} value={y}>{t('profile.yearOption', { year: y })}</option>)}
                                    </select>
                                )}
                            </Field>
                        )}
                    </div>
                </>
            )}
        </fieldset>
    );
}
