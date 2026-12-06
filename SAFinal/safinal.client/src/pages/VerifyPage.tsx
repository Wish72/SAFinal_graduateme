import { t } from '../i18n';
import { useEffect, useRef, useState, type FormEvent } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { ApiError } from '../api/client';
import { authApi } from '../api/resources';
import Button from '../ui/Button';
import { btnClass } from '../ui/btnClass';
import Field from '../ui/Field';
import DevVerifyBox from './DevVerifyBox';
import './auth.css';

type Status = 'loading' | 'ok' | 'failed';

export default function VerifyPage() {
    const [params] = useSearchParams();
    const userId = params.get('userId') ?? '';
    const token = params.get('token') ?? '';
    const [status, setStatus] = useState<Status>(userId && token ? 'loading' : 'failed');
    const started = useRef(false);

    // StrictMode 開發時 effect 會跑兩次；驗證權杖只能用一次，所以用 ref 擋掉第二次
    useEffect(() => {
        if (!userId || !token || started.current) return;
        started.current = true;
        authApi.verify(userId, token).then(
            () => setStatus('ok'),
            () => setStatus('failed'),
        );
    }, [userId, token]);

    return (
        <div className="au">
            {status === 'loading' && <p role="status" className="ui-loading">{t('verify.loading')}</p>}
            {status === 'ok' && (
                <div role="status">
                    <h1 className="au-ok-title">{t('verify.okTitle')}</h1>
                    <p style={{ marginBottom: 'var(--s-5)' }}>{t('verify.okBody')}</p>
                    <Link to="/login" className={btnClass('primary')}>{t('common.goLogin')}</Link>
                </div>
            )}
            {status === 'failed' && <Failed />}
        </div>
    );
}

function Failed() {
    const [email, setEmail] = useState('');
    const [busy, setBusy] = useState(false);
    const [msg, setMsg] = useState('');
    const [devUrl, setDevUrl] = useState('');

    async function onSubmit(e: FormEvent) {
        e.preventDefault();
        setBusy(true);
        setMsg('');
        try {
            const r = await authApi.resend(email.trim());
            setMsg(r.message || t('verify.resendOk'));
            setDevUrl(r.devVerifyUrl ?? '');
        } catch (err) {
            setMsg(err instanceof ApiError ? err.message : t('common.resendFailed'));
        } finally {
            setBusy(false);
        }
    }

    return (
        <div>
            <h1 className="au-ok-title">{t('verify.failedTitle')}</h1>
            <p className="au-lede">{t('verify.failedLede')}</p>
            <form className="au-form" onSubmit={onSubmit} noValidate>
                <Field label={t('login.email')} hint={t('login.emailHint')}>
                    {p => (
                        <input
                            {...p} className="ui-input num" type="email" autoComplete="username" autoCapitalize="none"
                            value={email} onChange={e => setEmail(e.target.value)}
                        />
                    )}
                </Field>
                <Button type="submit" variant="primary" loading={busy} disabled={!email.trim()}>{t('common.resendVerify')}</Button>
            </form>
            <div aria-live="polite" style={{ marginTop: 'var(--s-3)' }}>{msg && <p className="ui-formnote">{msg}</p>}</div>
            {devUrl && <DevVerifyBox url={devUrl} />}
            <p className="au-alt">{t('verify.already')}<Link className="ui-link" to="/login">{t('common.goLogin')}</Link></p>
        </div>
    );
}
