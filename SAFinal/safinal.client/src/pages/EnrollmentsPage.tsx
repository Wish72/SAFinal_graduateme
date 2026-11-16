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
    return '未分類';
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
            e => alive && setError(e instanceof ApiError ? e.message : '載入失敗'),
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
            toast.show(`已刪除「${deleting.courseName}」`);
            setDeleting(null);
            reload();
        } catch (e) {
            setDelError(e instanceof ApiError ? e.message : '刪除失敗');
        } finally {
            setDelBusy(false);
        }
    }

    const addButton = (
        <Button variant="primary" onClick={() => setForm({ editing: null })}>
            <IconPlus width={16} height={16} />新增修課紀錄
        </Button>
    );

    return (
        <div className="ui-page">
            <div className="ui-pagehead">
                <div>
                    <h1>我的修課紀錄</h1>
                    <p className="ui-lede">每新增或修改一筆，學分進度就會自動重新計算。</p>
                </div>
                {items && items.length > 0 && addButton}
            </div>

            {error && (
                <p className="ui-formerror" role="alert">
                    {error}&emsp;<button type="button" className="ui-btn ui-btn--ghost ui-btn--sm" onClick={reload}>重新載入</button>
                </p>
            )}
            {!items && !error && <p className="ui-loading" role="status">載入中…</p>}

            {items && items.length === 0 && (
                <EmptyState title="還沒有修課紀錄" action={addButton}>
                    新增修過的課之後，學分進度與必修檢核會自動計算。不確定成績時，狀態可以先選「尚未確認」。
                </EmptyState>
            )}

            {items && items.length > 0 && (
                <table className="ui-table rc-table">
                    <thead>
                        <tr>
                            <th scope="col">課程</th>
                            <th scope="col" className="ui-right">學分</th>
                            <th scope="col">類別</th>
                            <th scope="col">學期</th>
                            <th scope="col">狀態</th>
                            <th scope="col"><span className="rc-sr">操作</span></th>
                        </tr>
                    </thead>
                    <tbody>
                        {sorted.map(e => (
                            <tr key={e.id} id={`e${e.id}`} className={hl === String(e.id) ? 'rc-row-hl' : ''}>
                                <td className="rc-cell-main"><span className="rc-name">{e.courseName}</span></td>
                                <td className="ui-right num" data-label="學分">{fmt(e.credits)}</td>
                                <td data-label="類別">{categoryOf(e)}</td>
                                <td data-label="學期"><span className="num">{e.term}</span></td>
                                <td><CourseStatusBadge status={e.status} /></td>
                                <td className="rc-cell-actions">
                                    <div className="rc-actions">
                                        <button type="button" className="ui-iconbtn" aria-label={`修改 ${e.courseName}`} onClick={() => setForm({ editing: e })}>
                                            <IconPencil />
                                        </button>
                                        <button type="button" className="ui-iconbtn" aria-label={`刪除 ${e.courseName}`} onClick={() => { setDelError(''); setDeleting(e); }}>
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
                    資料有更新？到<Link className="ui-link" to="/progress">學分進度</Link>看重新計算的結果。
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
                <Dialog title="刪除這筆修課紀錄？" onClose={() => !delBusy && setDeleting(null)}>
                    <p>
                        <strong>{deleting.courseName}</strong>（<span className="num">{termLabel(deleting.term)}</span>）將從列表移除，學分進度會重新計算。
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
        if (!/^\d{3}$/.test(year)) next.term = '學年請輸入 3 位數，例如 113';
        if (!isEdit) {
            if (custom) {
                if (!name.trim()) next.name = '請輸入課程名稱';
                const cr = Number(credits);
                if (credits === '' || !Number.isFinite(cr) || cr < 0) next.credits = '學分需為 0 以上的數字';
            } else if (courseId === null) {
                next.courseId = '請選擇課程';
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
                await onSaved('修課紀錄已更新');
            } else {
                await enrollmentApi.create(custom
                    ? { custom: { name: name.trim(), credits: Number(credits), category }, term, status }
                    : { courseId: courseId!, term, status });
                await onSaved('修課紀錄已新增');
            }
        } catch (err) {
            setBusy(false);
            if (err instanceof ApiError) {
                if (err.status === 409) {
                    setErrs({ term: '同課程同學期已有紀錄' });
                    setFormError('同課程同學期已有紀錄');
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
                setFormError('儲存失敗，請稍後再試');
            }
        }
    }

    return (
        <Dialog title={isEdit ? '修改修課紀錄' : '新增修課紀錄'} onClose={() => !busy && onClose()} wide>
            <form className="ui-form" onSubmit={onSubmit} noValidate>
                {isEdit ? (
                    <div>
                        <div className="ui-label">課程</div>
                        <p><strong>{editing.courseName}</strong><span className="num">&emsp;{fmt(editing.credits)} 學分</span></p>
                    </div>
                ) : (
                    <>
                        <fieldset className="ui-fieldset">
                            <legend>課程來源</legend>
                            <div className="ui-choices">
                                <label className="ui-choice">
                                    <input type="radio" name="src" checked={!custom} onChange={() => setCustom(false)} />
                                    <span>從科目表選擇</span>
                                </label>
                                <label className="ui-choice">
                                    <input type="radio" name="src" checked={custom} onChange={() => setCustom(true)} />
                                    <span>不在清單內（通識、他系課）</span>
                                </label>
                            </div>
                        </fieldset>

                        {!custom ? (
                            <Field label="課程" error={errs.courseId}>
                                {p => <CoursePicker courses={courses} value={courseId} onChange={setCourseId} control={p} />}
                            </Field>
                        ) : (
                            <>
                                <Field label="課程名稱" error={errs.name}>
                                    {p => <input {...p} className="ui-input" value={name} onChange={e => setName(e.target.value)} />}
                                </Field>
                                <div className="ui-row">
                                    <Field label="學分" error={errs.credits}>
                                        {p => (
                                            <input
                                                {...p} className="ui-input num" type="number" min={0} step={0.5} inputMode="decimal"
                                                value={credits} onChange={e => setCredits(e.target.value)}
                                            />
                                        )}
                                    </Field>
                                    <Field label="類別" error={errs.category}>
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
                    <Field label="類別" error={errs.category}>
                        {p => (
                            <select {...p} className="ui-select" value={editCategory} onChange={e => setEditCategory(e.target.value as DeclaredCategory)}>
                                {CATEGORY_ORDER.map(c => <option key={c} value={c}>{CATEGORY_LABEL[c]}</option>)}
                            </select>
                        )}
                    </Field>
                )}

                <div className="ui-row">
                    <Field label="學年度" error={errs.term} hint="3 位數，例如 113">
                        {p => (
                            <input
                                {...p} className="ui-input num" inputMode="numeric" maxLength={3}
                                value={year} onChange={e => setYear(e.target.value.replace(/\D/g, ''))}
                            />
                        )}
                    </Field>
                    <Field label="學期">
                        {p => (
                            <select {...p} className="ui-select" value={sem} onChange={e => setSem(e.target.value as '1' | '2' | 'S')}>
                                <option value="1">第 1 學期</option>
                                <option value="2">第 2 學期</option>
                                <option value="S">暑修</option>
                            </select>
                        )}
                    </Field>
                </div>

                <fieldset className="ui-fieldset">
                    <legend>修課狀態</legend>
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
                    <Button onClick={onClose} disabled={busy}>取消</Button>
                    <Button type="submit" variant="primary" loading={busy}>{isEdit ? '儲存修改' : '新增修課紀錄'}</Button>
                </div>
            </form>
        </Dialog>
    );
}
