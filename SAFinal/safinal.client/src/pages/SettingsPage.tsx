import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { ApiError } from '../api/client';
import { accountApi } from '../api/resources';
import { useAuth } from '../auth/authContext';
import { CHAT_CLEARED_EVENT, CHAT_KEY } from '../chat/chatStore';
import Button from '../ui/Button';
import Field from '../ui/Field';
import { useToast } from '../ui/toastContext';
import './pages.css';

/** 預選排課頁存的 key：timetable-plan-{學期}、timetable-dept；加上對話紀錄 */
function clearBrowserData(): number {
    const keys: string[] = [];
    try {
        for (let i = 0; i < localStorage.length; i++) {
            const k = localStorage.key(i);
            if (k && (k.startsWith('timetable-') || k === CHAT_KEY)) keys.push(k);
        }
        keys.forEach(k => localStorage.removeItem(k));
    } catch {
        return -1;
    }
    window.dispatchEvent(new Event(CHAT_CLEARED_EVENT));
    return keys.length;
}

export default function SettingsPage() {
    const { user, setUser } = useAuth();
    const navigate = useNavigate();
    const toast = useToast();

    const [stage, setStage] = useState<'idle' | 'confirm'>('idle');
    const [counts, setCounts] = useState<{ enrollmentCount: number; thresholdRecordCount: number } | null>(null);
    const [countsError, setCountsError] = useState('');
    const [loadingCounts, setLoadingCounts] = useState(false);
    const [password, setPassword] = useState('');
    const [ack, setAck] = useState(false);
    const [busy, setBusy] = useState(false);
    const [error, setError] = useState('');
    const [cleared, setCleared] = useState('');

    async function startDelete() {
        setLoadingCounts(true);
        setCountsError('');
        try {
            setCounts(await accountApi.summary());
            setStage('confirm');
        } catch (e) {
            setCountsError(e instanceof ApiError ? e.message : '無法取得資料筆數');
        } finally {
            setLoadingCounts(false);
        }
    }

    function cancel() {
        setStage('idle');
        setPassword('');
        setAck(false);
        setError('');
    }

    async function confirmDelete() {
        setBusy(true);
        setError('');
        try {
            await accountApi.remove(password);
            toast.show('帳號已刪除');
            navigate('/login', { replace: true, state: { notice: '帳號已刪除' } });
            setUser(null);
        } catch (e) {
            setError(e instanceof ApiError ? e.message : '刪除失敗，請稍後再試');
            setBusy(false);
        }
    }

    function onClear() {
        const n = clearBrowserData();
        setCleared(n < 0 ? '這個瀏覽器不允許清除，請從瀏覽器設定清除網站資料' : '已清除這台瀏覽器中的預排課表與對話紀錄');
        if (n >= 0) toast.show('已清除這台瀏覽器的資料');
    }

    return (
        <div className="ui-page ui-page--narrow">
            <div className="ui-pagehead">
                <div>
                    <h1>帳號設定</h1>
                    <p className="ui-lede">登入學號 <span className="num">{user?.studentNo}</span></p>
                </div>
            </div>

            <section className="st-section" aria-labelledby="st-browser">
                <h2 id="st-browser">清除這台瀏覽器的資料</h2>
                <p>預排的課表與課業諮詢的對話紀錄只存在這台瀏覽器，不在伺服器上。清除後無法復原。</p>
                <Button onClick={onClear}>清除這台瀏覽器的資料</Button>
                <div aria-live="polite" style={{ marginTop: 'var(--s-3)' }}>
                    {cleared && <p className="ui-formok">{cleared}</p>}
                </div>
            </section>

            <section className="st-section" aria-labelledby="st-delete">
                <h2 id="st-delete">刪除帳號</h2>
                {stage === 'idle' ? (
                    <>
                        <p>刪除後，帳號、全部修課紀錄與門檻紀錄都會從伺服器移除，這個學號之後可以重新註冊。</p>
                        <Button variant="danger" loading={loadingCounts} onClick={startDelete}>刪除帳號</Button>
                        {countsError && <p className="ui-formerror" role="alert" style={{ marginTop: 'var(--s-3)' }}>{countsError}</p>}
                    </>
                ) : (
                    <div className="st-danger">
                        <div>
                            <p>即將刪除：</p>
                            <dl className="st-counts">
                                <div><dt>修課紀錄</dt><dd className="num">{counts?.enrollmentCount ?? 0} 筆</dd></div>
                                <div><dt>門檻紀錄</dt><dd className="num">{counts?.thresholdRecordCount ?? 0} 筆</dd></div>
                            </dl>
                            <p className="st-warn">刪除後無法復原。</p>
                        </div>

                        <Field label="重新輸入密碼">
                            {p => (
                                <input
                                    {...p} className="ui-input" type="password" autoComplete="current-password"
                                    value={password} onChange={e => setPassword(e.target.value)}
                                />
                            )}
                        </Field>
                        <label className="ui-check">
                            <input type="checkbox" checked={ack} onChange={e => setAck(e.target.checked)} />
                            <span>我了解無法復原</span>
                        </label>

                        <div aria-live="polite">
                            {error && <p className="ui-formerror" role="alert">{error}</p>}
                        </div>

                        <div className="ui-actions">
                            <Button onClick={cancel} disabled={busy}>取消</Button>
                            <Button variant="danger" loading={busy} disabled={!password || !ack} onClick={confirmDelete}>確定刪除</Button>
                        </div>
                    </div>
                )}
            </section>
        </div>
    );
}
