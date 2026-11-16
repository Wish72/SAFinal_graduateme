import { useEffect, useMemo, useRef, useState } from 'react';
import type { Course, CourseCatalog, Department } from './types';
import {
    CREDIT_MAX, CREDIT_MIN, CREDIT_MIN_SENIOR, DAY_NAMES, PERIODS,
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

    if (error) return <div className="tt-status">開課資料載入失敗：{error}（後端有沒有啟動？）</div>;
    if (!catalog) return <div className="tt-status">載入開課資料中…</div>;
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
                ? `同科目的 ${c.teacher} 老師班`
                : `衝堂的「${c.name}」`;
            showToast(`已放入「${course.name}」（${course.teacher}），取代${replaced.map(label).join('、')}`, before);
        }
    }

    function removeCourse(course: Course) {
        const before = planIds;
        setPlanIds(planIds.filter(id => id !== course.id));
        showToast(`已移除「${course.name}」`, before);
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
            const g = d.college ?? '其他';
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
                    <h1>選課模擬課表</h1>
                    <p className="tt-sub">
                        {catalog.term.name} 學期開課資料（{catalog.fetchedAt} 取自
                        {' '}<a href={catalog.source} target="_blank" rel="noreferrer">長庚課程查詢</a>）。
                        把左邊的課拖進課表；時間衝突的課會直接被置換。
                    </p>
                </div>
                <div className={`tt-credits tt-credits--${creditState}`}>
                    <div><strong>{credits}</strong> 學分・{plan.length} 門</div>
                    <span>
                        {creditState === 'over' && `超過上限 ${CREDIT_MAX} 學分，需系主任同意才可超修`}
                        {creditState === 'under' && `低於最低 ${CREDIT_MIN} 學分（最高年級 ${CREDIT_MIN_SENIOR} 學分）`}
                        {creditState === 'warn' && `低於 ${CREDIT_MIN} 學分（最高年級可修 ${CREDIT_MIN_SENIOR} 學分）`}
                        {creditState === 'ok' && `在 ${CREDIT_MIN}～${CREDIT_MAX} 學分範圍內`}
                    </span>
                    <small>依《選課實施辦法》第 9 條，中醫系上限另計</small>
                </div>
            </header>

            <div className="tt-body">
                <aside
                    className={`tt-list ${drag?.from === 'plan' ? 'tt-list--drop' : ''}`}
                    onDragOver={e => drag?.from === 'plan' && e.preventDefault()}
                    onDrop={onListDrop}
                >
                    <div className="tt-filters">
                        <select value={dept} onChange={e => setDept(e.target.value)} aria-label="開課單位">
                            <option value="">全部系所</option>
                            {deptGroups.map(([g, ds]) => (
                                <optgroup key={g} label={g}>
                                    {ds.map(d => <option key={d.id} value={d.id}>{d.name}</option>)}
                                </optgroup>
                            ))}
                        </select>
                        <select value={year} onChange={e => setYear(e.target.value)} aria-label="年級">
                            <option value="">全部年級</option>
                            {[1, 2, 3, 4, 5, 6, 7].map(y => <option key={y} value={y}>{y} 年級</option>)}
                        </select>
                        <input
                            type="search" placeholder="搜尋課名、老師、科目代號"
                            value={query} onChange={e => setQuery(e.target.value)}
                        />
                        <label className="tt-check">
                            <input type="checkbox" checked={hideConflicts} onChange={e => setHideConflicts(e.target.checked)} />
                            隱藏會衝堂的課
                        </label>
                    </div>
                    {drag?.from === 'plan' && <div className="tt-drop-hint">放到這裡移除「{drag.course.name}」</div>}
                    <div className="tt-count">共 {list.length} 門{list.length > LIST_LIMIT && `，顯示前 ${LIST_LIMIT} 門，請縮小範圍`}</div>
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
                                        <span className={`tt-badge ${isRequired(c) ? 'tt-badge--req' : ''}`}>{c.type.replace('系定', '').replace('校定', '校')}</span>
                                        <strong>{c.name}</strong>
                                        <button
                                            type="button" className="tt-add" disabled={inPlan}
                                            onClick={() => addCourse(c)}
                                            aria-label={`加入 ${c.name}`}
                                        >{inPlan ? '已加入' : '加入'}</button>
                                    </div>
                                    <div className="tt-card-meta">
                                        {c.teacher}・{c.credits} 學分・{c.year} 年級{c.group && ` ${c.group}班`}
                                    </div>
                                    <div className="tt-card-meta">
                                        {c.timeText}・{c.dept}・{c.code}／{c.id}
                                        {c.capacity ? `・${c.enrolled}/${c.capacity} 人` : ''}
                                    </div>
                                    {clash.length > 0 && (
                                        <div className="tt-card-clash">放入會取代：{clash.map(x => x.name).join('、')}</div>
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
                            <div key={d} className="tt-dayhead" style={{ gridColumn: col(d), gridRow: 1 }}>星期{DAY_NAMES[d]}</div>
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
                                title={`${c.name}｜${c.teacher}｜${c.timeText}｜拖回左側可移除`}
                            >
                                <button type="button" className="tt-remove" onClick={() => removeCourse(c)} aria-label={`移除 ${c.name}`}>×</button>
                                <strong>{c.name}</strong>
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
                                <strong>{preview.name}</strong>
                                <span>{replacedIds.size ? '放下即置換衝堂課程' : '可放入'}</span>
                            </div>
                        ))}
                    </div>

                    {(unscheduled.length > 0 || (preview && preview.slots.length === 0)) && (
                        <div className="tt-unscheduled">
                            <h2>未排定時間的課</h2>
                            {preview && preview.slots.length === 0 && <span className="tt-chip tt-chip--ghost">{preview.name}（放下加入）</span>}
                            {unscheduled.map(c => (
                                <span key={c.id} className="tt-chip" style={{ borderColor: courseColor(c.code) }}>
                                    {c.name}・{c.credits} 學分
                                    <button type="button" onClick={() => removeCourse(c)} aria-label={`移除 ${c.name}`}>×</button>
                                </span>
                            ))}
                        </div>
                    )}

                    <p className="tt-disclaimer">
                        本工具僅供預選前模擬排課，不會幫你選課；實際選課結果、人數限制與擋修以校務資訊系統為準。
                    </p>
                </section>
            </div>

            {toast && (
                <div className="tt-toast" role="status">
                    {toast.message}
                    <button type="button" onClick={undo}>復原</button>
                </div>
            )}
        </div>
    );
}
