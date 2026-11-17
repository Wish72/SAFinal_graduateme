import Rich from '../i18n/Rich';
import { t } from '../i18n';
import { useEffect, useMemo, useRef, useState } from 'react';
import { collegeName, courseDept, courseName, dayName, deptName, timeLabel, typeLabel } from './labels';
import type { Course, CourseCatalog, Department } from './types';
import {
    CREDIT_MAX, CREDIT_MIN, CREDIT_MIN_SENIOR, PERIODS,
    courseColor, findReplaced, isRequired, placeCourse, totalCredits,
} from './schedule';
import './timetable.css';

const LIST_LIMIT = 200;

type Drag = { course: Course; from: 'list' | 'plan' } | null;
type Toast = { message: string; undoIds: string[] } | null;

function load<T>(key: string, fallback: T): T {
    try {
        const raw = localStorage.getItem(key);
        return raw ? (JSON.parse(raw) as T) : fallback;
    } catch {
        return fallback;
    }
}
function save(key: string, value: unknown) {
    try {
        localStorage.setItem(key, JSON.stringify(value));
    } catch {
        /* 私密模式等情況寫不進去就算了 */
    }
}

export default function TimetablePage() {
    const [catalog, setCatalog] = useState<CourseCatalog | null>(null);
    const [error, setError] = useState('');

    useEffect(() => {
        fetch('/api/courses')
            .then(r => (r.ok ? r.json() : Promise.reject(new Error(`HTTP ${r.status}`))))
            .then(setCatalog)
            .catch(e => setError(String(e.message ?? e)));
    }, []);

    if (error) return <div className="tt-status">{t('tt.loadFailed', { error })}</div>;
    if (!catalog) return <div className="tt-status">{t('tt.loading')}</div>;
    return <Planner catalog={catalog} />;
}

function Planner({ catalog }: { catalog: CourseCatalog }) {
    const planKey = `timetable-plan-${catalog.term.id}`;
    const byId = useMemo(() => new Map(catalog.courses.map(c => [c.id, c])), [catalog]);

    const [planIds, setPlanIds] = useState<string[]>(() =>
        load<string[]>(planKey, []).filter(id => byId.has(id)));
    const [dept, setDept] = useState<string>(() => load('timetable-dept', 'C510'));
    const [year, setYear] = useState('');
    const [query, setQuery] = useState('');
    const [hideConflicts, setHideConflicts] = useState(false);
    const [drag, setDrag] = useState<Drag>(null);
    const [toast, setToast] = useState<Toast>(null);
    const toastTimer = useRef<number | undefined>(undefined);

    useEffect(() => save(planKey, planIds), [planKey, planIds]);
    useEffect(() => save('timetable-dept', dept), [dept]);

    const plan = useMemo(() => planIds.map(id => byId.get(id)!).filter(Boolean), [planIds, byId]);
    const planSet = useMemo(() => new Set(planIds), [planIds]);
    const credits = totalCredits(plan);

    function showToast(message: string, undoIds: string[]) {
        window.clearTimeout(toastTimer.current);
        setToast({ message, undoIds });
        toastTimer.current = window.setTimeout(() => setToast(null), 7000);
    }

    function addCourse(course: Course) {
        const before = planIds;
        const { plan: next, replaced } = placeCourse(plan, course);
        if (next === plan) return;
        setPlanIds(next.map(c => c.id));
        if (replaced.length) {
            const label = (c: Course) => c.code === course.code
                ? t('tt.sameCourse', { teacher: c.teacher })
                : t('tt.clashing', { name: courseName(c) });
            showToast(t('tt.placed', { name: courseName(course), teacher: course.teacher, replaced: replaced.map(label).join(t('tt.listSep')) }), before);
        }
    }

    function removeCourse(course: Course) {
        const before = planIds;
        setPlanIds(planIds.filter(id => id !== course.id));
        showToast(t('tt.removed', { name: courseName(course) }), before);
    }

    function undo() {
        if (!toast) return;
        setPlanIds(toast.undoIds);
        setToast(null);
    }

    // ---------- 左側課程清單 ----------
    const list = useMemo(() => {
        const q = query.trim().toLowerCase();
        const out: Course[] = [];
        for (const c of catalog.courses) {
            if (dept && c.deptId !== dept) continue;
            if (year && String(c.year) !== year) continue;
            if (q && !`${c.name} ${c.nameEn} ${c.teacher} ${c.code} ${c.id}`.toLowerCase().includes(q)) continue;
            if (hideConflicts && !planSet.has(c.id) && findReplaced(plan, c).length) continue;
            out.push(c);
        }
        return out.sort((a, b) => a.year - b.year || a.code.localeCompare(b.code));
    }, [catalog, dept, year, query, hideConflicts, plan, planSet]);

    const deptGroups = useMemo(() => {
        const groups = new Map<string, Department[]>();
        for (const d of catalog.departments) {
            const g = collegeName(d.college);
            if (!groups.has(g)) groups.set(g, []);
            groups.get(g)!.push(d);
        }
        return [...groups];
    }, [catalog]);

    // ---------- 課表格 ----------
    const preview = drag?.from === 'list' && !planSet.has(drag.course.id) ? drag.course : null;
    const replacedIds = useMemo(
        () => new Set(preview ? findReplaced(plan, preview).map(c => c.id) : []),
        [preview, plan]);

    const usedDays = new Set([...plan, ...(preview ? [preview] : [])].flatMap(c => c.slots.map(s => s.day)));
    const days = [1, 2, 3, 4, 5, ...(usedDays.has(6) ? [6] : []), ...(usedDays.has(0) ? [0] : [])];
    const col = (day: number) => days.indexOf(day) + 2;
    const unscheduled = plan.filter(c => c.slots.length === 0);

    function onGridDrop(e: React.DragEvent) {
        e.preventDefault();
        if (drag?.from === 'list') addCourse(drag.course);
        setDrag(null);
    }
    function onListDrop(e: React.DragEvent) {
        e.preventDefault();
        if (drag?.from === 'plan') removeCourse(drag.course);
        setDrag(null);
    }

    const creditState =
        credits > CREDIT_MAX ? 'over' : credits < CREDIT_MIN_SENIOR ? 'under' : credits < CREDIT_MIN ? 'warn' : 'ok';

    return (
        <div className="tt">
            <header className="tt-header">
                <div>
                    <h1>{t('tt.title')}</h1>
                    <p className="tt-sub">
                        <Rich
                            k="tt.sub"
                            parts={{
                                term: catalog.term.name,
                                fetched: catalog.fetchedAt,
                                link: <a href={catalog.source} target="_blank" rel="noreferrer">{t('tt.source')}</a>,
                            }}
                        />
                    </p>
                </div>
                <div className={`tt-credits tt-credits--${creditState}`}>
                    <div><Rich k="tt.creditsLine" parts={{ credits: <strong>{credits}</strong>, n: plan.length }} /></div>
                    <span>
                        {creditState === 'over' && t('tt.over', { max: CREDIT_MAX })}
                        {creditState === 'under' && t('tt.under', { min: CREDIT_MIN, senior: CREDIT_MIN_SENIOR })}
                        {creditState === 'warn' && t('tt.warn', { min: CREDIT_MIN, senior: CREDIT_MIN_SENIOR })}
                        {creditState === 'ok' && t('tt.ok', { min: CREDIT_MIN, max: CREDIT_MAX })}
                    </span>
                    <small>{t('tt.rule')}</small>
                </div>
            </header>

            <div className="tt-body">
                <aside
                    className={`tt-list ${drag?.from === 'plan' ? 'tt-list--drop' : ''}`}
                    onDragOver={e => drag?.from === 'plan' && e.preventDefault()}
                    onDrop={onListDrop}
                >
                    <div className="tt-filters">
                        <select value={dept} onChange={e => setDept(e.target.value)} aria-label={t('tt.deptFilter')}>
                            <option value="">{t('tt.allDepts')}</option>
                            {deptGroups.map(([g, ds]) => (
                                <optgroup key={g} label={g}>
                                    {ds.map(d => <option key={d.id} value={d.id}>{deptName(d)}</option>)}
                                </optgroup>
                            ))}
                        </select>
                        <select value={year} onChange={e => setYear(e.target.value)} aria-label={t('tt.yearFilter')}>
                            <option value="">{t('tt.allYears')}</option>
                            {[1, 2, 3, 4, 5, 6, 7].map(y => <option key={y} value={y}>{t('tt.yearN', { n: y })}</option>)}
                        </select>
                        <input
                            type="search" placeholder={t('tt.search')}
                            value={query} onChange={e => setQuery(e.target.value)}
                        />
                        <label className="tt-check">
                            <input type="checkbox" checked={hideConflicts} onChange={e => setHideConflicts(e.target.checked)} />
                            {t('tt.hideClash')}
                        </label>
                    </div>
                    {drag?.from === 'plan' && <div className="tt-drop-hint">{t('tt.dropRemove', { name: courseName(drag.course) })}</div>}
                    <div className="tt-count">{t('tt.count', { n: list.length })}{list.length > LIST_LIMIT && t('tt.countLimit', { limit: LIST_LIMIT })}</div>
                    <ul>
                        {list.slice(0, LIST_LIMIT).map(c => {
                            const inPlan = planSet.has(c.id);
                            const clash = inPlan ? [] : findReplaced(plan, c);
                            return (
                                <li
                                    key={c.id}
                                    className={`tt-card ${inPlan ? 'tt-card--in' : ''}`}
                                    draggable={!inPlan}
                                    onDragStart={e => {
                                        e.dataTransfer.effectAllowed = 'move';
                                        e.dataTransfer.setData('text/plain', c.id);
                                        setDrag({ course: c, from: 'list' });
                                    }}
                                    onDragEnd={() => setDrag(null)}
                                    style={{ borderLeftColor: courseColor(c.code) }}
                                >
                                    <div className="tt-card-top">
                                        <span className={`tt-badge ${isRequired(c) ? 'tt-badge--req' : ''}`}>{typeLabel(c)}</span>
                                        <strong>{courseName(c)}</strong>
                                        <button
                                            type="button" className="tt-add" disabled={inPlan}
                                            onClick={() => addCourse(c)}
                                            aria-label={t('tt.addAria', { name: courseName(c) })}
                                        >{inPlan ? t('tt.added') : t('tt.add')}</button>
                                    </div>
                                    <div className="tt-card-meta">
                                        {t('tt.meta', { teacher: c.teacher, credits: c.credits, year: c.year })}{c.group && t('tt.group', { group: c.group })}
                                    </div>
                                    <div className="tt-card-meta">
                                        {timeLabel(c)}{t('tt.dot')}{courseDept(c)}{t('tt.dot')}{c.code}{t('tt.slash')}{c.id}
                                        {c.capacity ? t('tt.seats', { enrolled: c.enrolled ?? 0, capacity: c.capacity }) : ''}
                                    </div>
                                    {clash.length > 0 && (
                                        <div className="tt-card-clash">{t('tt.willReplace', { names: clash.map(courseName).join(t('tt.listSep')) })}</div>
                                    )}
                                    {c.note && <div className="tt-card-note">{c.note}</div>}
                                </li>
                            );
                        })}
                    </ul>
                </aside>

                <section className="tt-main">
                    <div
                        className={`tt-grid ${preview ? 'tt-grid--dragging' : ''}`}
                        style={{ gridTemplateColumns: `56px repeat(${days.length}, minmax(0, 1fr))` }}
                        onDragOver={e => drag?.from === 'list' && e.preventDefault()}
                        onDrop={onGridDrop}
                    >
                        <div className="tt-corner" style={{ gridColumn: 1, gridRow: 1 }} />
                        {days.map(d => (
                            <div key={d} className="tt-dayhead" style={{ gridColumn: col(d), gridRow: 1 }}>{dayName(d)}</div>
                        ))}
                        {PERIODS.map(p => (
                            <div key={p.no} className="tt-period" style={{ gridColumn: 1, gridRow: p.no + 1 }}>
                                <b>{p.no}</b><span>{p.start}</span>
                            </div>
                        ))}
                        {PERIODS.flatMap(p => days.map(d => (
                            <div key={`${d}-${p.no}`} className="tt-cell" style={{ gridColumn: col(d), gridRow: p.no + 1 }} />
                        )))}

                        {plan.flatMap(c => c.slots.map((s, i) => (
                            <div
                                key={`${c.id}-${i}`}
                                className={`tt-block ${replacedIds.has(c.id) ? 'tt-block--replaced' : ''}`}
                                style={{ gridColumn: col(s.day), gridRow: `${s.start + 1} / ${s.end + 2}`, background: courseColor(c.code) }}
                                draggable
                                onDragStart={e => {
                                    e.dataTransfer.effectAllowed = 'move';
                                    e.dataTransfer.setData('text/plain', c.id);
                                    setDrag({ course: c, from: 'plan' });
                                }}
                                onDragEnd={() => setDrag(null)}
                                title={t('tt.blockTitle', { name: courseName(c), teacher: c.teacher, time: timeLabel(c) })}
                            >
                                <button type="button" className="tt-remove" onClick={() => removeCourse(c)} aria-label={t('tt.removeAria', { name: courseName(c) })}>×</button>
                                <strong>{courseName(c)}</strong>
                                <span>{c.teacher}</span>
                                <span>{s.startTime}–{s.endTime}</span>
                            </div>
                        )))}

                        {preview?.slots.map((s, i) => (
                            <div
                                key={`preview-${i}`}
                                className={`tt-ghost ${replacedIds.size ? 'tt-ghost--clash' : ''}`}
                                style={{ gridColumn: col(s.day), gridRow: `${s.start + 1} / ${s.end + 2}` }}
                            >
                                <strong>{courseName(preview)}</strong>
                                <span>{replacedIds.size ? t('tt.dropReplace') : t('tt.canDrop')}</span>
                            </div>
                        ))}
                    </div>

                    {(unscheduled.length > 0 || (preview && preview.slots.length === 0)) && (
                        <div className="tt-unscheduled">
                            <h2>{t('tt.unscheduled')}</h2>
                            {preview && preview.slots.length === 0 && <span className="tt-chip tt-chip--ghost">{t('tt.dropAdd', { name: courseName(preview) })}</span>}
                            {unscheduled.map(c => (
                                <span key={c.id} className="tt-chip" style={{ borderColor: courseColor(c.code) }}>
                                    {t('tt.chip', { name: courseName(c), credits: c.credits })}
                                    <button type="button" onClick={() => removeCourse(c)} aria-label={t('tt.removeAria', { name: courseName(c) })}>×</button>
                                </span>
                            ))}
                        </div>
                    )}

                    <p className="tt-disclaimer">
                        {t('tt.disclaimer')}
                    </p>
                </section>
            </div>

            {toast && (
                <div className="tt-toast" role="status">
                    {toast.message}
                    <button type="button" onClick={undo}>{t('tt.undo')}</button>
                </div>
            )}
        </div>
    );
}
