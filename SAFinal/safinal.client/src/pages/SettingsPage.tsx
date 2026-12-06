import { t } from '../i18n';
import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { ApiError } from '../api/client';
import { accountApi } from '../api/resources';
import { useAuth } from '../auth/authContext';
import { CHAT_CLEARED_EVENT, CHAT_KEY, CHAT_SCOPE_KEY } from '../chat/chatStore';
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
            if (k && (k.startsWith('timetable-') || k === CHAT_KEY || k === CHAT_SCOPE_KEY)) keys.push(k);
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
            setCountsError(e instanceof ApiError ? e.message : t('settings.countsFailed'));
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
            toast.show(t('settings.deleted'));
            navigate('/login', { replace: true, state: { notice: t('settings.deleted') } });
            setUser(null);
        } catch (e) {
            setError(e instanceof ApiError ? e.message : t('settings.deleteFailed'));
            setBusy(false);
        }
    }

    function onClear() {
        const n = clearBrowserData();
        setCleared(n < 0 ? t('settings.clearBlocked') : t('settings.clearedMsg'));
        if (n >= 0) toast.show(t('settings.clearedToast'));
    }

    return (
        <div className="ui-page ui-page--narrow">
            <div className="ui-pagehead">
                <div>
                    <h1>{t('settings.title')}</h1>
                    <p className="ui-lede">{t('settings.signedInAs')} <span className="num">{user?.email}</span></p>
                </div>
            </div>

            <section className="st-section" aria-labelledby="st-browser">
                <h2 id="st-browser">{t('settings.clearTitle')}</h2>
                <p>{t('settings.clearBody')}</p>
                <Button onClick={onClear}>{t('settings.clearTitle')}</Button>
                <div aria-live="polite" style={{ marginTop: 'var(--s-3)' }}>
                    {cleared && <p className="ui-formok">{cleared}</p>}
                </div>
            </section>

            <section className="st-section" aria-labelledby="st-delete">
                <h2 id="st-delete">{t('settings.deleteTitle')}</h2>
                {stage === 'idle' ? (
                    <>
                        <p>{t('settings.deleteBody')}</p>
                        <Button variant="danger" loading={loadingCounts} onClick={startDelete}>{t('settings.deleteTitle')}</Button>
                        {countsError && <p className="ui-formerror" role="alert" style={{ marginTop: 'var(--s-3)' }}>{countsError}</p>}
                    </>
                ) : (
                    <div className="st-danger">
                        <div>
                            <p>{t('settings.aboutToDelete')}</p>
                            <dl className="st-counts">
                                <div><dt>{t('settings.enrollments')}</dt><dd className="num">{t('settings.count', { n: counts?.enrollmentCount ?? 0 })}</dd></div>
                                <div><dt>{t('settings.thresholdRecords')}</dt><dd className="num">{t('settings.count', { n: counts?.thresholdRecordCount ?? 0 })}</dd></div>
                            </dl>
                            <p className="st-warn">{t('settings.irreversible')}</p>
                        </div>

                        <Field label={t('settings.reenter')}>
                            {p => (
                                <input
                                    {...p} className="ui-input" type="password" autoComplete="current-password"
                                    value={password} onChange={e => setPassword(e.target.value)}
                                />
                            )}
                        </Field>
                        <label className="ui-check">
                            <input type="checkbox" checked={ack} onChange={e => setAck(e.target.checked)} />
                            <span>{t('settings.ack')}</span>
                        </label>

                        <div aria-live="polite">
                            {error && <p className="ui-formerror" role="alert">{error}</p>}
                        </div>

                        <div className="ui-actions">
                            <Button onClick={cancel} disabled={busy}>{t('common.cancel')}</Button>
                            <Button variant="danger" loading={busy} disabled={!password || !ack} onClick={confirmDelete}>{t('settings.confirmDelete')}</Button>
                        </div>
                    </div>
                )}
            </section>
        </div>
    );
}
