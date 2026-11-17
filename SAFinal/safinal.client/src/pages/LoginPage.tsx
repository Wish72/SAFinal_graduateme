import { t } from '../i18n';
import { useState, type FormEvent } from 'react';
import { Link, Navigate, useLocation, useSearchParams } from 'react-router-dom';
import { ApiError } from '../api/client';
import { authApi } from '../api/resources';
import { useAuth } from '../auth/authContext';
import { safeNext } from '../lib/format';
import Button from '../ui/Button';
import Field from '../ui/Field';
import DevVerifyBox from './DevVerifyBox';
import './auth.css';

export default function LoginPage() {
    const { user, login } = useAuth();
    const [params] = useSearchParams();
    const location = useLocation();
    const next = safeNext(params.get('next'));
    const notice = (location.state as { notice?: string } | null)?.notice;

    const [studentNo, setStudentNo] = useState('');
    const [password, setPassword] = useState('');
    const [busy, setBusy] = useState(false);
    const [error, setError] = useState('');
    const [unverified, setUnverified] = useState(false);
    const [resendBusy, setResendBusy] = useState(false);
    const [resendMsg, setResendMsg] = useState('');
    const [devUrl, setDevUrl] = useState('');

    if (user) return <Navigate to={next} replace />;

    async function onSubmit(e: FormEvent) {
        e.preventDefault();
        setError('');
        setUnverified(false);
        setResendMsg('');
        setDevUrl('');
        setBusy(true);
        try {
            await login(studentNo.trim().toUpperCase(), password);
        } catch (err) {
            if (err instanceof ApiError && err.status === 403 && err.code === 'unverified') {
                setUnverified(true);
                setError(t('login.unverified'));
            } else if (err instanceof ApiError && err.status === 401) {
                setError(t('login.wrong'));
            } else {
                setError(err instanceof ApiError ? err.message : t('login.failed'));
            }
        } finally {
            setBusy(false);
        }
    }

    async function onResend() {
        setResendBusy(true);
        setResendMsg('');
        try {
            const r = await authApi.resend(studentNo.trim().toUpperCase());
            setResendMsg(r.message || t('common.resendOk'));
            setDevUrl(r.devVerifyUrl ?? '');
        } catch (err) {
            setResendMsg(err instanceof ApiError ? err.message : t('common.resendFailed'));
        } finally {
            setResendBusy(false);
        }
    }

    return (
        <div className="au">
            <h1>{t('login.title')}</h1>
            <p className="au-lede">{t('login.lede')}</p>
            {notice && <p className="ui-formok" role="status" style={{ marginBottom: 'var(--s-4)' }}>{notice}</p>}

            <form className="au-form" onSubmit={onSubmit} noValidate>
                <Field label={t('common.studentNo')}>
                    {p => (
                        <input
                            {...p} className="ui-input num" autoComplete="username" autoCapitalize="characters"
                            value={studentNo} onChange={e => setStudentNo(e.target.value)} required
                        />
                    )}
                </Field>
                <Field label={t('common.password')}>
                    {p => (
                        <input
                            {...p} className="ui-input" type="password" autoComplete="current-password"
                            value={password} onChange={e => setPassword(e.target.value)} required
                        />
                    )}
                </Field>

                <div aria-live="polite">
                    {error && <p className="ui-formerror" role="alert">{error}</p>}
                </div>

                <Button type="submit" variant="primary" loading={busy} disabled={!studentNo.trim() || !password}>{t('login.submit')}</Button>
            </form>

            {unverified && (
                <div className="au-stack" style={{ marginTop: 'var(--s-4)' }}>
                    <Button variant="secondary" loading={resendBusy} onClick={onResend} disabled={!studentNo.trim()}>
                        {t('common.resendVerify')}
                    </Button>
                    <div aria-live="polite">
                        {resendMsg && <p className="ui-formnote">{resendMsg}</p>}
                    </div>
                    {devUrl && <DevVerifyBox url={devUrl} />}
                </div>
            )}

            <p className="au-alt">
                {t('login.noAccount')}<Link className="ui-link" to="/register">{t('login.register')}</Link>
            </p>
        </div>
    );
}
