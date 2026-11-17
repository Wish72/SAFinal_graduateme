import Rich from '../i18n/Rich';
import { t } from '../i18n';
import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { ApiError, fieldError } from '../api/client';
import { thresholdApi } from '../api/resources';
import type { ThresholdRecord, ThresholdRecordStatus, ThresholdRequirement } from '../api/types';
import { RECORD_STATUS_LABEL, fmt } from '../lib/format';
import Button from '../ui/Button';
import Dialog from '../ui/Dialog';
import EmptyState from '../ui/EmptyState';
import Field from '../ui/Field';
import { IconPencil, IconPlus, IconTrash } from '../ui/Icons';
import StatusBadge from '../ui/StatusBadge';
import { useToast } from '../ui/toastContext';
import './pages.css';

const STATUS_ORDER: ThresholdRecordStatus[] = ['Completed', 'InProgress', 'Unconfirmed'];

function today(): string {
    return new Date().toLocaleDateString('sv-SE');
}

function valueText(r: ThresholdRecord | { kind: string; value: number | null; unit: string | null }): string {
    if (r.kind === 'Flag') return '—';
    if (r.value === null || r.value === undefined) return t('thr.unfilled');
    return r.kind === 'Score' ? fmt(r.value) : `${fmt(r.value)}${r.unit ? ` ${r.unit}` : ''}`;
}

function RecordBadge({ status }: { status: ThresholdRecordStatus }) {
    const tone = status === 'Completed' ? 'done' : status === 'InProgress' ? 'pending' : 'rule_missing';
    return <StatusBadge state={tone} label={RECORD_STATUS_LABEL[status]} />;
}

export default function ThresholdsPage() {
    const toast = useToast();
    const [reqs, setReqs] = useState<ThresholdRequirement[] | null>(null);
    const [records, setRecords] = useState<ThresholdRecord[]>([]);
    const [error, setError] = useState('');
    const [form, setForm] = useState<{ editing: ThresholdRecord | null; reqId: number } | null>(null);
    const [deleting, setDeleting] = useState<ThresholdRecord | null>(null);
    const [delBusy, setDelBusy] = useState(false);
    const [delError, setDelError] = useState('');

    const [tick, setTick] = useState(0);
    const reload = useCallback(() => setTick(t => t + 1), []);

    useEffect(() => {
        let alive = true;
        Promise.all([thresholdApi.requirements(), thresholdApi.records()]).then(
            ([r, rec]) => {
                if (!alive) return;
                setReqs(r);
                setRecords(rec);
                setError('');
            },
            e => alive && setError(e instanceof ApiError ? e.message : t('common.loadFailed')),
        );
        return () => {
            alive = false;
        };
    }, [tick]);

    async function confirmDelete() {
        if (!deleting) return;
        setDelBusy(true);
        setDelError('');
        try {
            await thresholdApi.remove(deleting.id);
            toast.show(t('thr.deleted'));
            setDeleting(null);
            reload();
        } catch (e) {
            setDelError(e instanceof ApiError ? e.message : t('common.deleteFailed'));
        } finally {
            setDelBusy(false);
        }
    }

    return (
        <div className="ui-page">
            <div className="ui-pagehead">
                <div>
                    <h1>{t('thr.title')}</h1>
                    <p className="ui-lede">{t('thr.lede')}</p>
                </div>
            </div>

            {error && (
                <p className="ui-formerror" role="alert">
                    {error}&emsp;<button type="button" className="ui-btn ui-btn--ghost ui-btn--sm" onClick={reload}>{t('common.reload')}</button>
                </p>
            )}
            {!reqs && !error && <p className="ui-loading" role="status">{t('common.loading')}</p>}

            {reqs && reqs.length === 0 && (
                <EmptyState title={t('thr.emptyTitle')}>
                    {t('thr.emptyBody')}
                </EmptyState>
            )}

            {reqs?.map(req => {
                const list = records.filter(r => r.thresholdRequirementId === req.id);
                return (
                    <section key={req.id} className="rc-group" aria-labelledby={`th${req.id}`}>
                        <div className="rc-group-head">
                            <div>
                                <h2 id={`th${req.id}`}>{req.name}</h2>
                                <p className="th-req-note">
                                    {req.criterion}
                                    {req.targetValue !== null && req.kind !== 'Flag' && (
                                        <> {req.criterion ? t('thr.dot') : ''}{t('thr.target')} <span className="num">{fmt(req.targetValue)}</span>{req.unit ? ` ${req.unit}` : ''}</>
                                    )}
                                    {!req.ruleConfirmed && <>{'\u2003'}<StatusBadge state="pending" label={req.pendingReason ?? t('thr.rulePending')} /></>}
                                </p>
                            </div>
                            <Button size="sm" onClick={() => setForm({ editing: null, reqId: req.id })}>
                                <IconPlus width={16} height={16} />{t('thr.addShort')}
                            </Button>
                        </div>

                        {list.length === 0 ? (
                            <p className="th-empty">{t('thr.noRecords', { name: req.name })}</p>
                        ) : (
                            <table className="ui-table rc-table">
                                <thead>
                                    <tr>
                                        <th scope="col">{t('thr.date')}</th>
                                        {req.kind !== 'Flag' && <th scope="col" className="ui-right">{req.kind === 'Score' ? t('thr.score') : t('thr.amount')}</th>}
                                        <th scope="col">{t('common.status')}</th>
                                        <th scope="col">{t('thr.note')}</th>
                                        <th scope="col"><span className="rc-sr">{t('common.actions')}</span></th>
                                    </tr>
                                </thead>
                                <tbody>
                                    {list.map(r => (
                                        <tr key={r.id}>
                                            <td className="rc-cell-main"><span className="num rc-name">{r.occurredOn.slice(0, 10)}</span></td>
                                            {req.kind !== 'Flag' && <td className="ui-right num" data-label={req.kind === 'Score' ? t('thr.score') : t('thr.amount')}>{valueText(r)}</td>}
                                            <td><RecordBadge status={r.status} /></td>
                                            <td data-label={t('thr.note')}>{r.note || '—'}</td>
                                            <td className="rc-cell-actions">
                                                <div className="rc-actions">
                                                    <button type="button" className="ui-iconbtn" aria-label={t('thr.editAria', { date: r.occurredOn.slice(0, 10), name: r.requirementName })} onClick={() => setForm({ editing: r, reqId: req.id })}>
                                                        <IconPencil />
                                                    </button>
                                                    <button type="button" className="ui-iconbtn" aria-label={t('thr.deleteAria', { date: r.occurredOn.slice(0, 10), name: r.requirementName })} onClick={() => { setDelError(''); setDeleting(r); }}>
                                                        <IconTrash />
                                                    </button>
                                                </div>
                                            </td>
                                        </tr>
                                    ))}
                                </tbody>
                            </table>
                        )}
                    </section>
                );
            })}

            {form && reqs && (
                <RecordForm
                    editing={form.editing}
                    req={reqs.find(r => r.id === form.reqId)!}
                    onClose={() => setForm(null)}
                    onSaved={msg => {
                        setForm(null);
                        toast.show(msg);
                        reload();
                    }}
                />
            )}

            {deleting && (
                <Dialog title={t('thr.deleteTitle')} onClose={() => !delBusy && setDeleting(null)}>
                    <p>
                        <Rich k="thr.deleteBody" parts={{ name: deleting.requirementName, date: <span className="num">{deleting.occurredOn.slice(0, 10)}</span>, value: valueText(deleting) }} />
                    </p>
                    {delError && <p className="ui-formerror" role="alert" style={{ marginTop: 'var(--s-3)' }}>{delError}</p>}
                    <div className="ui-dialog-foot">
                        <Button onClick={() => setDeleting(null)} disabled={delBusy}>{t('common.cancel')}</Button>
                        <Button variant="danger" loading={delBusy} onClick={confirmDelete}>{t('common.delete')}</Button>
                    </div>
                </Dialog>
            )}
        </div>
    );
}

function RecordForm({ editing, req, onClose, onSaved }: {
    editing: ThresholdRecord | null;
    req: ThresholdRequirement;
    onClose: () => void;
    onSaved: (msg: string) => void | Promise<void>;
}) {
    const isEdit = editing !== null;
    const [value, setValue] = useState(editing?.value !== null && editing?.value !== undefined ? String(editing.value) : '');
    const [status, setStatus] = useState<ThresholdRecordStatus>(editing?.status ?? 'Completed');
    const [date, setDate] = useState(editing ? editing.occurredOn.slice(0, 10) : today());
    const [note, setNote] = useState(editing?.note ?? '');
    const [errs, setErrs] = useState<Record<string, string>>({});
    const [formError, setFormError] = useState('');
    const [busy, setBusy] = useState(false);

    const unitParen = req.unit ? t('thr.unitParen', { unit: req.unit }) : '';
    const valueLabel = req.kind === 'Score' ? t('thr.score') : req.kind === 'Hours' ? t('thr.hours') + unitParen : t('thr.amount') + unitParen;

    async function onSubmit(e: FormEvent) {
        e.preventDefault();
        const next: Record<string, string> = {};
        let numeric: number | null = null;
        if (req.kind !== 'Flag' && value.trim() !== '') {
            numeric = Number(value);
            if (!Number.isFinite(numeric)) next.value = t('thr.errNumber');
            else if (numeric < 0) next.value = t('thr.errNegative');
        }
        if (!date) next.occurredOn = t('thr.errDate');
        setErrs(next);
        setFormError('');
        if (Object.keys(next).length) return;

        const body = {
            thresholdRequirementId: req.id,
            value: req.kind === 'Flag' ? null : numeric,
            status,
            occurredOn: date,
            note: note.trim() || undefined,
        };
        setBusy(true);
        try {
            if (editing) await thresholdApi.update(editing.id, body);
            else await thresholdApi.create(body);
            await onSaved(isEdit ? t('thr.updated') : t('thr.added'));
        } catch (err) {
            setBusy(false);
            if (err instanceof ApiError) {
                const mapped: Record<string, string> = {};
                for (const k of ['value', 'status', 'occurredOn', 'note']) {
                    const m = fieldError(err.errors, k);
                    if (m) mapped[k] = m;
                }
                setErrs(mapped);
                // 後端 400 的整體訊息（例如「時數需為 0 以上」）一定顯示出來
                setFormError(err.message);
            } else {
                setFormError(t('common.saveFailed'));
            }
        }
    }

    return (
        <Dialog title={isEdit ? t('thr.editTitle', { name: req.name }) : t('thr.addTitle', { name: req.name })} onClose={() => !busy && onClose()}>
            <form className="ui-form" onSubmit={onSubmit} noValidate>
                {req.kind !== 'Flag' && (
                    <Field label={valueLabel} error={errs.value}>
                        {p => (
                            <input
                                {...p} className="ui-input num" type="number" step="any" inputMode="decimal"
                                value={value} onChange={e => setValue(e.target.value)}
                            />
                        )}
                    </Field>
                )}
                <Field label={t('thr.date')} error={errs.occurredOn}>
                    {p => <input {...p} className="ui-input num" type="date" value={date} onChange={e => setDate(e.target.value)} />}
                </Field>
                <fieldset className="ui-fieldset">
                    <legend>{t('common.status')}</legend>
                    <div className="ui-choices">
                        {STATUS_ORDER.map(s => (
                            <label key={s} className="ui-choice">
                                <input type="radio" name="tstatus" checked={status === s} onChange={() => setStatus(s)} />
                                <span>{RECORD_STATUS_LABEL[s]}</span>
                            </label>
                        ))}
                    </div>
                    {errs.status && <p className="ui-error" role="alert">{errs.status}</p>}
                </fieldset>
                <Field label={t('thr.noteOptional')} error={errs.note}>
                    {p => <input {...p} className="ui-input" value={note} maxLength={200} onChange={e => setNote(e.target.value)} />}
                </Field>

                <div aria-live="polite">
                    {formError && <p className="ui-formerror" role="alert">{formError}</p>}
                </div>

                <div className="ui-dialog-foot" style={{ marginTop: 0 }}>
                    <Button onClick={onClose} disabled={busy}>{t('common.cancel')}</Button>
                    <Button type="submit" variant="primary" loading={busy}>{isEdit ? t('common.saveEdit') : t('thr.add')}</Button>
                </div>
            </form>
        </Dialog>
    );
}
