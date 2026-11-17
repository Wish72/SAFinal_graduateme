import Rich from '../i18n/Rich';
import { t } from '../i18n';
import { useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { ApiError, fieldError } from '../api/client';
import { authApi } from '../api/resources';
import type { RegisterResult } from '../api/types';
import Button from '../ui/Button';
import Field from '../ui/Field';
import DevVerifyBox from './DevVerifyBox';
import './auth.css';

export default function RegisterPage() {
    const [studentNo, setStudentNo] = useState('');
    const [password, setPassword] = useState('');
    const [confirm, setConfirm] = useState('');
    const [errs, setErrs] = useState<{ studentNo?: string; password?: string; confirm?: string }>({});
    const [formError, setFormError] = useState('');
    const [busy, setBusy] = useState(false);
    const [done, setDone] = useState<RegisterResult | null>(null);
    const [resendMsg, setResendMsg] = useState('');
    const [resendBusy, setResendBusy] = useState(false);
    const [devUrl, setDevUrl] = useState('');

    async function onSubmit(e: FormEvent) {
        e.preventDefault();
        const no = studentNo.trim().toUpperCase();
        const next: typeof errs = {};
        if (!/^B\d{7}$/.test(no)) next.studentNo = t('register.errNo');
        if (password.length < 8) next.password = t('register.errPw');
        if (confirm !== password) next.confirm = t('register.errConfirm');
        setErrs(next);
        setFormError('');
        if (Object.keys(next).length) return;

        setBusy(true);
        try {
            const r = await authApi.register(no, password);
            setDone(r);
            setDevUrl(r.devVerifyUrl ?? '');
        } catch (err) {
            if (err instanceof ApiError) {
                const fe = fieldError(err.errors, 'studentNo');
                const pe = fieldError(err.errors, 'password');
                if (fe || pe) setErrs({ studentNo: fe, password: pe });
                if (!fe && !pe) setFormError(err.message);
                // 409 / 400 的整體訊息一律顯示，避免只有欄位錯誤時使用者看不到原因
                else if (err.status === 409) setFormError(err.message);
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
            const r = await authApi.resend(done.studentNo);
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
                {done.department && (
                    <p className="ui-sub" style={{ marginTop: 'var(--s-3)' }}>
                        {t('register.prefilled', { department: done.department, year: done.admissionYear ?? '' })}
                    </p>
                )}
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
        <div className="au">
            <h1>{t('register.title')}</h1>
            <p className="au-lede">{t('register.lede')}</p>

            <form className="au-form" onSubmit={onSubmit} noValidate>
                <Field label={t('common.studentNo')} error={errs.studentNo} hint={t('register.hintNo')}>
                    {p => (
                        <input
                            {...p} className="ui-input num" autoComplete="username" autoCapitalize="characters"
                            value={studentNo} onChange={e => setStudentNo(e.target.value)}
                        />
                    )}
                </Field>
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

                <div aria-live="polite">
                    {formError && <p className="ui-formerror" role="alert">{formError}</p>}
                </div>

                <Button type="submit" variant="primary" loading={busy}>{t('register.submit')}</Button>
            </form>

            <p className="au-alt">{t('register.hasAccount')}<Link className="ui-link" to="/login">{t('register.login')}</Link></p>
        </div>
    );
}
