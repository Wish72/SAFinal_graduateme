import Rich from '../i18n/Rich';
import { displayName, t } from '../i18n';
import { useEffect, useRef, useState, type FormEvent } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { ApiError, fieldError } from '../api/client';
import { authApi, metaApi } from '../api/resources';
import type { DepartmentMeta, RegisterResult, StudentNoPreview } from '../api/types';
import { AdmissionYearSelect, DepartmentSelect, GradeSelect } from '../profile/ProfileSelects';
import { deptValue, splitDeptValue, suggestGrade, useAdmissionOptions, yearInRange } from '../profile/options';
import Button from '../ui/Button';
import Field from '../ui/Field';
import DevVerifyBox from './DevVerifyBox';
import './auth.css';

type Errs = Partial<Record<'name' | 'studentNo' | 'department' | 'admissionYear' | 'grade' | 'password' | 'confirm', string>>;
const NO_PATTERN = /^B\d{7}$/;

export default function RegisterPage() {
    const navigate = useNavigate();
    const opts = useAdmissionOptions();
    const [depts, setDepts] = useState<DepartmentMeta[] | null>(null);

    const [name, setName] = useState('');
    const [studentNo, setStudentNo] = useState('');
    const [preview, setPreview] = useState<StudentNoPreview | null>(null);
    const [dept, setDept] = useState('');
    const [year, setYear] = useState<number | null>(null);
    const [grade, setGrade] = useState<number | null>(null);
    const [password, setPassword] = useState('');
    const [confirm, setConfirm] = useState('');
    const [errs, setErrs] = useState<Errs>({});
    const [formError, setFormError] = useState('');
    const [busy, setBusy] = useState(false);
    const [done, setDone] = useState<RegisterResult | null>(null);
    const [resendMsg, setResendMsg] = useState('');
    const [resendBusy, setResendBusy] = useState(false);
    const [devUrl, setDevUrl] = useState('');
    const lastLookup = useRef('');

    useEffect(() => {
        let alive = true;
        metaApi.departments().then(d => alive && setDepts(d), () => alive && setDepts([]));
        return () => {
            alive = false;
        };
    }, []);

    /** 學號輸入完成（失焦或滿 8 碼）時向後端取預填資料；同一個學號只查一次。 */
    async function lookup(raw: string) {
        const no = raw.trim().toUpperCase();
        if (no === lastLookup.current) return;
        lastLookup.current = no;
        if (!no) {
            setPreview(null);
            return;
        }
        if (!NO_PATTERN.test(no)) {
            setPreview(null);
            setErrs(e => ({ ...e, studentNo: t('register.errNo') }));
            return;
        }
        try {
            const p = await authApi.studentNoPreview(no);
            if (lastLookup.current !== no) return;
            setPreview(p);
            setErrs(e => ({ ...e, studentNo: undefined, department: undefined, admissionYear: undefined, grade: undefined }));
            setDept(deptValue(p.department, p.program));
            if (opts && yearInRange(p.admissionYear, opts)) {
                setYear(p.admissionYear);
                setGrade(suggestGrade(p.admissionYear, opts));
            } else {
                setYear(null);
                setGrade(null);
            }
        } catch (err) {
            if (lastLookup.current !== no) return;
            setPreview(null);
            const msg = err instanceof ApiError ? (fieldError(err.errors, 'studentNo') ?? err.message) : t('register.errNo');
            setErrs(e => ({ ...e, studentNo: msg }));
        }
    }

    function onStudentNoChange(v: string) {
        setStudentNo(v);
        if (v.trim().length >= 8) void lookup(v);
        else if (preview) {
            setPreview(null);
            lastLookup.current = '';
        }
    }

    function onYearChange(y: number | null) {
        setYear(y);
        if (y != null && opts) setGrade(suggestGrade(y, opts));
    }

    const fromMeta = depts?.find(d => d.department === preview?.department);
    const { department: chosenDept } = splitDeptValue(dept);
    const transferred = !!preview && !!chosenDept && chosenDept !== preview.department;

    async function onSubmit(e: FormEvent) {
        e.preventDefault();
        const no = studentNo.trim().toUpperCase();
        const next: Errs = {};
        if (!name.trim()) next.name = t('profile.errName');
        if (!NO_PATTERN.test(no)) next.studentNo = t('register.errNo');
        if (!dept) next.department = t('profile.errDept');
        if (year == null) next.admissionYear = t('profile.errYear');
        if (grade == null) next.grade = t('profile.errGrade');
        if (password.length < 8) next.password = t('register.errPw');
        if (confirm !== password) next.confirm = t('register.errConfirm');
        setErrs(next);
        setFormError('');
        if (Object.keys(next).length) {
            // 等錯誤畫上後，把焦點移到第一個不合格的欄位，避免它捲出畫面
            requestAnimationFrame(() => document.querySelector<HTMLElement>('.au-form [aria-invalid="true"]')?.focus());
            return;
        }

        setBusy(true);
        try {
            const { department, program } = splitDeptValue(dept);
            const r = await authApi.register({
                name: name.trim(), studentNo: no, department, program, admissionYear: year!, grade: grade!, password,
            });
            if (!r.verificationRequired) {
                navigate('/login', { state: { email: r.email, notice: t('login.registered') } });
                return;
            }
            setDone(r);
            setDevUrl(r.devVerifyUrl ?? '');
        } catch (err) {
            if (err instanceof ApiError) {
                const mapped: Errs = {};
                for (const k of ['name', 'studentNo', 'department', 'admissionYear', 'grade', 'password'] as const) {
                    const m = fieldError(err.errors, k);
                    if (m) mapped[k] = m;
                }
                setErrs(mapped);
                // 409（此學號已註冊）沒有欄位錯誤；整體訊息一律顯示，避免使用者看不到原因
                if (!Object.keys(mapped).length || err.status === 409) setFormError(err.message);
            } else {
                setFormError(t('register.failed'));
            }
        } finally {
            setBusy(false);
        }
    }

    async function onResend() {
        if (!done) return;
        setResendBusy(true);
        setResendMsg('');
        try {
            const r = await authApi.resend(done.email);
            setResendMsg(r.message || t('common.resendOk'));
            if (r.devVerifyUrl) setDevUrl(r.devVerifyUrl);
        } catch (err) {
            setResendMsg(err instanceof ApiError ? err.message : t('common.resendFailed'));
        } finally {
            setResendBusy(false);
        }
    }

    if (done) {
        return (
            <div className="au">
                <h1 className="au-ok-title">{t('register.doneTitle')}</h1>
                <p role="status"><Rich k="register.doneBody" parts={{ email: <strong className="num">{done.email}</strong> }} /></p>
                {devUrl && <DevVerifyBox url={devUrl} />}
                <div className="au-stack" style={{ marginTop: 'var(--s-5)' }}>
                    <Button variant="secondary" loading={resendBusy} onClick={onResend}>{t('common.resendVerify')}</Button>
                    <div aria-live="polite">{resendMsg && <p className="ui-formnote">{resendMsg}</p>}</div>
                </div>
                <p className="au-alt">{t('register.verified')}<Link className="ui-link" to="/login">{t('common.goLogin')}</Link></p>
            </div>
        );
    }

    return (
        <div className="au au--wide">
            <h1>{t('register.title')}</h1>
            <p className="au-lede">{t('register.lede')}</p>

            <form className="au-form" onSubmit={onSubmit} noValidate>
                <Field label={t('profile.name')} error={errs.name}>
                    {p => <input {...p} className="ui-input" autoComplete="name" maxLength={40} value={name} onChange={e => setName(e.target.value)} />}
                </Field>

                <div className="ui-row">
                    <Field label={t('common.studentNo')} error={errs.studentNo} hint={t('register.hintNo')}>
                        {p => (
                            <input
                                {...p} className="ui-input num" autoCapitalize="characters" spellCheck={false} maxLength={8}
                                value={studentNo} onChange={e => onStudentNoChange(e.target.value)} onBlur={e => void lookup(e.target.value)}
                            />
                        )}
                    </Field>
                    <Field label={t('register.account')} hint={t('register.accountHint')}>
                        {p => (
                            <input
                                {...p} className="ui-input num" readOnly tabIndex={-1} autoComplete="off"
                                value={preview?.email ?? ''} placeholder={t('register.accountEmpty')}
                            />
                        )}
                    </Field>
                </div>

                <Field
                    label={t('profile.dept')} error={errs.department}
                    hint={transferred ? t('profile.transferred', { dept: fromMeta ? displayName({ name: fromMeta.department, nameEn: fromMeta.nameEn }) : preview!.department }) : undefined}
                >
                    {p => <DepartmentSelect {...p} depts={depts} value={dept} onChange={setDept} />}
                </Field>

                <div className="ui-row">
                    <Field label={t('profile.year')} error={errs.admissionYear}>
                        {p => <AdmissionYearSelect {...p} opts={opts} value={year} onChange={onYearChange} />}
                    </Field>
                    <Field label={t('profile.grade')} error={errs.grade} hint={t('profile.gradeHint')}>
                        {p => <GradeSelect {...p} opts={opts} value={grade} onChange={setGrade} />}
                    </Field>
                </div>

                <div className="ui-row">
                    <Field label={t('common.password')} error={errs.password} hint={t('register.hintPw')}>
                        {p => (
                            <input
                                {...p} className="ui-input" type="password" autoComplete="new-password"
                                value={password} onChange={e => setPassword(e.target.value)}
                            />
                        )}
                    </Field>
                    <Field label={t('register.confirm')} error={errs.confirm}>
                        {p => (
                            <input
                                {...p} className="ui-input" type="password" autoComplete="new-password"
                                value={confirm} onChange={e => setConfirm(e.target.value)}
                            />
                        )}
                    </Field>
                </div>

                <div aria-live="polite">
                    {formError && <p className="ui-formerror" role="alert">{formError}</p>}
                </div>

                <Button type="submit" variant="primary" loading={busy}>{t('register.submit')}</Button>
            </form>

            <p className="au-alt">{t('register.hasAccount')}<Link className="ui-link" to="/login">{t('register.login')}</Link></p>
        </div>
    );
}
