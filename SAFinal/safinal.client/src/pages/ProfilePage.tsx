import { displayName, t, type MsgKey } from '../i18n';
import { useEffect, useMemo, useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { ApiError, fieldError } from '../api/client';
import { metaApi } from '../api/resources';
import type { Applicability, DepartmentMeta } from '../api/types';
import { useAuth } from '../auth/authContext';
import { collegeName } from '../timetable/labels';
import Button from '../ui/Button';
import { btnClass } from '../ui/btnClass';
import Field from '../ui/Field';
import { useToast } from '../ui/toastContext';
import './pages.css';

const SUPPORTED = [112, 115];

/** 學制與修讀方式是後端的資料值，送出時維持中文；只有顯示文字依語言，查不到就顯示原文。 */
const VALUE_KEYS: Record<string, MsgKey> = {
    學士班: 'profile.val.bachelor',
    碩士班: 'profile.val.master',
    博士班: 'profile.val.doctoral',
    學士後護理: 'profile.val.postBacNursing',
    雙主修: 'profile.val.doubleMajor',
    輔系: 'profile.val.minor',
};
const valueLabel = (v: string) => (VALUE_KEYS[v] ? t(VALUE_KEYS[v]) : v);

export default function ProfilePage() {
    const { user, setUser } = useAuth();
    const toast = useToast();

    const [depts, setDepts] = useState<DepartmentMeta[] | null>(null);
    const [loadError, setLoadError] = useState('');
    const [applic, setApplic] = useState<Applicability | null>(null);

    const [name, setName] = useState(user?.name ?? '');
    const [department, setDepartment] = useState(user?.department ?? '');
    const [program, setProgram] = useState(user?.program ?? '');
    const [studyMode, setStudyMode] = useState(user?.studyMode ?? '');
    const [track, setTrack] = useState(user?.track ?? '');
    const [year, setYear] = useState(user?.admissionYear ? String(user.admissionYear) : '');
    const [errs, setErrs] = useState<Record<string, string>>({});
    const [formError, setFormError] = useState('');
    const [busy, setBusy] = useState(false);
    const [unsupported, setUnsupported] = useState(false);

    const hasDept = !!user?.department;

    useEffect(() => {
        let alive = true;
        metaApi.departments().then(
            d => alive && setDepts(d),
            e => alive && setLoadError(e instanceof ApiError ? e.message : t('profile.deptsFailed')),
        );
        if (hasDept) {
            metaApi.applicability().then(a => alive && setApplic(a), () => undefined);
        }
        return () => {
            alive = false;
        };
    }, [hasDept]);

    const groups = useMemo(() => {
        const m = new Map<string, DepartmentMeta[]>();
        for (const d of depts ?? []) m.set(d.college, [...(m.get(d.college) ?? []), d]);
        return [...m.entries()];
    }, [depts]);

    const deptMeta = depts?.find(d => d.department === department);
    const programMeta = deptMeta?.programs.find(p => p.program === program);
    const yearNum = Number(year);
    const trackNames = deptMeta?.tracks.find(t => t.year === yearNum)?.names ?? [];
    const transferred = !!user?.deptFromStudentNo && !!department && department !== user.deptFromStudentNo;

    const fromMeta = depts?.find(d => d.department === user?.deptFromStudentNo);
    const transferredName = fromMeta ? displayName({ name: fromMeta.department, nameEn: fromMeta.nameEn }) : (user?.deptFromStudentNo ?? '');

    function onDeptChange(v: string) {
        setDepartment(v);
        const meta = depts?.find(d => d.department === v);
        setProgram(meta?.programs.find(p => p.program === '學士班')?.program ?? meta?.programs[0]?.program ?? '');
        setStudyMode('');
        setTrack('');
    }
    function onProgramChange(v: string) {
        setProgram(v);
        setStudyMode('');
    }

    async function onSubmit(e: FormEvent) {
        e.preventDefault();
        const next: Record<string, string> = {};
        if (!department) next.department = t('profile.errDept');
        if (!program) next.program = t('profile.errProgram');
        if (!/^\d{3}$/.test(year) || yearNum < 100 || yearNum > 130) next.admissionYear = t('profile.errYear');
        setErrs(next);
        setFormError('');
        if (Object.keys(next).length) return;

        setBusy(true);
        try {
            const me = await metaApi.saveProfile({
                name: name.trim() || undefined,
                department,
                program,
                studyMode: programMeta && programMeta.studyModes.length ? studyMode || undefined : undefined,
                track: trackNames.length ? track || undefined : undefined,
                admissionYear: yearNum,
            });
            setUser(me);
            setUnsupported(yearNum < SUPPORTED[0] || yearNum > SUPPORTED[1]);
            toast.show(t('profile.saved'));
            try {
                setApplic(await metaApi.applicability());
            } catch {
                setApplic(null);
            }
        } catch (err) {
            if (err instanceof ApiError) {
                const mapped: Record<string, string> = {};
                for (const k of ['department', 'program', 'studyMode', 'track', 'admissionYear', 'name']) {
                    const m = fieldError(err.errors, k);
                    if (m) mapped[k] = m;
                }
                setErrs(mapped);
                if (!Object.keys(mapped).length) setFormError(err.message);
            } else {
                setFormError(t('profile.saveFailed'));
            }
        } finally {
            setBusy(false);
        }
    }

    return (
        <div className="ui-page ui-page--narrow">
            <div className="ui-pagehead">
                <div>
                    <h1>{t('profile.title')}</h1>
                    <p className="ui-lede">{t('profile.lede')}</p>
                </div>
            </div>

            {loadError && <p className="ui-formerror" role="alert">{loadError}</p>}

            <form className="ui-form" onSubmit={onSubmit} noValidate>
                <Field label={t('profile.name')} error={errs.name}>
                    {p => <input {...p} className="ui-input" autoComplete="name" value={name} onChange={e => setName(e.target.value)} />}
                </Field>

                <Field
                    label={t('profile.dept')} error={errs.department}
                    hint={transferred ? t('profile.transferred', { dept: transferredName }) : undefined}
                >
                    {p => (
                        <select {...p} className="ui-select" value={department} onChange={e => onDeptChange(e.target.value)} disabled={!depts}>
                            <option value="">{depts ? t('profile.errDept') : t('common.loading')}</option>
                            {groups.map(([college, list]) => (
                                <optgroup key={college} label={collegeName(college)}>
                                    {list.map(d => <option key={d.department} value={d.department}>{displayName({ name: d.department, nameEn: d.nameEn })}</option>)}
                                </optgroup>
                            ))}
                        </select>
                    )}
                </Field>

                <div className="ui-row">
                    <Field label={t('profile.program')} error={errs.program}>
                        {p => (
                            <select {...p} className="ui-select" value={program} onChange={e => onProgramChange(e.target.value)} disabled={!deptMeta}>
                                <option value="">{t('profile.errProgram')}</option>
                                {deptMeta?.programs.map(x => <option key={x.program} value={x.program}>{valueLabel(x.program)}</option>)}
                            </select>
                        )}
                    </Field>
                    <Field label={t('profile.year')} error={errs.admissionYear} hint={t('profile.yearHint')}>
                        {p => (
                            <input
                                {...p} className="ui-input num" inputMode="numeric" maxLength={3}
                                value={year} onChange={e => setYear(e.target.value.replace(/\D/g, ''))}
                            />
                        )}
                    </Field>
                </div>

                {programMeta && programMeta.studyModes.length > 0 && (
                    <Field label={t('profile.studyMode')} error={errs.studyMode} hint={t('profile.studyModeHint')}>
                        {p => (
                            <select {...p} className="ui-select" value={studyMode} onChange={e => setStudyMode(e.target.value)}>
                                <option value="">{t('profile.notChosen')}</option>
                                {programMeta.studyModes.map(m => <option key={m} value={m}>{valueLabel(m)}</option>)}
                            </select>
                        )}
                    </Field>
                )}

                {trackNames.length > 0 && (
                    <Field label={t('profile.track')} error={errs.track} hint={t('profile.trackHint')}>
                        {p => (
                            <select {...p} className="ui-select" value={track} onChange={e => setTrack(e.target.value)}>
                                <option value="">{t('profile.notChosen')}</option>
                                {trackNames.map(t => <option key={t} value={t}>{t}</option>)}
                            </select>
                        )}
                    </Field>
                )}

                <div aria-live="polite">
                    {formError && <p className="ui-formerror" role="alert">{formError}</p>}
                    {unsupported && (
                        <p className="ui-formnote">{t('profile.unsupported')}</p>
                    )}
                </div>

                <div className="ui-actions">
                    <Button type="submit" variant="primary" loading={busy}>{t('profile.save')}</Button>
                    <Link to="/progress" className={btnClass('ghost')}>{t('common.goProgress')}</Link>
                </div>
            </form>

            {applic && (
                <section className="pg-applic" aria-live="polite">
                    <h2 className="ui-h2">{t('profile.applicTitle')}</h2>
                    <p className="pg-applic-label">{applic.label}</p>
                    {applic.notes.length > 0 && (
                        <ul className="pg-notes">
                            {applic.notes.map(n => <li key={n}>{n}</li>)}
                        </ul>
                    )}
                </section>
            )}
        </div>
    );
}
