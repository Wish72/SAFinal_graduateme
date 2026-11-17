import Rich from '../i18n/Rich';
import { courseLabel, t } from '../i18n';
import { useCallback, useEffect, useMemo, useState, type FormEvent } from 'react';
import { Link, useLocation } from 'react-router-dom';
import { ApiError, fieldError } from '../api/client';
import { enrollmentApi, metaApi } from '../api/resources';
import type { CourseStatus, CurriculumCourse, DeclaredCategory, Enrollment } from '../api/types';
import {
    CATEGORY_LABEL, CATEGORY_ORDER, STATUS_LABEL, STATUS_ORDER,
    currentAcademicYear, fmt, splitTerm, termLabel,
} from '../lib/format';
import Button from '../ui/Button';
import Dialog from '../ui/Dialog';
import EmptyState from '../ui/EmptyState';
import Field from '../ui/Field';
import { IconPencil, IconPlus, IconTrash } from '../ui/Icons';
import StatusBadge from '../ui/StatusBadge';
import { useToast } from '../ui/toastContext';
import CoursePicker from './CoursePicker';
import './pages.css';

function termKey(t: string): number {
    const { year, sem } = splitTerm(t);
    return Number(year) * 10 + (sem === 'S' ? 3 : Number(sem));
}

/** 修課狀態用的徽章：沿用四種狀態色加文字，不是畢業判定 */
function CourseStatusBadge({ status }: { status: CourseStatus }) {
    const tone = status === 'Passed' ? 'done' : status === 'Failed' ? 'not_done' : status === 'InProgress' ? 'pending' : 'rule_missing';
    return <StatusBadge state={tone} label={STATUS_LABEL[status]} />;
}

function categoryOf(e: Enrollment): string {
    if (e.categoryName) return e.categoryName;
    if (e.declaredCategory) return CATEGORY_LABEL[e.declaredCategory];
    return t('enr.uncategorized');
}

export default function EnrollmentsPage() {
    const toast = useToast();
    const location = useLocation();
    const [items, setItems] = useState<Enrollment[] | null>(null);
    const [courses, setCourses] = useState<CurriculumCourse[]>([]);
    const [error, setError] = useState('');
    const [form, setForm] = useState<{ editing: Enrollment | null } | null>(null);
    const [deleting, setDeleting] = useState<Enrollment | null>(null);
    const [delBusy, setDelBusy] = useState(false);
    const [delError, setDelError] = useState('');

    const [tick, setTick] = useState(0);
    const reload = useCallback(() => setTick(t => t + 1), []);

    useEffect(() => {
        let alive = true;
        enrollmentApi.list().then(
            d => {
                if (!alive) return;
                setItems(d);
                setError('');
            },
            e => alive && setError(e instanceof ApiError ? e.message : t('common.loadFailed')),
        );
        metaApi.courses().then(c => alive && setCourses(c), () => undefined);
        return () => {
            alive = false;
        };
    }, [tick]);

    const sorted = useMemo(() => [...(items ?? [])].sort((a, b) => termKey(b.term) - termKey(a.term) || a.courseName.localeCompare(b.courseName)), [items]);
    const hl = /^#e(\d+)$/.exec(location.hash)?.[1];

    useEffect(() => {
        if (hl && items) document.getElementById(`e${hl}`)?.scrollIntoView({ block: 'center' });
    }, [hl, items]);

    async function confirmDelete() {
        if (!deleting) return;
        setDelBusy(true);
        setDelError('');
        try {
            await enrollmentApi.remove(deleting.id);
            toast.show(t('enr.deleted', { name: courseLabel(deleting.courseName, deleting.courseNameEn) }));
            setDeleting(null);
            reload();
        } catch (e) {
            setDelError(e instanceof ApiError ? e.message : t('common.deleteFailed'));
        } finally {
            setDelBusy(false);
        }
    }

    const addButton = (
        <Button variant="primary" onClick={() => setForm({ editing: null })}>
            <IconPlus width={16} height={16} />{t('enr.add')}
        </Button>
    );

    return (
        <div className="ui-page">
            <div className="ui-pagehead">
                <div>
                    <h1>{t('enr.title')}</h1>
                    <p className="ui-lede">{t('enr.lede')}</p>
                </div>
                {items && items.length > 0 && addButton}
            </div>

            {error && (
                <p className="ui-formerror" role="alert">
                    {error}&emsp;<button type="button" className="ui-btn ui-btn--ghost ui-btn--sm" onClick={reload}>{t('common.reload')}</button>
                </p>
            )}
            {!items && !error && <p className="ui-loading" role="status">{t('common.loading')}</p>}

            {items && items.length === 0 && (
                <EmptyState title={t('enr.emptyTitle')} action={addButton}>
                    {t('enr.emptyBody')}
                </EmptyState>
            )}

            {items && items.length > 0 && (
                <table className="ui-table rc-table">
                    <thead>
                        <tr>
                            <th scope="col">{t('enr.course')}</th>
                            <th scope="col" className="ui-right">{t('enr.credits')}</th>
                            <th scope="col">{t('enr.category')}</th>
                            <th scope="col">{t('enr.term')}</th>
                            <th scope="col">{t('common.status')}</th>
                            <th scope="col"><span className="rc-sr">{t('common.actions')}</span></th>
                        </tr>
                    </thead>
                    <tbody>
                        {sorted.map(e => (
                            <tr key={e.id} id={`e${e.id}`} className={hl === String(e.id) ? 'rc-row-hl' : ''}>
                                <td className="rc-cell-main"><span className="rc-name">{courseLabel(e.courseName, e.courseNameEn)}</span></td>
                                <td className="ui-right num" data-label={t('enr.credits')}>{fmt(e.credits)}</td>
                                <td data-label={t('enr.category')}>{categoryOf(e)}</td>
                                <td data-label={t('enr.term')}><span className="num">{e.term}</span></td>
                                <td><CourseStatusBadge status={e.status} /></td>
                                <td className="rc-cell-actions">
                                    <div className="rc-actions">
                                        <button type="button" className="ui-iconbtn" aria-label={t('enr.editAria', { name: courseLabel(e.courseName, e.courseNameEn) })} onClick={() => setForm({ editing: e })}>
                                            <IconPencil />
                                        </button>
                                        <button type="button" className="ui-iconbtn" aria-label={t('enr.deleteAria', { name: courseLabel(e.courseName, e.courseNameEn) })} onClick={() => { setDelError(''); setDeleting(e); }}>
                                            <IconTrash />
                                        </button>
                                    </div>
                                </td>
                            </tr>
                        ))}
                    </tbody>
                </table>
            )}

            {items && items.length > 0 && (
                <p className="ui-sub" style={{ marginTop: 'var(--s-4)' }}>
                    <Rich k="enr.updatedHint" parts={{ link: <Link className="ui-link" to="/progress">{t('enr.updatedLink')}</Link> }} />
                </p>
            )}

            {form && (
                <EnrollmentForm
                    editing={form.editing}
                    courses={courses}
                    onClose={() => setForm(null)}
                    onSaved={msg => {
                        setForm(null);
                        toast.show(msg);
                        reload();
                    }}
                />
            )}

            {deleting && (
                <Dialog title={t('enr.deleteTitle')} onClose={() => !delBusy && setDeleting(null)}>
                    <p>
                        <Rich k="enr.deleteBody" parts={{ name: <strong>{courseLabel(deleting.courseName, deleting.courseNameEn)}</strong>, term: <span className="num">{termLabel(deleting.term)}</span> }} />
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

function EnrollmentForm({ editing, courses, onClose, onSaved }: {
    editing: Enrollment | null;
    courses: CurriculumCourse[];
    onClose: () => void;
    onSaved: (msg: string) => void | Promise<void>;
}) {
    const isEdit = editing !== null;
    const initTerm = editing ? splitTerm(editing.term) : { year: currentAcademicYear(), sem: '1' as const };

    const [custom, setCustom] = useState(false);
    const [courseId, setCourseId] = useState<number | null>(null);
    const [name, setName] = useState('');
    const [credits, setCredits] = useState('');
    const [category, setCategory] = useState<DeclaredCategory>('GeneralEd');
    const [year, setYear] = useState(initTerm.year);
    const [sem, setSem] = useState<'1' | '2' | 'S'>(initTerm.sem);
    const [status, setStatus] = useState<CourseStatus>(editing?.status ?? 'Passed');
    const [editCategory, setEditCategory] = useState<DeclaredCategory>(editing?.declaredCategory ?? 'GeneralEd');
    const [errs, setErrs] = useState<Record<string, string>>({});
    const [formError, setFormError] = useState('');
    const [busy, setBusy] = useState(false);

    const term = `${year}-${sem}`;

    async function onSubmit(e: FormEvent) {
        e.preventDefault();
        const next: Record<string, string> = {};
        if (!/^\d{3}$/.test(year)) next.term = t('enr.errYear');
        if (!isEdit) {
            if (custom) {
                if (!name.trim()) next.name = t('enr.errName');
                const cr = Number(credits);
                if (credits === '' || !Number.isFinite(cr) || cr < 0) next.credits = t('enr.errCredits');
            } else if (courseId === null) {
                next.courseId = t('enr.errCourse');
            }
        }
        setErrs(next);
        setFormError('');
        if (Object.keys(next).length) return;

        setBusy(true);
        try {
            if (editing) {
                await enrollmentApi.update(editing.id, {
                    term, status,
                    // 後端每筆都有 courseId；自填課的判斷依據是有沒有宣告類別。PUT 是整筆取代，所以一定要帶回去。
                    declaredCategory: editing.declaredCategory !== null ? editCategory : undefined,
                });
                await onSaved(t('enr.updated'));
            } else {
                await enrollmentApi.create(custom
                    ? { custom: { name: name.trim(), credits: Number(credits), category }, term, status }
                    : { courseId: courseId!, term, status });
                await onSaved(t('enr.added'));
            }
        } catch (err) {
            setBusy(false);
            if (err instanceof ApiError) {
                if (err.status === 409) {
                    setErrs({ term: t('enr.duplicate') });
                    setFormError(t('enr.duplicate'));
                } else {
                    const mapped: Record<string, string> = {};
                    const pairs: [string, string[]][] = [
                        ['courseId', ['courseId']], ['name', ['name']], ['credits', ['credits']],
                        ['category', ['category', 'declaredCategory']], ['term', ['term']], ['status', ['status']],
                    ];
                    for (const [k, names] of pairs) {
                        const m = fieldError(err.errors, ...names);
                        if (m) mapped[k] = m;
                    }
                    setErrs(mapped);
                    if (!Object.keys(mapped).length) setFormError(err.message);
                }
            } else {
                setFormError(t('common.saveFailed'));
            }
        }
    }

    return (
        <Dialog title={isEdit ? t('enr.editTitle') : t('enr.add')} onClose={() => !busy && onClose()} wide>
            <form className="ui-form" onSubmit={onSubmit} noValidate>
                {isEdit ? (
                    <div>
                        <div className="ui-label">{t('enr.course')}</div>
                        <p><strong>{courseLabel(editing.courseName, editing.courseNameEn)}</strong><span className="num">&emsp;{t('common.credits', { n: fmt(editing.credits) })}</span></p>
                    </div>
                ) : (
                    <>
                        <fieldset className="ui-fieldset">
                            <legend>{t('enr.source')}</legend>
                            <div className="ui-choices">
                                <label className="ui-choice">
                                    <input type="radio" name="src" checked={!custom} onChange={() => setCustom(false)} />
                                    <span>{t('enr.fromList')}</span>
                                </label>
                                <label className="ui-choice">
                                    <input type="radio" name="src" checked={custom} onChange={() => setCustom(true)} />
                                    <span>{t('enr.notInList')}</span>
                                </label>
                            </div>
                        </fieldset>

                        {!custom ? (
                            <Field label={t('enr.course')} error={errs.courseId}>
                                {p => <CoursePicker courses={courses} value={courseId} onChange={setCourseId} control={p} />}
                            </Field>
                        ) : (
                            <>
                                <Field label={t('enr.courseName')} error={errs.name}>
                                    {p => <input {...p} className="ui-input" value={name} onChange={e => setName(e.target.value)} />}
                                </Field>
                                <div className="ui-row">
                                    <Field label={t('enr.credits')} error={errs.credits}>
                                        {p => (
                                            <input
                                                {...p} className="ui-input num" type="number" min={0} step={0.5} inputMode="decimal"
                                                value={credits} onChange={e => setCredits(e.target.value)}
                                            />
                                        )}
                                    </Field>
                                    <Field label={t('enr.category')} error={errs.category}>
                                        {p => (
                                            <select {...p} className="ui-select" value={category} onChange={e => setCategory(e.target.value as DeclaredCategory)}>
                                                {CATEGORY_ORDER.map(c => <option key={c} value={c}>{CATEGORY_LABEL[c]}</option>)}
                                            </select>
                                        )}
                                    </Field>
                                </div>
                            </>
                        )}
                    </>
                )}

                {isEdit && editing.declaredCategory !== null && (
                    <Field label={t('enr.category')} error={errs.category}>
                        {p => (
                            <select {...p} className="ui-select" value={editCategory} onChange={e => setEditCategory(e.target.value as DeclaredCategory)}>
                                {CATEGORY_ORDER.map(c => <option key={c} value={c}>{CATEGORY_LABEL[c]}</option>)}
                            </select>
                        )}
                    </Field>
                )}

                <div className="ui-row">
                    <Field label={t('enr.year')} error={errs.term} hint={t('enr.yearHint')}>
                        {p => (
                            <input
                                {...p} className="ui-input num" inputMode="numeric" maxLength={3}
                                value={year} onChange={e => setYear(e.target.value.replace(/\D/g, ''))}
                            />
                        )}
                    </Field>
                    <Field label={t('enr.term')}>
                        {p => (
                            <select {...p} className="ui-select" value={sem} onChange={e => setSem(e.target.value as '1' | '2' | 'S')}>
                                <option value="1">{t('enr.sem1')}</option>
                                <option value="2">{t('enr.sem2')}</option>
                                <option value="S">{t('enr.summer')}</option>
                            </select>
                        )}
                    </Field>
                </div>

                <fieldset className="ui-fieldset">
                    <legend>{t('enr.statusLegend')}</legend>
                    <div className="ui-choices">
                        {STATUS_ORDER.map(s => (
                            <label key={s} className="ui-choice">
                                <input type="radio" name="status" checked={status === s} onChange={() => setStatus(s)} />
                                <span>{STATUS_LABEL[s]}</span>
                            </label>
                        ))}
                    </div>
                    {errs.status && <p className="ui-error" role="alert">{errs.status}</p>}
                </fieldset>

                <div aria-live="polite">
                    {formError && <p className="ui-formerror" role="alert">{formError}</p>}
                </div>

                <div className="ui-dialog-foot" style={{ marginTop: 0 }}>
                    <Button onClick={onClose} disabled={busy}>{t('common.cancel')}</Button>
                    <Button type="submit" variant="primary" loading={busy}>{isEdit ? t('common.saveEdit') : t('enr.add')}</Button>
                </div>
            </form>
        </Dialog>
    );
}
