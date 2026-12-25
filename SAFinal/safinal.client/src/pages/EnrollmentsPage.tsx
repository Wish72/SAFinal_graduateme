import Rich from '../i18n/Rich';
import { courseLabel, displayName, t, type MsgKey } from '../i18n';
import { useCallback, useEffect, useMemo, useRef, useState, type FormEvent } from 'react';
import { Link, useLocation } from 'react-router-dom';
import { ApiError, fieldError } from '../api/client';
import { curriculumApi, enrollmentApi, metaApi, progressApi } from '../api/resources';
import type { CourseStatus, CurriculumCourse, DeclaredCategory, DepartmentMeta, Enrollment } from '../api/types';
import { useAuth } from '../auth/authContext';
import CategoryTag from '../ui/CategoryTag';
import YearStepper from '../ui/YearStepper';
import { categoryTone } from '../ui/categoryTone';
import { collegeName } from '../timetable/labels';
import {
    CATEGORY_LABEL, STATUS_LABEL, STATUS_ORDER,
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
import CreditTransferForm, { TransferNote } from './CreditTransferForm';
import './pages.css';

/** 課程來源：本系科目表、外系科目表、自行輸入（design D6） */
type Source = 'own' | 'other' | 'custom';
const SOURCES: [Source, MsgKey][] = [['own', 'enr.fromList'], ['other', 'enr.fromOtherDept'], ['custom', 'enr.notInList']];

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
    // 適用版本是否有系選修類別；載入中或讀不到時當作有，由後端驗證
    const [hasDeptElective, setHasDeptElective] = useState(true);
    const [error, setError] = useState('');
    const [form, setForm] = useState<{ editing: Enrollment | null } | null>(null);
    const [deleting, setDeleting] = useState<Enrollment | null>(null);
    const [transferring, setTransferring] = useState<Enrollment | null>(null);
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
        progressApi.get().then(p => alive && p.credits && setHasDeptElective(p.credits.categories.some(c => c.key === 'dept_elective')), () => undefined);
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
                            <th scope="col" className="rc-cell-cat">{t('enr.category')}</th>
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
                                <td className="rc-cell-cat" data-label={t('enr.category')}>
                                    <CategoryTag tone={categoryTone(e.category, e.declaredCategory)}>{categoryOf(e)}</CategoryTag>
                                    {e.legacyCategory && <span className="rc-sub">{t('enr.legacy')}</span>}
                                    <TransferNote enrollment={e} />
                                </td>
                                <td data-label={t('enr.term')}><span className="num">{e.term}</span></td>
                                <td><CourseStatusBadge status={e.status} /></td>
                                <td className="rc-cell-actions">
                                    <div className="rc-actions">
                                        {(e.canTransfer || e.creditTransfer) && (
                                            <button type="button" className="ui-btn ui-btn--ghost ui-btn--sm" aria-label={t('enr.transfer.buttonAria', { name: courseLabel(e.courseName, e.courseNameEn) })} onClick={() => setTransferring(e)}>
                                                {t('enr.transfer.button')}
                                            </button>
                                        )}
                                        {!e.legacyCategory && (
                                            <button type="button" className="ui-iconbtn" aria-label={t('enr.editAria', { name: courseLabel(e.courseName, e.courseNameEn) })} onClick={() => setForm({ editing: e })}>
                                                <IconPencil />
                                            </button>
                                        )}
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
                    hasDeptElective={hasDeptElective}
                    onClose={() => setForm(null)}
                    onSaved={msg => {
                        setForm(null);
                        toast.show(msg);
                        reload();
                    }}
                />
            )}

            {transferring && (
                <CreditTransferForm
                    enrollment={transferring}
                    courses={courses}
                    onClose={() => setTransferring(null)}
                    onSaved={msg => {
                        setTransferring(null);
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

/** 學年度步進的下限（3 位數民國年） */
const YEAR_MIN = 100;

function EnrollmentForm({ editing, courses, hasDeptElective, onClose, onSaved }: {
    editing: Enrollment | null;
    courses: CurriculumCourse[];
    hasDeptElective: boolean;
    onClose: () => void;
    onSaved: (msg: string) => void | Promise<void>;
}) {
    const isEdit = editing !== null;
    const initTerm = editing ? splitTerm(editing.term) : { year: currentAcademicYear(), sem: '1' as const };

    const { user } = useAuth();
    const [source, setSource] = useState<Source>('own');
    const custom = source === 'custom';
    const [courseId, setCourseId] = useState<number | null>(null);
    const [depts, setDepts] = useState<DepartmentMeta[] | null>(null);
    const [deptsError, setDeptsError] = useState('');
    const [otherDept, setOtherDept] = useState('');
    const cache = useRef(new Map<string, CurriculumCourse[]>());
    const [otherState, setOtherState] = useState<{ dept: string; courses: CurriculumCourse[] | null; error: string }>({ dept: '', courses: null, error: '' });
    const [name, setName] = useState('');
    const [credits, setCredits] = useState('');
    const canPickCat = hasDeptElective;
    const [customCat, setCustomCat] = useState<DeclaredCategory>(editing?.declaredCategory === 'DeptElective' ? 'DeptElective' : 'OtherDept');
    const editCat = isEdit && editing.selfReported && (editing.declaredCategory === 'OtherDept' || editing.declaredCategory === 'DeptElective');
    const [year, setYear] = useState(initTerm.year);
    const [sem, setSem] = useState<'1' | '2' | 'S'>(initTerm.sem);
    const [status, setStatus] = useState<CourseStatus>(editing?.status ?? 'Passed');
    const [errs, setErrs] = useState<Record<string, string>>({});
    const [formError, setFormError] = useState('');
    const [busy, setBusy] = useState(false);

    const term = `${year}-${sem}`;

    // 外系科目表：選了外系才載入系所清單；各系清單載入一次後快取（design D6）
    useEffect(() => {
        if (source !== 'other' || depts) return;
        let alive = true;
        metaApi.departments().then(
            d => alive && setDepts(d),
            e => alive && setDeptsError(e instanceof ApiError ? e.message : t('profile.deptsFailed')),
        );
        return () => {
            alive = false;
        };
    }, [source, depts]);

    useEffect(() => {
        if (!otherDept) return;
        const hit = cache.current.get(otherDept);
        if (hit) {
            setOtherState({ dept: otherDept, courses: hit, error: '' });
            return;
        }
        let alive = true;
        setOtherState({ dept: otherDept, courses: null, error: '' });
        curriculumApi.courses(otherDept).then(
            list => {
                cache.current.set(otherDept, list);
                if (alive) setOtherState({ dept: otherDept, courses: list, error: '' });
            },
            e => alive && setOtherState({ dept: otherDept, courses: null, error: e instanceof ApiError ? e.message : t('common.loadFailed') }),
        );
        return () => {
            alive = false;
        };
    }, [otherDept]);

    const deptGroups = useMemo(() => {
        const m = new Map<string, DepartmentMeta[]>();
        for (const d of depts ?? []) if (d.department !== user?.department) m.set(d.college, [...(m.get(d.college) ?? []), d]);
        return [...m.entries()];
    }, [depts, user?.department]);

    const otherMeta = depts?.find(d => d.department === otherDept);
    const otherName = otherMeta ? displayName({ name: otherMeta.department, nameEn: otherMeta.nameEn }) : otherDept;
    // 外系課在清單中的分組標成「在○○系：系必修」，只作參考
    const otherCourses = useMemo(
        () => (otherState.dept === otherDept ? otherState.courses ?? [] : []).map(c => ({
            ...c,
            categoryName: c.category === null ? null : t('enr.inDeptCategory', { dept: otherName, cat: c.categoryName ?? c.category }),
        })),
        [otherState, otherDept, otherName],
    );
    const otherPicked = source === 'other' ? otherCourses.find(c => c.courseId === courseId) ?? null : null;

    function changeSource(s: Source) {
        setSource(s);
        setCourseId(null);
        setErrs({});
    }

    async function onSubmit(e: FormEvent) {
        e.preventDefault();
        const next: Record<string, string> = {};
        if (!/^\d{3}$/.test(year)) next.term = t('enr.errYear');
        if (!isEdit) {
            if (custom) {
                if (!name.trim()) next.name = t('enr.errName');
                const cr = Number(credits);
                if (credits === '' || !Number.isFinite(cr) || cr < 0) next.credits = t('enr.errCredits');
            } else if (source === 'other' && !otherDept) {
                next.department = t('enr.errDept');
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
                // 只有自填課程能改類別（系選修／他系選修）；其他紀錄只送學期與狀態
                await enrollmentApi.update(editing.id, editCat ? { term, status, declaredCategory: customCat } : { term, status });
                await onSaved(t('enr.updated'));
            } else {
                await enrollmentApi.create(custom
                    ? { custom: { name: name.trim(), credits: Number(credits), category: canPickCat ? customCat : 'OtherDept' }, term, status }
                    : { courseId: courseId!, term, status });
                await onSaved(t('enr.added'));
            }
        } catch (err) {
            setBusy(false);
            if (err instanceof ApiError) {
                if (err.status === 409 && err.code === 'repeat_course') {
                    // 同一門課在其他學期已通過或修習中：訊息由後端指出是哪一筆
                    setErrs({});
                    setFormError(err.message);
                } else if (err.status === 409) {
                    setErrs({ term: t('enr.duplicate') });
                    setFormError(t('enr.duplicate'));
                } else {
                    const mapped: Record<string, string> = {};
                    const pairs: [string, string[]][] = [
                        ['courseId', ['courseId']], ['name', ['name']], ['credits', ['credits']],
                        ['term', ['term']], ['status', ['status']], ['category', ['category', 'declaredCategory']],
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

    const categoryFieldset = (
        <fieldset className="ui-fieldset">
            <legend>{t('enr.catLegend')}</legend>
            <div className="ui-choices">
                {(['DeptElective', 'OtherDept'] as const).filter(c => c === 'OtherDept' || canPickCat || customCat === c).map(c => (
                    <label key={c} className="ui-choice">
                        <input type="radio" name="cat" checked={customCat === c} onChange={() => setCustomCat(c)} />
                        <span>{CATEGORY_LABEL[c]}</span>
                    </label>
                ))}
            </div>
            {!canPickCat && <p className="ui-formnote">{t('enr.catNoDeptElective')}</p>}
            {errs.category && <p className="ui-error" role="alert">{errs.category}</p>}
        </fieldset>
    );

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
                                {SOURCES.map(([s, label]) => (
                                    <label key={s} className="ui-choice">
                                        <input type="radio" name="src" checked={source === s} onChange={() => changeSource(s)} />
                                        <span>{t(label)}</span>
                                    </label>
                                ))}
                            </div>
                        </fieldset>

                        {custom && (
                            <p className="ui-formnote">
                                <Rich k="enr.customNote" parts={{ link: <Link className="ui-link" to="/common">{t('enr.customLink')}</Link> }} />
                            </p>
                        )}

                        {source === 'own' && (
                            <Field label={t('enr.course')} error={errs.courseId}>
                                {p => <CoursePicker courses={courses} value={courseId} onChange={setCourseId} control={p} />}
                            </Field>
                        )}

                        {source === 'other' && (
                            <>
                                <p className="ui-formnote">{t('enr.otherDeptNote')}</p>
                                <Field label={t('enr.otherDept')} error={errs.department ?? (deptsError || undefined)}>
                                    {p => (
                                        <select {...p} className="ui-select" value={otherDept} disabled={!depts}
                                            onChange={e => { setOtherDept(e.target.value); setCourseId(null); }}>
                                            <option value="">{depts ? t('enr.chooseDept') : t('common.loading')}</option>
                                            {deptGroups.map(([college, list]) => (
                                                <optgroup key={college} label={collegeName(college)}>
                                                    {list.map(d => <option key={d.department} value={d.department}>{displayName({ name: d.department, nameEn: d.nameEn })}</option>)}
                                                </optgroup>
                                            ))}
                                        </select>
                                    )}
                                </Field>
                                {otherDept && otherState.dept === otherDept && otherState.error && (
                                    <p className="ui-formerror" role="alert">{otherState.error}</p>
                                )}
                                {otherDept && otherState.dept === otherDept && !otherState.error && otherState.courses === null && (
                                    <p className="ui-loading" role="status">{t('common.loading')}</p>
                                )}
                                {otherDept && otherState.courses?.length === 0 && otherState.dept === otherDept && (
                                    <p className="ui-formnote" role="status">
                                        {t('enr.otherDeptEmpty', { dept: otherName })}&emsp;
                                        <button type="button" className="ui-btn ui-btn--ghost ui-btn--sm" onClick={() => changeSource('custom')}>{t('enr.switchToCustom')}</button>
                                    </p>
                                )}
                                {otherCourses.length > 0 && (
                                    <Field label={t('enr.course')} error={errs.courseId}>
                                        {p => <CoursePicker courses={otherCourses} value={courseId} onChange={setCourseId} control={p} />}
                                    </Field>
                                )}
                                {otherPicked?.inOwnVersion && <p className="ui-formnote" role="status">{t('enr.hintSameCourse')}</p>}
                                {otherPicked?.sameNameInOwnDept && <p className="ui-formnote" role="status">{t('enr.hintSameName')}</p>}
                            </>
                        )}

                        {custom && (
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
                                </div>
                                {categoryFieldset}
                            </>
                        )}
                    </>
                )}
                {editCat && categoryFieldset}

                <div className="ui-row">
                    <Field label={t('enr.year')} error={errs.term}>
                        {p => <YearStepper {...p} value={year} onChange={setYear} min={YEAR_MIN} max={Number(currentAcademicYear()) + 1} />}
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
