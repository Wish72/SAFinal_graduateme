import { useState, type FormEvent } from 'react';
import { ApiError, fieldError } from '../../api/client';
import { commonApi } from '../../api/resources';
import type { CommonItem, EnglishMethod, ShengengForm } from '../../api/types';
import { t } from '../../i18n';
import { fmt } from '../../lib/format';
import Button from '../../ui/Button';
import Field from '../../ui/Field';
import { useToast } from '../../ui/toastContext';
import { errText, parseNum, thresholdOf, type SectionProps } from './helpers';
import { ConfirmDialog, Judgement, SectionFrame } from './shared';

function ruleSourceLine(s: { document: string; version: string | null; retrievedOn: string }): string {
    return t('cm.sourceLine', {
        doc: s.document, version: s.version ? t('cm.sourceVersion', { v: s.version }) : '', date: s.retrievedOn,
    });
}

function str(v: unknown): string {
    return typeof v === 'number' ? String(v) : '';
}

/** 表單底部：儲存與清除（清除前確認） */
function FormActions({ busy, hasItem, onClear }: { busy: boolean; hasItem: boolean; onClear: () => void }) {
    return (
        <div className="ui-actions">
            <Button type="submit" variant="primary" loading={busy}>{t('cm.save')}</Button>
            <Button disabled={!hasItem || busy} onClick={onClear}>{t('cm.clear')}</Button>
        </div>
    );
}

/** 把後端的欄位錯誤整理成欄位對應的訊息 */
function mapErrors(err: ApiError, names: string[]): Record<string, string> {
    const out: Record<string, string> = {};
    for (const n of names) {
        const m = fieldError(err.errors, n);
        if (m) out[n] = m;
    }
    return out;
}

/* ---------- 深耕學園 ---------- */

export function ShengengSection({ data, reload }: SectionProps) {
    const sg = data.shengeng;
    const th = thresholdOf(data, 'shengeng');
    const item = data.items.find(i => i.key === sg.itemKey);
    const [clearing, setClearing] = useState(false);
    const toast = useToast();
    const done = th ? th.items.filter(i => i.state === 'done').length : 0;
    return (
        <SectionFrame
            id="cm-shengeng" title={t('cm.sec.shengeng')}
            progress={th && th.items.length > 0 ? t('cm.progItems', { a: done, b: th.items.length }) : t('cm.progNone')}
            state={th?.state ?? 'not_done'}
        >
            <p className="cm-lead">{t(sg.mode === 'hours' ? 'cm.sg.hoursMode' : 'cm.sg.scoreMode')}</p>
            <p className="ui-hint">{t('cm.sg.note')}</p>
            <p className="ui-hint">{t('cm.sourceLabel')}：{ruleSourceLine(sg.source)}{sg.source.applies ? `；${t('cm.sourceApplies', { applies: sg.source.applies })}` : ''}</p>

            {sg.mode === 'hours'
                ? <HoursForm key={item?.updatedAt ?? 'none'} sg={sg} item={item} reload={reload} onClear={() => setClearing(true)} />
                : <ScoreForm key={item?.updatedAt ?? 'none'} sg={sg} item={item} reload={reload} onClear={() => setClearing(true)} />}

            <Judgement th={th} />

            {clearing && (
                <ConfirmDialog
                    title={t('cm.clearTitle', { name: t('cm.sec.shengeng') })} confirmLabel={t('cm.clearConfirm')}
                    onClose={() => setClearing(false)}
                    onConfirm={async () => {
                        await commonApi.clearItem(sg.itemKey);
                        toast.show(t('cm.cleared'));
                        setClearing(false);
                        await reload();
                    }}
                >
                    {t('cm.clearBody')}
                </ConfirmDialog>
            )}
        </SectionFrame>
    );
}

const HOUR_FIELDS = ['publicAffairs', 'service', 'art', 'humanities'] as const;

function HoursForm({ sg, item, reload, onClear }: { sg: ShengengForm; item?: CommonItem; reload: () => Promise<void>; onClear: () => void }) {
    const toast = useToast();
    const d = item?.detail ?? {};
    const [vals, setVals] = useState<Record<string, string>>(Object.fromEntries(HOUR_FIELDS.map(k => [k, str(d[k])])));
    const [errs, setErrs] = useState<Record<string, string>>({});
    const [formError, setFormError] = useState('');
    const [busy, setBusy] = useState(false);

    const hints: Record<string, string | null> = {
        publicAffairs: sg.publicAffairsMin !== null ? t('cm.sg.hintMin', { n: fmt(sg.publicAffairsMin) }) : null,
        service: sg.serviceMin !== null ? t('cm.sg.hintMin', { n: fmt(sg.serviceMin) }) : null,
        art: sg.artCap !== null ? t('cm.sg.hintCap', { n: fmt(sg.artCap) }) : null,
        humanities: sg.humanitiesCap !== null ? t('cm.sg.hintCap', { n: fmt(sg.humanitiesCap) }) : null,
    };

    async function onSubmit(e: FormEvent) {
        e.preventDefault();
        const next: Record<string, string> = {};
        const detail: Record<string, number> = {};
        for (const k of HOUR_FIELDS) {
            const n = parseNum(vals[k]);
            if (n === 'bad') next[k] = t('cm.errNumber');
            else if (n !== null && n < 0) next[k] = t('cm.errNegative');
            else detail[k] = n ?? 0;
        }
        setErrs(next);
        setFormError('');
        if (Object.keys(next).length) {
            if (Object.values(next).includes(t('cm.errNegative'))) setFormError(t('cm.errNegative'));
            return;
        }
        setBusy(true);
        try {
            await commonApi.putItem(sg.itemKey, { detail });
            toast.show(t('cm.saved'));
            await reload();
        } catch (err) {
            if (err instanceof ApiError) {
                setErrs(mapErrors(err, [...HOUR_FIELDS]));
                setFormError(err.message);
            } else setFormError(errText(err));
        } finally {
            setBusy(false);
        }
    }

    return (
        <form className="cm-form" onSubmit={onSubmit} noValidate>
            <div className="cm-fields">
                {HOUR_FIELDS.map(k => (
                    <Field key={k} label={`${t(`cm.sg.${k}`)}（${t('cm.sg.hours')}）`} error={errs[k]} hint={hints[k]}>
                        {p => (
                            <input
                                {...p} className="ui-input num" type="number" step="any" inputMode="decimal" placeholder="0"
                                value={vals[k]} onChange={e => setVals(v => ({ ...v, [k]: e.target.value }))}
                            />
                        )}
                    </Field>
                ))}
            </div>
            {sg.artTotalMin !== null && <p className="ui-hint">{t('cm.sg.hintArtTotal', { n: fmt(sg.artTotalMin) })}</p>}
            <div aria-live="polite">{formError && <p className="ui-formerror" role="alert">{formError}</p>}</div>
            <FormActions busy={busy} hasItem={!!item} onClear={onClear} />
        </form>
    );
}

function ScoreForm({ sg, item, reload, onClear }: { sg: ShengengForm; item?: CommonItem; reload: () => Promise<void>; onClear: () => void }) {
    const toast = useToast();
    const d = item?.detail ?? {};
    const [score, setScore] = useState(item?.value !== null && item?.value !== undefined ? String(item.value) : '');
    const [checks, setChecks] = useState<Record<string, boolean>>(Object.fromEntries(sg.categories.map(c => [c.key, d[c.key] === true])));
    const [errs, setErrs] = useState<Record<string, string>>({});
    const [formError, setFormError] = useState('');
    const [busy, setBusy] = useState(false);
    const max = sg.maxScore ?? 100;

    async function onSubmit(e: FormEvent) {
        e.preventDefault();
        const n = parseNum(score);
        let msg = '';
        if (n === 'bad') msg = t('cm.errNumber');
        else if (n !== null && n < 0) msg = t('cm.errNegative');
        else if (n !== null && n > max) msg = t('cm.errScore');
        setErrs(msg ? { value: msg } : {});
        setFormError('');
        if (msg) return;
        setBusy(true);
        try {
            await commonApi.putItem(sg.itemKey, { value: typeof n === 'number' ? n : 0, detail: checks });
            toast.show(t('cm.saved'));
            await reload();
        } catch (err) {
            if (err instanceof ApiError) {
                setErrs(mapErrors(err, ['value']));
                setFormError(err.message);
            } else setFormError(errText(err));
        } finally {
            setBusy(false);
        }
    }

    return (
        <form className="cm-form" onSubmit={onSubmit} noValidate>
            <div className="cm-fields">
                <Field
                    label={t('cm.sg.score')} error={errs.value}
                    hint={t('cm.sg.scoreHint', { max: fmt(max), min: fmt(sg.minScore) })}
                >
                    {p => (
                        <input
                            {...p} className="ui-input num" type="number" step="any" inputMode="decimal" placeholder="0"
                            value={score} onChange={e => setScore(e.target.value)}
                        />
                    )}
                </Field>
            </div>
            <fieldset className="ui-fieldset">
                <legend>{t('cm.sg.cats')}</legend>
                <div className="cm-checks">
                    {sg.categories.map(c => (
                        <label key={c.key} className="ui-check">
                            <input type="checkbox" checked={checks[c.key] ?? false} onChange={e => setChecks(v => ({ ...v, [c.key]: e.target.checked }))} />
                            <span>{c.name}</span>
                        </label>
                    ))}
                </div>
                {sg.minTimesEach !== null && <p className="ui-hint">{t('cm.sg.catsHint', { n: sg.minTimesEach })}</p>}
            </fieldset>
            <div aria-live="polite">{formError && <p className="ui-formerror" role="alert">{formError}</p>}</div>
            <FormActions busy={busy} hasItem={!!item} onClear={onClear} />
        </form>
    );
}

/* ---------- 英文畢業門檻 ---------- */

export function EnglishTestSection({ data, reload }: SectionProps) {
    const et = data.englishTest;
    const th = thresholdOf(data, 'english_test');
    const item = data.items.find(i => i.key === 'english_test');
    const [clearing, setClearing] = useState(false);
    const toast = useToast();
    return (
        <SectionFrame
            id="cm-english-test" title={t('cm.sec.englishTest')}
            progress={th && th.items.length > 0 ? th.items[0].name : t('cm.progNone')}
            state={th?.state ?? 'not_done'}
        >
            <p className="ui-hint">{t('cm.sourceLabel')}：{ruleSourceLine(et.source)}{et.source.applies ? `；${t('cm.sourceApplies', { applies: et.source.applies })}` : ''}</p>

            <EnglishForm key={item?.updatedAt ?? 'none'} methods={et.methods} item={item} reload={reload} onClear={() => setClearing(true)} />

            <Judgement
                th={th}
                extra={<p className={th?.state === 'done' ? 'ui-formnote' : 'ui-hint'}>{t('cm.et.register')}</p>}
            />

            {clearing && (
                <ConfirmDialog
                    title={t('cm.clearTitle', { name: t('cm.sec.englishTest') })} confirmLabel={t('cm.clearConfirm')}
                    onClose={() => setClearing(false)}
                    onConfirm={async () => {
                        await commonApi.clearItem('english_test');
                        toast.show(t('cm.cleared'));
                        setClearing(false);
                        await reload();
                    }}
                >
                    {t('cm.clearBody')}
                </ConfirmDialog>
            )}
        </SectionFrame>
    );
}

function EnglishForm({ methods, item, reload, onClear }: { methods: EnglishMethod[]; item?: CommonItem; reload: () => Promise<void>; onClear: () => void }) {
    const toast = useToast();
    const d = item?.detail ?? {};
    const [method, setMethod] = useState(typeof d.method === 'string' ? d.method : '');
    const [score, setScore] = useState(str(d.score));
    const [passed, setPassed] = useState(d.passed === true);
    const [parts, setParts] = useState<Record<string, string>>(() => {
        const o: Record<string, string> = {};
        for (const m of methods) for (const p of m.parts) o[p.key] = str(d[p.key]);
        return o;
    });
    const [errs, setErrs] = useState<Record<string, string>>({});
    const [formError, setFormError] = useState('');
    const [busy, setBusy] = useState(false);
    const m = methods.find(x => x.key === method);
    const unit = (u: string | null) => (u ? ` ${u}` : '');

    function num(raw: string, key: string, next: Record<string, string>): number | undefined {
        const n = parseNum(raw);
        if (n === null) next[key] = t('cm.errScoreRequired');
        else if (n === 'bad') next[key] = t('cm.errNumber');
        else if (n < 0) next[key] = t('cm.errNegative');
        else return n;
        return undefined;
    }

    async function onSubmit(e: FormEvent) {
        e.preventDefault();
        const next: Record<string, string> = {};
        const detail: Record<string, unknown> = { method };
        if (!m) next.method = t('cm.et.errMethod');
        else if (m.type === 'min_score') detail.score = num(score, 'score', next);
        else if (m.type === 'flag') detail.passed = passed;
        else if (m.type === 'peili') for (const p of m.parts) detail[p.key] = num(parts[p.key] ?? '', p.key, next);
        setErrs(next);
        setFormError('');
        if (Object.keys(next).length) {
            if (Object.values(next).includes(t('cm.errNegative'))) setFormError(t('cm.errNegative'));
            return;
        }
        setBusy(true);
        try {
            await commonApi.putItem('english_test', { detail });
            toast.show(t('cm.saved'));
            await reload();
        } catch (err) {
            if (err instanceof ApiError) {
                setErrs({ ...mapErrors(err, ['method', 'score', ...(m?.parts.map(p => p.key) ?? [])]) });
                setFormError(err.message);
            } else setFormError(errText(err));
        } finally {
            setBusy(false);
        }
    }

    return (
        <form className="cm-form" onSubmit={onSubmit} noValidate>
            <div className="cm-fields">
                <Field label={t('cm.et.method')} error={errs.method} className="cm-f-wide">
                    {p => (
                        <select {...p} className="ui-select" value={method} onChange={e => { setMethod(e.target.value); setErrs({}); setFormError(''); }}>
                            <option value="">{t('cm.et.pick')}</option>
                            {methods.map(x => <option key={x.key} value={x.key}>{x.name}</option>)}
                        </select>
                    )}
                </Field>
            </div>

            {m && <p className="ui-hint">{t('cm.et.article', { article: m.article })}</p>}

            {m?.type === 'min_score' && (
                <div className="cm-fields">
                    <Field
                        label={`${t('cm.et.score')}${unit(m.unit)}`} error={errs.score}
                        hint={m.min !== null ? t('cm.et.standard', { min: fmt(m.min), unit: unit(m.unit) }) : undefined}
                    >
                        {p => (
                            <input
                                {...p} className="ui-input num" type="number" step="any" inputMode="decimal"
                                value={score} onChange={e => setScore(e.target.value)}
                            />
                        )}
                    </Field>
                </div>
            )}

            {m?.type === 'flag' && (
                <div>
                    <label className="ui-check">
                        <input type="checkbox" checked={passed} onChange={e => setPassed(e.target.checked)} />
                        <span>{t('cm.et.passed')}</span>
                    </label>
                    <p className="ui-hint">{t('cm.et.passedHint')}</p>
                </div>
            )}

            {m?.type === 'peili' && (
                <>
                    <div className="cm-fields">
                        {m.parts.map(p => (
                            <Field key={p.key} label={p.name} error={errs[p.key]} hint={t('cm.et.partMin', { min: fmt(p.min) })}>
                                {c => (
                                    <input
                                        {...c} className="ui-input num" type="number" step="any" inputMode="decimal"
                                        value={parts[p.key] ?? ''} onChange={e => setParts(v => ({ ...v, [p.key]: e.target.value }))}
                                    />
                                )}
                            </Field>
                        ))}
                    </div>
                    {m.groups.length > 0 && (
                        <p className="ui-hint">{m.groups.map(g => t('cm.et.groupMin', { name: g.name, min: fmt(g.min) })).join('；')}</p>
                    )}
                </>
            )}

            {m?.type === 'review' && <p className="ui-formnote">{t('cm.et.reviewNote')}</p>}

            <div aria-live="polite">{formError && <p className="ui-formerror" role="alert">{formError}</p>}</div>
            <FormActions busy={busy} hasItem={!!item} onClear={onClear} />
        </form>
    );
}
