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
            {status === 'loading' && <p role="status" className="ui-loading">驗證中…</p>}
            {status === 'ok' && (
                <div role="status">
                    <h1 className="au-ok-title">信箱驗證完成</h1>
                    <p style={{ marginBottom: 'var(--s-5)' }}>帳號已啟用，現在可以登入。</p>
                    <Link to="/login" className={btnClass('primary')}>前往登入</Link>
                </div>
            )}
            {status === 'failed' && <Failed />}
        </div>
    );
}

function Failed() {
    const [studentNo, setStudentNo] = useState('');
    const [busy, setBusy] = useState(false);
    const [msg, setMsg] = useState('');
    const [devUrl, setDevUrl] = useState('');

    async function onSubmit(e: FormEvent) {
        e.preventDefault();
        setBusy(true);
        setMsg('');
        try {
            const r = await authApi.resend(studentNo.trim().toUpperCase());
            setMsg(r.message || '若該學號已註冊且尚未驗證，驗證信已重新寄出');
            setDevUrl(r.devVerifyUrl ?? '');
        } catch (err) {
            setMsg(err instanceof ApiError ? err.message : '重寄失敗，請稍後再試');
        } finally {
            setBusy(false);
        }
    }

    return (
        <div>
            <h1 className="au-ok-title">連結已失效</h1>
            <p className="au-lede">驗證連結只能使用一次、24 小時內有效。輸入學號，重新寄一封驗證信。</p>
            <form className="au-form" onSubmit={onSubmit} noValidate>
                <Field label="學號">
                    {p => (
                        <input
                            {...p} className="ui-input num" autoCapitalize="characters"
                            value={studentNo} onChange={e => setStudentNo(e.target.value)}
                        />
                    )}
                </Field>
                <Button type="submit" variant="primary" loading={busy} disabled={!studentNo.trim()}>重寄驗證信</Button>
            </form>
            <div aria-live="polite" style={{ marginTop: 'var(--s-3)' }}>{msg && <p className="ui-formnote">{msg}</p>}</div>
            {devUrl && <DevVerifyBox url={devUrl} />}
            <p className="au-alt">已經驗證過了？<Link className="ui-link" to="/login">前往登入</Link></p>
        </div>
    );
}
