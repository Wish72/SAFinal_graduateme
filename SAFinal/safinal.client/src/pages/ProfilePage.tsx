import { displayName, t, type MsgKey } from '../i18n';
import Rich from '../i18n/Rich';
import { useEffect, useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { ApiError, fieldError } from '../api/client';
import { metaApi } from '../api/resources';
import type { Applicability, DepartmentMeta } from '../api/types';
import { useAuth } from '../auth/authContext';
import { AdmissionYearSelect, DepartmentSelect, GradeSelect } from '../profile/ProfileSelects';
import { deptOptionGroups, deptValue, splitDeptValue, suggestGrade, useAdmissionOptions, yearInRange } from '../profile/options';
import Button from '../ui/Button';
import { btnClass } from '../ui/btnClass';
import Dialog from '../ui/Dialog';
import Field from '../ui/Field';
import { useToast } from '../ui/toastContext';
import './pages.css';

/** 修讀方式是後端的資料值，送出時維持中文；只有顯示文字依語言，查不到就顯示原文。 */
const VALUE_KEYS: Record<string, MsgKey> = {
    雙主修: 'profile.val.doubleMajor',
    輔系: 'profile.val.minor',
};
const valueLabel = (v: string) => (VALUE_KEYS[v] ? t(VALUE_KEYS[v]) : v);

export default function ProfilePage() {
    const { user, setUser } = useAuth();
    const toast = useToast();
    const opts = useAdmissionOptions();

    const [depts, setDepts] = useState<DepartmentMeta[] | null>(null);
    const [loadError, setLoadError] = useState('');
    const [applic, setApplic] = useState<Applicability | null>(null);

    /** 已儲存的學系＋學制：改學系的確認視窗以它為準，改回原值時不再詢問。 */
    const savedDept = deptValue(user?.department ?? '', user?.program);
    const [name, setName] = useState(user?.name ?? '');
    const [dept, setDept] = useState(savedDept);
    const [studyMode, setStudyMode] = useState(user?.studyMode ?? '');
    const [track, setTrack] = useState(user?.track ?? '');
    const [year, setYear] = useState<number | null>(user?.admissionYear ?? null);
    const [grade, setGrade] = useState<number | null>(user?.grade ?? null);
    const [pendingDept, setPendingDept] = useState<string | null>(null);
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

    // 舊帳號沒有年級：依已存的入學年度預填，儲存後才寫入
    const shownGrade = grade ?? (year != null && opts && yearInRange(year, opts) ? suggestGrade(year, opts) : null);

    const { department, program } = splitDeptValue(dept);
    const deptMeta = depts?.find(d => d.department === department);
    const programMeta = deptMeta?.programs.find(p => p.program === program);
    const trackNames = deptMeta?.tracks.find(x => x.year === year)?.names ?? [];
    const transferred = !!user?.deptFromStudentNo && !!department && department !== user.deptFromStudentNo;

    const fromMeta = depts?.find(d => d.department === user?.deptFromStudentNo);
    const transferredName = fromMeta ? displayName({ name: fromMeta.department, nameEn: fromMeta.nameEn }) : (user?.deptFromStudentNo ?? '');
    const optionLabel = (value: string) =>
        deptOptionGroups(depts ?? []).flatMap(([, list]) => list).find(o => o.value === value)?.label ?? splitDeptValue(value).department;

    function applyDept(v: string) {
        setDept(v);
        setStudyMode('');
        setTrack('');
    }
    function onDeptChange(v: string) {
        // 改成與已儲存不同的學系＝轉系：先確認並提醒抵免；改回原值或清空不詢問
        if (v && v !== savedDept && v !== dept) setPendingDept(v);
        else applyDept(v);
    }
    function onYearChange(y: number | null) {
        setYear(y);
        if (y != null && opts) setGrade(suggestGrade(y, opts));
    }

    async function onSubmit(e: FormEvent) {
        e.preventDefault();
        const next: Record<string, string> = {};
        if (!name.trim()) next.name = t('profile.errName');
        if (!department) next.department = t('profile.errDept');
        if (year == null || (opts && !yearInRange(year, opts))) next.admissionYear = t('profile.errYear');
        if (shownGrade == null) next.grade = t('profile.errGrade');
        setErrs(next);
        setFormError('');
        if (Object.keys(next).length) return;

        setBusy(true);
        try {
            const me = await metaApi.saveProfile({
                name: name.trim(),
                department,
                program,
                studyMode: programMeta && programMeta.studyModes.length ? studyMode || undefined : undefined,
                track: trackNames.length ? track || undefined : undefined,
                admissionYear: year!,
                grade: shownGrade!,
            });
            setUser(me);
            setGrade(me.grade);
            toast.show(t('profile.saved'));
            try {
                const a = await metaApi.applicability();
                setApplic(a);
                setUnsupported(a.state === 'unsupported_year');
            } catch {
                setApplic(null);
            }
        } catch (err) {
            if (err instanceof ApiError) {
                const mapped: Record<string, string> = {};
                for (const k of ['department', 'studyMode', 'track', 'admissionYear', 'grade', 'name']) {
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

    const pendingLabel = pendingDept ? optionLabel(pendingDept) : '';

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
                    {p => <input {...p} className="ui-input" autoComplete="name" maxLength={40} value={name} onChange={e => setName(e.target.value)} />}
                </Field>

                <div className="ui-row">
                    <Field label={t('profile.studentNo')}>
                        {p => <input {...p} className="ui-input num pf-readonly" readOnly value={user?.studentNo ?? ''} />}
                    </Field>
                    <Field label={t('profile.account')}>
                        {p => <input {...p} className="ui-input num pf-readonly" readOnly value={user?.email ?? ''} />}
                    </Field>
                </div>

                <Field
                    label={t('profile.dept')} error={errs.department}
                    hint={transferred ? t('profile.transferred', { dept: transferredName }) : undefined}
                >
                    {p => <DepartmentSelect {...p} depts={depts} value={dept} onChange={onDeptChange} />}
                </Field>

                <div className="ui-row">
                    <Field label={t('profile.year')} error={errs.admissionYear}>
                        {p => <AdmissionYearSelect {...p} opts={opts} value={year} onChange={onYearChange} />}
                    </Field>
                    <Field label={t('profile.grade')} error={errs.grade} hint={t('profile.gradeHint')}>
                        {p => <GradeSelect {...p} opts={opts} value={shownGrade} onChange={setGrade} />}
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
                                {trackNames.map(n => <option key={n} value={n}>{n}</option>)}
                            </select>
                        )}
                    </Field>
                )}

                <div aria-live="polite">
                    {formError && <p className="ui-formerror" role="alert">{formError}</p>}
                    {unsupported && <p className="ui-formnote">{t('profile.unsupported')}</p>}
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

            {pendingDept && (
                <Dialog title={t('profile.transferTitle', { dept: pendingLabel })} onClose={() => setPendingDept(null)}>
                    <p>{t('profile.transferBody', { dept: pendingLabel })}</p>
                    <p style={{ marginTop: 'var(--s-3)' }}>
                        <Rich k="profile.transferCredit" parts={{ link: <Link className="ui-link" to="/enrollments">{t('profile.transferLink')}</Link> }} />
                    </p>
                    <div className="ui-actions" style={{ marginTop: 'var(--s-5)' }}>
                        <Button
                            variant="primary"
                            onClick={() => {
                                applyDept(pendingDept);
                                setPendingDept(null);
                            }}
                        >
                            {t('profile.transferConfirm')}
                        </Button>
                        <Button variant="secondary" onClick={() => setPendingDept(null)}>{t('common.cancel')}</Button>
                    </div>
                </Dialog>
            )}
        </div>
    );
}
