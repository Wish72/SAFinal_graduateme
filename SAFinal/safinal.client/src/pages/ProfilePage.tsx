import { useEffect, useMemo, useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { ApiError, fieldError } from '../api/client';
import { metaApi } from '../api/resources';
import type { Applicability, DepartmentMeta } from '../api/types';
import { useAuth } from '../auth/authContext';
import Button from '../ui/Button';
import { btnClass } from '../ui/btnClass';
import Field from '../ui/Field';
import { useToast } from '../ui/toastContext';
import './pages.css';

const SUPPORTED = [112, 115];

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
            e => alive && setLoadError(e instanceof ApiError ? e.message : '系所清單載入失敗'),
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
        if (!department) next.department = '請選擇系所';
        if (!program) next.program = '請選擇學制';
        if (!/^\d{3}$/.test(year) || yearNum < 100 || yearNum > 130) next.admissionYear = '入學年度需為 100～130 的 3 位數';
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
            toast.show('基本資料已儲存');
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
                setFormError('儲存失敗，請稍後再試');
            }
        } finally {
            setBusy(false);
        }
    }

    return (
        <div className="ui-page ui-page--narrow">
            <div className="ui-pagehead">
                <div>
                    <h1>基本資料</h1>
                    <p className="ui-lede">進度頁依這裡的系所、學制與入學年度，找出適用的必選修科目表。已依學號預填，轉系或有不同請自行修改。</p>
                </div>
            </div>

            {loadError && <p className="ui-formerror" role="alert">{loadError}</p>}

            <form className="ui-form" onSubmit={onSubmit} noValidate>
                <Field label="姓名（選填）" error={errs.name}>
                    {p => <input {...p} className="ui-input" autoComplete="name" value={name} onChange={e => setName(e.target.value)} />}
                </Field>

                <Field
                    label="系所" error={errs.department}
                    hint={transferred ? `與學號系所不同（轉系）：學號對應 ${user?.deptFromStudentNo}` : undefined}
                >
                    {p => (
                        <select {...p} className="ui-select" value={department} onChange={e => onDeptChange(e.target.value)} disabled={!depts}>
                            <option value="">{depts ? '請選擇系所' : '載入中…'}</option>
                            {groups.map(([college, list]) => (
                                <optgroup key={college} label={college}>
                                    {list.map(d => <option key={d.department} value={d.department}>{d.department}</option>)}
                                </optgroup>
                            ))}
                        </select>
                    )}
                </Field>

                <div className="ui-row">
                    <Field label="學制" error={errs.program}>
                        {p => (
                            <select {...p} className="ui-select" value={program} onChange={e => onProgramChange(e.target.value)} disabled={!deptMeta}>
                                <option value="">請選擇學制</option>
                                {deptMeta?.programs.map(x => <option key={x.program} value={x.program}>{x.program}</option>)}
                            </select>
                        )}
                    </Field>
                    <Field label="入學年度（學年度）" error={errs.admissionYear} hint="輸入 100～130，例如 112">
                        {p => (
                            <input
                                {...p} className="ui-input num" inputMode="numeric" maxLength={3}
                                value={year} onChange={e => setYear(e.target.value.replace(/\D/g, ''))}
                            />
                        )}
                    </Field>
                </div>

                {programMeta && programMeta.studyModes.length > 0 && (
                    <Field label="修讀方式" error={errs.studyMode} hint="這個系所的科目表依修讀方式不同；沒選時進度會全部列為待確認">
                        {p => (
                            <select {...p} className="ui-select" value={studyMode} onChange={e => setStudyMode(e.target.value)}>
                                <option value="">尚未選擇</option>
                                {programMeta.studyModes.map(m => <option key={m} value={m}>{m}</option>)}
                            </select>
                        )}
                    </Field>
                )}

                {trackNames.length > 0 && (
                    <Field label="分組" error={errs.track} hint="這個系所在該入學年度有分組；沒選時分組要求會列為待確認">
                        {p => (
                            <select {...p} className="ui-select" value={track} onChange={e => setTrack(e.target.value)}>
                                <option value="">尚未選擇</option>
                                {trackNames.map(t => <option key={t} value={t}>{t}</option>)}
                            </select>
                        )}
                    </Field>
                )}

                <div aria-live="polite">
                    {formError && <p className="ui-formerror" role="alert">{formError}</p>}
                    {unsupported && (
                        <p className="ui-formnote">尚未支援此年度：資料已儲存，但進度頁不會顯示任何判定。</p>
                    )}
                </div>

                <div className="ui-actions">
                    <Button type="submit" variant="primary" loading={busy}>儲存基本資料</Button>
                    <Link to="/progress" className={btnClass('ghost')}>前往學分進度</Link>
                </div>
            </form>

            {applic && (
                <section className="pg-applic" aria-live="polite">
                    <h2 className="ui-h2">適用版本</h2>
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
