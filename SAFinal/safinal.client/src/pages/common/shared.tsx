import { useId, useState, type ReactNode } from 'react';
import type { JudgeState, ThresholdProgress } from '../../api/types';
import { t } from '../../i18n';
import { fmt } from '../../lib/format';
import Button from '../../ui/Button';
import Dialog from '../../ui/Dialog';
import StatusBadge from '../../ui/StatusBadge';
import { errText } from './helpers';

/** 區塊：標題列顯示進度與狀態徽章，下面是說明與內容 */
export function SectionFrame({ id, title, progress, sub, state, notes, children }: {
    id: string;
    title: string;
    progress: string;
    sub?: string;
    state: JudgeState;
    notes?: string[];
    children?: ReactNode;
}) {
    return (
        <section id={id} className="cm-sec" aria-labelledby={`${id}-h`}>
            <header className="cm-sec-head">
                <h2 id={`${id}-h`}>{title}</h2>
                <div className="cm-sec-meta">
                    <span className="cm-prog num">{progress}</span>
                    {sub && <span className="cm-prog-sub">{sub}</span>}
                    <StatusBadge state={state} />
                </div>
            </header>
            {notes && notes.length > 0 && <ul className="cm-notes">{notes.map(n => <li key={n}>{n}</li>)}</ul>}
            {children}
        </section>
    );
}

/** 三段選項：點了就送出，不另按儲存 */
export function Segmented({ legend, value, options, disabled, onChange }: {
    legend: string;
    value: string;
    options: { value: string; label: string; tone: 'none' | 'done' | 'pending' }[];
    disabled?: boolean;
    onChange: (v: string) => void;
}) {
    const name = useId();
    return (
        <div className="cm-seg" role="radiogroup" aria-label={legend}>
            {options.map(o => (
                <label key={o.value} className="cm-seg-opt" data-tone={o.tone}>
                    <input type="radio" name={name} checked={value === o.value} disabled={disabled} onChange={() => onChange(o.value)} />
                    <span>{o.label}</span>
                </label>
            ))}
        </div>
    );
}

/** 刪除或清除前的確認 */
export function ConfirmDialog({ title, children, confirmLabel, onConfirm, onClose }: {
    title: string;
    children: ReactNode;
    confirmLabel: string;
    onConfirm: () => Promise<void>;
    onClose: () => void;
}) {
    const [busy, setBusy] = useState(false);
    const [error, setError] = useState('');
    async function go() {
        setBusy(true);
        setError('');
        try {
            await onConfirm();
        } catch (e) {
            setError(errText(e, t('common.deleteFailed')));
            setBusy(false);
        }
    }
    return (
        <Dialog title={title} onClose={() => !busy && onClose()}>
            <p>{children}</p>
            {error && <p className="ui-formerror" role="alert" style={{ marginTop: 'var(--s-3)' }}>{error}</p>}
            <div className="ui-dialog-foot">
                <Button onClick={onClose} disabled={busy}>{t('common.cancel')}</Button>
                <Button variant="danger" loading={busy} onClick={go}>{confirmLabel}</Button>
            </div>
        </Dialog>
    );
}

/** 判定結果：徽章、說明、依據與各分項 */
export function Judgement({ th, extra }: { th: ThresholdProgress | undefined; extra?: ReactNode }) {
    if (!th) return null;
    return (
        <div className="cm-result" aria-live="polite">
            <h3 className="cm-sub-h">{t('cm.result')}</h3>
            <div className="cm-result-main">
                <StatusBadge state={th.state} />
                {th.detail && <span>{th.detail}</span>}
            </div>
            {th.basis && <p className="cm-result-line"><span className="cm-key">{t('cm.basis')}</span>{th.basis}</p>}
            {th.shortfall !== null && th.shortfall > 0 && (
                <p className="cm-result-line">
                    <span className="cm-key">{t('cm.shortfall')}</span>
                    <span className="num">{fmt(th.shortfall)}</span>{th.unit ? ` ${th.unit}` : ''}
                </p>
            )}
            {th.items.length > 0 && (
                <ul className="cm-items">
                    {th.items.map(i => (
                        <li key={i.name}>
                            <span className="cm-items-name">{i.name}</span>
                            {i.current !== null && i.target !== null && (
                                <span className="num cm-items-val">
                                    {t('cm.itemCurrent', { current: fmt(i.current), target: fmt(i.target) })}{i.unit ? ` ${i.unit}` : ''}
                                </span>
                            )}
                            <StatusBadge state={i.state} />
                            {i.note && <span className="cm-items-note">{i.note}</span>}
                        </li>
                    ))}
                </ul>
            )}
            {extra}
        </div>
    );
}

