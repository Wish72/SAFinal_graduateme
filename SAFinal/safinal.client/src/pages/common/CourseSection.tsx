import { useState, type FormEvent, type KeyboardEvent } from 'react';
import { ApiError, fieldError } from '../../api/client';
import { commonApi } from '../../api/resources';
import type { CommonCourse, CommonStatus, GeGroup } from '../../api/types';
import { displayName, t } from '../../i18n';
import { COMMON_STATUS_LABEL, COMMON_STATUS_ORDER, fmt } from '../../lib/format';
import Button from '../../ui/Button';
import Field from '../../ui/Field';
import { IconTrash } from '../../ui/Icons';
import StatusBadge from '../../ui/StatusBadge';
import { useToast } from '../../ui/toastContext';
import { errText, type SectionProps } from './helpers';
import { ConfirmDialog, SectionFrame } from './shared';

/** 核心與多元：領域分頁＋課程清單＋自填＋已登錄清單 */
export default function CourseSection({ data, reload, group }: SectionProps & { group: GeGroup & { key: 'core' | 'diverse' } }) {
    const toast = useToast();
    const gk = group.key;
    const id = `cm-${gk}`;
    const [tab, setTab] = useState(group.domains[0]?.name ?? '');
    const [q, setQ] = useState('');
    const [openKey, setOpenKey] = useState<string | null>(null);
    const [busy, setBusy] = useState(false);
    const [error, setError] = useState('');
    const [deleting, setDeleting] = useState<CommonCourse | null>(null);

    const catalog = data.catalog.filter(c => c.group === gk);
    const courses = data.courses.filter(c => c.group === gk);
    const kw = q.trim().toLowerCase();
    const domainOrder = group.domains.map(d => d.name);
    const visible = kw
        ? catalog.filter(c => c.name.toLowerCase().includes(kw)).sort((a, b) => domainOrder.indexOf(a.domain) - domainOrder.indexOf(b.domain))
        : catalog.filter(c => c.domain === tab);
    const cur = group.domains.find(d => d.name === tab);
    const statusOf = (recordId: number | null) => courses.find(c => c.id === recordId)?.status;

    async function run(fn: () => Promise<void>) {
        setBusy(true);
        setError('');
        try {
            await fn();
            await reload();
        } catch (e) {
            setError(errText(e));
        } finally {
            setBusy(false);
        }
    }

    function add(key: string, name: string, status: CommonStatus) {
        void run(async () => {
            await commonApi.addCourse({ catalogKey: key, status });
            setOpenKey(null);
            toast.show(t('cm.added', { name }));
        });
    }

    function onTabKey(e: KeyboardEvent<HTMLDivElement>) {
        const i = domainOrder.indexOf(tab);
        if (e.key === 'ArrowRight' || e.key === 'ArrowLeft') {
            e.preventDefault();
            const n = domainOrder[(i + (e.key === 'ArrowRight' ? 1 : domainOrder.length - 1)) % domainOrder.length];
            setTab(n);
            document.getElementById(`${id}-tab-${domainOrder.indexOf(n)}`)?.focus();
        }
    }

    const conds: string[] = [];
    if (gk === 'core' && group.domainMinCourses) conds.push(t('cm.cond.minCourses', { n: group.domainMinCourses }));
    if (gk === 'diverse' && group.minDomains) conds.push(t('cm.cond.domains', { n: group.domainCount ?? 0, min: group.minDomains }));
    if (gk === 'diverse' && group.frameworkRequired !== null) {
        conds.push(t('cm.cond.framework', { a: fmt(group.frameworkConfirmed), b: fmt(group.frameworkRequired) }));
    }

    return (
        <SectionFrame
            id={id} title={t(gk === 'core' ? 'cm.sec.core' : 'cm.sec.diverse')}
            progress={t('cm.progCredits', { a: fmt(group.confirmed), b: fmt(group.required) })}
            sub={group.inProgress > 0 ? t('cm.inProgressCredits', { n: fmt(group.inProgress) }) : undefined}
            state={group.state} notes={group.notes}
        >
            {conds.length > 0 && <p className="cm-conds">{conds.map(c => <span key={c} className="num">{c}</span>)}</p>}

            {group.waiver && (
                <div className="cm-waiver">
                    <div className="cm-waiver-head">
                        <strong>{t('cm.waiver.title')}</strong>
                        <StatusBadge
                            state={group.waiver.established ? 'done' : 'rule_missing'}
                            label={group.waiver.established ? t('cm.waiver.established') : t('cm.waiver.notYet')}
                        />
                    </div>
                    <p>{t('cm.waiver.body', { by: group.waiver.courseName, grants: group.waiver.grantsCourseName, n: fmt(group.waiver.credits) })}</p>
                </div>
            )}

            <div className="cm-picker">
                <Field label={t('cm.search')} hint={t('cm.searchHint')}>
                    {p => <input {...p} className="ui-input" type="search" autoComplete="off" value={q} onChange={e => setQ(e.target.value)} />}
                </Field>

                {!kw && (
                    <div className="cm-tabs" role="tablist" aria-label={t('cm.tabs', { group: group.name })} onKeyDown={onTabKey}>
                        {group.domains.map((d, i) => (
                            <button
                                key={d.name} id={`${id}-tab-${i}`} type="button" role="tab"
                                className="cm-tab" aria-selected={tab === d.name} aria-controls={`${id}-panel`}
                                tabIndex={tab === d.name ? 0 : -1}
                                onClick={() => setTab(d.name)}
                            >
                                {displayName(d)}
                            </button>
                        ))}
                    </div>
                )}

                <div id={`${id}-panel`} role={kw ? undefined : 'tabpanel'} aria-labelledby={kw ? undefined : `${id}-tab-${domainOrder.indexOf(tab)}`}>
                    {!kw && cur && (
                        <p className="cm-domain-sum">
                            <span className="num">
                                {cur.required !== null
                                    ? t('cm.domain.summary', { counted: fmt(cur.counted), required: fmt(cur.required), n: cur.courseCount })
                                    : t('cm.domain.summaryFree', { total: fmt(cur.total), n: cur.courseCount })}
                            </span>
                            {cur.inProgress > 0 && <span className="num"> {t('cm.domain.inProgress', { n: fmt(cur.inProgress) })}</span>}
                            {cur.note && <span className="cm-domain-note"> {cur.note}</span>}
                        </p>
                    )}
                    <h3 className="cm-sub-h">{kw ? t('cm.catalogAll') : t('cm.catalog', { domain: cur ? displayName(cur) : '' })}</h3>
                    <ul className="cm-cat">
                        {visible.length === 0 && <li className="cm-cat-none">{t('cm.noMatch')}</li>}
                        {visible.map(c => {
                            const regStatus = statusOf(c.recordId);
                            const open = openKey === c.key;
                            return (
                                <li key={c.key} className="cm-cat-row" data-disabled={!c.selectable && c.recordId === null ? true : undefined}>
                                    <div className="cm-cat-main">
                                        <span className="cm-cat-name">
                                            {c.name}
                                            {kw && <span className="cm-cat-domain">{displayName({ name: c.domain, nameEn: c.domainEn })}</span>}
                                        </span>
                                        <span className="num cm-cat-cr">{t('cm.credits', { n: fmt(c.credits) })}</span>
                                        {c.recordId !== null ? (
                                            <StatusBadge state="done" label={t('cm.picked', { status: regStatus ? COMMON_STATUS_LABEL[regStatus] : '' })} />
                                        ) : c.selectable ? (
                                            <Button
                                                size="sm" variant="secondary" aria-expanded={open} disabled={busy}
                                                aria-label={t('cm.pickAria', { name: c.name })}
                                                onClick={() => setOpenKey(open ? null : c.key)}
                                            >
                                                {t('cm.pick')}
                                            </Button>
                                        ) : null}
                                    </div>
                                    {c.recordId === null && !c.selectable && c.excludedReason && (
                                        <p className="cm-cat-reason">{c.excludedReason}</p>
                                    )}
                                    {open && (
                                        <div className="cm-pick" role="group" aria-label={t('cm.pickStatus', { name: c.name })}>
                                            <span className="cm-pick-label">{t('cm.pickStatus', { name: c.name })}</span>
                                            {COMMON_STATUS_ORDER.map(s => (
                                                <Button key={s} size="sm" disabled={busy} onClick={() => add(c.key, c.name, s)}>
                                                    {COMMON_STATUS_LABEL[s]}
                                                </Button>
                                            ))}
                                            <Button size="sm" variant="ghost" onClick={() => setOpenKey(null)}>{t('cm.pickClose')}</Button>
                                        </div>
                                    )}
                                </li>
                            );
                        })}
                    </ul>
                </div>
            </div>

            {error && <p className="ui-formerror" role="alert">{error}</p>}

            <CustomForm group={group} onDone={async name => { toast.show(t('cm.added', { name })); await reload(); }} />

            <h3 className="cm-sub-h cm-reg-h">{t('cm.reg.title', { group: group.name })}</h3>
            {courses.length === 0 ? (
                <p className="cm-empty">{t('cm.reg.empty')}</p>
            ) : (
                <ul className="cm-reg">
                    {courses.map(c => (
                        <RegRow
                            key={c.id} c={c} group={group} busy={busy}
                            onChange={(status, domain) => void run(async () => {
                                await commonApi.updateCourse(c.id, { status, domain });
                                toast.show(t('cm.updated', { name: c.name }));
                            })}
                            onDelete={() => setDeleting(c)}
                        />
                    ))}
                </ul>
            )}

            {deleting && (
                <ConfirmDialog
                    title={t('cm.reg.deleteTitle')} confirmLabel={t('common.delete')}
                    onClose={() => setDeleting(null)}
                    onConfirm={async () => {
                        await commonApi.removeCourse(deleting.id);
                        toast.show(t('cm.deleted', { name: deleting.name }));
                        setDeleting(null);
                        await reload();
                    }}
                >
                    {t('cm.reg.deleteBody', { name: deleting.name })}
                </ConfirmDialog>
            )}
        </SectionFrame>
    );
}

function RegRow({ c, group, busy, onChange, onDelete }: {
    c: CommonCourse;
    group: GeGroup;
    busy: boolean;
    onChange: (status: CommonStatus, domain?: string) => void;
    onDelete: () => void;
}) {
    return (
        <li className="cm-reg-row" id={`cm-course-${c.id}`}>
            <div className="cm-reg-main">
                <span className="cm-reg-name">{c.name}</span>
                <span className="cm-reg-meta num">{t('cm.credits', { n: fmt(c.credits) })}</span>
                {c.domain && <span className="cm-reg-meta">{displayName({ name: c.domain, nameEn: c.domainEn })}</span>}
            </div>
            {c.needsDomain && (
                <div className="cm-reg-need">
                    <StatusBadge state="pending" label={t('cm.reg.needsDomain')} />
                    <select
                        className="ui-select cm-sel" value="" disabled={busy}
                        aria-label={t('cm.reg.domainAria', { name: c.name })}
                        onChange={e => e.target.value && onChange(c.status, e.target.value)}
                    >
                        <option value="">{t('cm.custom.domainPick')}</option>
                        {group.domains.map(d => <option key={d.name} value={d.name}>{displayName(d)}</option>)}
                    </select>
                    <p className="ui-hint">{t('cm.reg.needsDomainHint')}</p>
                </div>
            )}
            <div className="cm-reg-act">
                <select
                    className="ui-select cm-sel" value={c.status} disabled={busy}
                    aria-label={t('cm.reg.statusAria', { name: c.name })}
                    onChange={e => onChange(e.target.value as CommonStatus)}
                >
                    {COMMON_STATUS_ORDER.map(s => <option key={s} value={s}>{COMMON_STATUS_LABEL[s]}</option>)}
                </select>
                <button type="button" className="ui-iconbtn" aria-label={t('cm.reg.deleteAria', { name: c.name })} onClick={onDelete}>
                    <IconTrash />
                </button>
            </div>
        </li>
    );
}

/** 清單沒有的課：核心預設 3 學分（後端要求必填學分） */
function CustomForm({ group, onDone }: { group: GeGroup & { key: 'core' | 'diverse' }; onDone: (name: string) => Promise<void> }) {
    const [name, setName] = useState('');
    const [domain, setDomain] = useState('');
    const [credits, setCredits] = useState(group.key === 'core' ? '3' : '');
    const [status, setStatus] = useState<CommonStatus>('Passed');
    const [errs, setErrs] = useState<Record<string, string>>({});
    const [formError, setFormError] = useState('');
    const [busy, setBusy] = useState(false);

    async function onSubmit(e: FormEvent) {
        e.preventDefault();
        const next: Record<string, string> = {};
        const cr = Number(credits);
        if (!name.trim()) next.name = t('cm.errName');
        if (!domain) next.domain = t('cm.errDomain');
        if (credits.trim() === '' || !Number.isFinite(cr) || cr <= 0) next.credits = t('cm.errCredits');
        setErrs(next);
        setFormError('');
        if (Object.keys(next).length) return;

        setBusy(true);
        try {
            await commonApi.addCourse({ group: group.key, domain, name: name.trim(), credits: cr, status });
            const added = name.trim();
            setName('');
            if (group.key === 'diverse') setCredits('');
            setBusy(false);
            await onDone(added);
        } catch (err) {
            setBusy(false);
            if (err instanceof ApiError) {
                const mapped: Record<string, string> = {};
                for (const k of ['name', 'domain', 'credits', 'status']) {
                    const m = fieldError(err.errors, k);
                    if (m) mapped[k] = m;
                }
                setErrs(mapped);
                if (!Object.keys(mapped).length) setFormError(err.message);
                else if (err.message === t('cm.errDomain')) setFormError('');
            } else {
                setFormError(t('common.saveFailed'));
            }
        }
    }

    return (
        <form className="cm-custom" onSubmit={onSubmit} noValidate>
            <h3 className="cm-sub-h">{t('cm.custom.title')}</h3>
            <p className="ui-hint">{t('cm.custom.hint')}</p>
            <div className="cm-fields">
                <Field label={t('cm.custom.name')} error={errs.name} className="cm-f-wide">
                    {p => <input {...p} className="ui-input" maxLength={80} value={name} onChange={e => setName(e.target.value)} />}
                </Field>
                <Field label={t('cm.custom.domain')} error={errs.domain}>
                    {p => (
                        <select {...p} className="ui-select" value={domain} onChange={e => setDomain(e.target.value)}>
                            <option value="">{t('cm.custom.domainPick')}</option>
                            {group.domains.map(d => <option key={d.name} value={d.name}>{displayName(d)}</option>)}
                        </select>
                    )}
                </Field>
                <Field label={t('cm.custom.credits')} error={errs.credits}>
                    {p => (
                        <input
                            {...p} className="ui-input num" type="number" step="0.5" inputMode="decimal"
                            value={credits} onChange={e => setCredits(e.target.value)}
                        />
                    )}
                </Field>
                <Field label={t('cm.custom.status')} error={errs.status}>
                    {p => (
                        <select {...p} className="ui-select" value={status} onChange={e => setStatus(e.target.value as CommonStatus)}>
                            {COMMON_STATUS_ORDER.map(s => <option key={s} value={s}>{COMMON_STATUS_LABEL[s]}</option>)}
                        </select>
                    )}
                </Field>
            </div>
            <div aria-live="polite">{formError && <p className="ui-formerror" role="alert">{formError}</p>}</div>
            <div className="ui-actions">
                <Button type="submit" loading={busy}>{t('cm.custom.add')}</Button>
            </div>
        </form>
    );
}
