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
        if (!/^B\d{7}$/.test(no)) next.studentNo = '請輸入長庚大學部學號';
        if (password.length < 8) next.password = '密碼至少 8 碼';
        if (confirm !== password) next.confirm = '兩次輸入的密碼不一致';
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
                setFormError('註冊失敗，請稍後再試');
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
            setResendMsg(r.message || '驗證信已重新寄出');
            if (r.devVerifyUrl) setDevUrl(r.devVerifyUrl);
        } catch (err) {
            setResendMsg(err instanceof ApiError ? err.message : '重寄失敗，請稍後再試');
        } finally {
            setResendBusy(false);
        }
    }

    if (done) {
        return (
            <div className="au">
                <h1 className="au-ok-title">請到學校信箱收信</h1>
                <p role="status">驗證信已寄到 <strong className="num">{done.email}</strong>，24 小時內有效。點信中的連結完成驗證後，就可以登入。</p>
                {done.department && (
                    <p className="ui-sub" style={{ marginTop: 'var(--s-3)' }}>
                        已依學號預填：{done.department}、{done.admissionYear} 學年度入學。登入後可在「基本資料」修改。
                    </p>
                )}
                {devUrl && <DevVerifyBox url={devUrl} />}
                <div className="au-stack" style={{ marginTop: 'var(--s-5)' }}>
                    <Button variant="secondary" loading={resendBusy} onClick={onResend}>重寄驗證信</Button>
                    <div aria-live="polite">{resendMsg && <p className="ui-formnote">{resendMsg}</p>}</div>
                </div>
                <p className="au-alt">已完成驗證？<Link className="ui-link" to="/login">前往登入</Link></p>
            </div>
        );
    }

    return (
        <div className="au">
            <h1>註冊</h1>
            <p className="au-lede">用長庚大學部學號建立帳號，驗證學校信箱後才會啟用。</p>

            <form className="au-form" onSubmit={onSubmit} noValidate>
                <Field label="學號" error={errs.studentNo} hint="B 開頭加 7 碼數字，例如 B1244001">
                    {p => (
                        <input
                            {...p} className="ui-input num" autoComplete="username" autoCapitalize="characters"
                            value={studentNo} onChange={e => setStudentNo(e.target.value)}
                        />
                    )}
                </Field>
                <Field label="密碼" error={errs.password} hint="至少 8 碼">
                    {p => (
                        <input
                            {...p} className="ui-input" type="password" autoComplete="new-password"
                            value={password} onChange={e => setPassword(e.target.value)}
                        />
                    )}
                </Field>
                <Field label="確認密碼" error={errs.confirm}>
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

                <Button type="submit" variant="primary" loading={busy}>建立帳號</Button>
            </form>

            <p className="au-alt">已經有帳號？<Link className="ui-link" to="/login">登入</Link></p>
        </div>
    );
}
