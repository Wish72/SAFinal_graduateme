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
    if (r.value === null || r.value === undefined) return '未填';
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
            e => alive && setError(e instanceof ApiError ? e.message : '載入失敗'),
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
            toast.show('已刪除門檻紀錄');
            setDeleting(null);
            reload();
        } catch (e) {
            setDelError(e instanceof ApiError ? e.message : '刪除失敗');
        } finally {
            setDelBusy(false);
        }
    }

    return (
        <div className="ui-page">
            <div className="ui-pagehead">
                <div>
                    <h1>我的門檻紀錄</h1>
                    <p className="ui-lede">英文檢定、體育、深耕學園等畢業門檻，記下每次的日期與數值。進度頁會依這些紀錄判定。</p>
                </div>
            </div>

            {error && (
                <p className="ui-formerror" role="alert">
                    {error}&emsp;<button type="button" className="ui-btn ui-btn--ghost ui-btn--sm" onClick={reload}>重新載入</button>
                </p>
            )}
            {!reqs && !error && <p className="ui-loading" role="status">載入中…</p>}

            {reqs && reqs.length === 0 && (
                <EmptyState title="還沒有可記錄的門檻項目">
                    請先到「基本資料」設定系所與入學年度，系統才知道你適用哪些門檻。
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
                                        <> {req.criterion ? '・' : ''}目標 <span className="num">{fmt(req.targetValue)}</span>{req.unit ? ` ${req.unit}` : ''}</>
                                    )}
                                    {!req.ruleConfirmed && <>{'&emsp;'}<StatusBadge state="pending" label={req.pendingReason ?? '規定待確認'} /></>}
                                </p>
                            </div>
                            <Button size="sm" onClick={() => setForm({ editing: null, reqId: req.id })}>
                                <IconPlus width={16} height={16} />新增紀錄
                            </Button>
                        </div>

                        {list.length === 0 ? (
                            <p className="th-empty">還沒有「{req.name}」的紀錄。有成績或時數時，按「新增紀錄」填入。</p>
                        ) : (
                            <table className="ui-table rc-table">
                                <thead>
                                    <tr>
                                        <th scope="col">日期</th>
                                        {req.kind !== 'Flag' && <th scope="col" className="ui-right">{req.kind === 'Score' ? '分數' : '數量'}</th>}
                                        <th scope="col">狀態</th>
                                        <th scope="col">備註</th>
                                        <th scope="col"><span className="rc-sr">操作</span></th>
                                    </tr>
                                </thead>
                                <tbody>
                                    {list.map(r => (
                                        <tr key={r.id}>
                                            <td className="rc-cell-main"><span className="num rc-name">{r.occurredOn.slice(0, 10)}</span></td>
                                            {req.kind !== 'Flag' && <td className="ui-right num" data-label="數量">{valueText(r)}</td>}
                                            <td><RecordBadge status={r.status} /></td>
                                            <td data-label="備註">{r.note || '—'}</td>
                                            <td className="rc-cell-actions">
                                                <div className="rc-actions">
                                                    <button type="button" className="ui-iconbtn" aria-label={`修改 ${r.occurredOn.slice(0, 10)} 的${r.requirementName}紀錄`} onClick={() => setForm({ editing: r, reqId: req.id })}>
                                                        <IconPencil />
                                                    </button>
                                                    <button type="button" className="ui-iconbtn" aria-label={`刪除 ${r.occurredOn.slice(0, 10)} 的${r.requirementName}紀錄`} onClick={() => { setDelError(''); setDeleting(r); }}>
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
                <Dialog title="刪除這筆門檻紀錄？" onClose={() => !delBusy && setDeleting(null)}>
                    <p>
                        {deleting.requirementName}&emsp;<span className="num">{deleting.occurredOn.slice(0, 10)}</span>&emsp;{valueText(deleting)} 的紀錄將被刪除，進度頁會重新判定。
                    </p>
                    {delError && <p className="ui-formerror" role="alert" style={{ marginTop: 'var(--s-3)' }}>{delError}</p>}
                    <div className="ui-dialog-foot">
                        <Button onClick={() => setDeleting(null)} disabled={delBusy}>取消</Button>
                        <Button variant="danger" loading={delBusy} onClick={confirmDelete}>確定刪除</Button>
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

    const valueLabel = req.kind === 'Score' ? '分數' : req.kind === 'Hours' ? `時數${req.unit ? `（${req.unit}）` : ''}` : `數量${req.unit ? `（${req.unit}）` : ''}`;

    async function onSubmit(e: FormEvent) {
        e.preventDefault();
        const next: Record<string, string> = {};
        let numeric: number | null = null;
        if (req.kind !== 'Flag' && value.trim() !== '') {
            numeric = Number(value);
            if (!Number.isFinite(numeric)) next.value = '請輸入數字';
            else if (numeric < 0) next.value = '時數需為 0 以上';
        }
        if (!date) next.occurredOn = '請選擇日期';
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
            await onSaved(isEdit ? '門檻紀錄已更新' : '門檻紀錄已新增');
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
                setFormError('儲存失敗，請稍後再試');
            }
        }
    }

    return (
        <Dialog title={isEdit ? `修改「${req.name}」紀錄` : `新增「${req.name}」紀錄`} onClose={() => !busy && onClose()}>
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
                <Field label="日期" error={errs.occurredOn}>
                    {p => <input {...p} className="ui-input num" type="date" value={date} onChange={e => setDate(e.target.value)} />}
                </Field>
                <fieldset className="ui-fieldset">
                    <legend>狀態</legend>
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
                <Field label="備註（選填）" error={errs.note}>
                    {p => <input {...p} className="ui-input" value={note} maxLength={200} onChange={e => setNote(e.target.value)} />}
                </Field>

                <div aria-live="polite">
                    {formError && <p className="ui-formerror" role="alert">{formError}</p>}
                </div>

                <div className="ui-dialog-foot" style={{ marginTop: 0 }}>
                    <Button onClick={onClose} disabled={busy}>取消</Button>
                    <Button type="submit" variant="primary" loading={busy}>{isEdit ? '儲存修改' : '新增門檻紀錄'}</Button>
                </div>
            </form>
        </Dialog>
    );
}
