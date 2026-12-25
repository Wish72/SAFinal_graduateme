import Rich from '../i18n/Rich';
import { isEn, t } from '../i18n';
import { useAuth } from '../auth/authContext';
import { useEffect, useMemo, useRef, useState } from 'react';
import { collegeName, courseDept, courseName, dayName, deptName, timeLabel, typeLabel } from './labels';
import type { Course, CourseCatalog, Department, GeneralEdData, GeRuleSet } from './types';
import {
    CREDIT_MAX, CREDIT_MIN, CREDIT_MIN_SENIOR, PERIODS,
    insertForPlacement, isRequired, makeGeTagger, movePreference, previewAppend, resolvePreferences, ruleSetForYear,
    type GeContext, type GeTag, type PrefEntry,
} from './schedule';
import './timetable.css';

const LIST_LIMIT = 200;

type Drag = { course: Course; from: 'list' | 'plan' | 'pref' } | null;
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
    // 通識領域對照：載入失敗時照常排課，只是沒有領域篩選與通識上限（undefined＝載入中）
    const [generalEd, setGeneralEd] = useState<GeneralEdData | null | undefined>(undefined);
    const [error, setError] = useState('');

    useEffect(() => {
        fetch('/api/courses')
            .then(r => (r.ok ? r.json() : Promise.reject(new Error(`HTTP ${r.status}`))))
            .then(setCatalog)
            .catch(e => setError(String(e.message ?? e)));
        fetch('/api/courses/general-ed')
            .then(r => (r.ok ? r.json() : Promise.reject(new Error(`HTTP ${r.status}`))))
            .then(setGeneralEd)
            .catch(() => setGeneralEd(null));
    }, []);

    if (error) return <div className="tt-status">{t('tt.loadFailed', { error })}</div>;
    if (!catalog || generalEd === undefined) return <div className="tt-status">{t('tt.loading')}</div>;
    return <Planner catalog={catalog} generalEd={generalEd} />;
}

const COHORT_KEY = 'timetable-ge-cohort';

/** 通識歸屬的顯示文字：「核心－藝術與人文思維」或「通識－領域待確認」 */
function geLabel(tag: GeTag, ruleSet: GeRuleSet): string {
    if (tag.group === 'unknown') return t('tt.geTagUnknown');
    const d = ruleSet.domains.find(x => x.group === tag.group && x.name === tag.domain);
    const domain = isEn && d?.nameEn ? d.nameEn : tag.domain;
    return t('tt.geTag', { group: t(tag.group === 'core' ? 'tt.geCore' : 'tt.geDiverse'), domain });
}

function Planner({ catalog, generalEd }: { catalog: CourseCatalog; generalEd: GeneralEdData | null }) {
    // 志願清單：唯一保存的資料（舊版存的課表就是依加入先後的志願）
    const planKey = `timetable-plan-${catalog.term.id}`;
    const byId = useMemo(() => new Map(catalog.courses.map(c => [c.id, c])), [catalog]);

    const [prefIds, setPrefIds] = useState<string[]>(() =>
        load<string[]>(planKey, []).filter(id => byId.has(id)));
    const [dept, setDept] = useState<string>(() => load('timetable-dept', 'C510'));
    const [year, setYear] = useState('');
    const [day, setDay] = useState('');
    const [query, setQuery] = useState('');
    const [hideConflicts, setHideConflicts] = useState(false);
    const [geDomain, setGeDomain] = useState('');
    const { user } = useAuth();
    const [cohortPick, setCohortPick] = useState<string>(() => load(COHORT_KEY, 'ge-114'));
    const [drag, setDrag] = useState<Drag>(null);
    const [dropAt, setDropAt] = useState<number | null>(null);
    const [hoverId, setHoverId] = useState<string | null>(null);
    const [toast, setToast] = useState<Toast>(null);
    const toastTimer = useRef<number | undefined>(undefined);

    useEffect(() => save(planKey, prefIds), [planKey, prefIds]);
    useEffect(() => save('timetable-dept', dept), [dept]);
    useEffect(() => save(COHORT_KEY, cohortPick), [cohortPick]);

    // 通識架構：登入且有入學學年度時用個人資料，否則用頁面上的選擇（預設 114 學年度（含）以後）
    const ruleSets = useMemo(() => generalEd?.ruleSets ?? [], [generalEd]);
    const profileYear = user?.admissionYear ?? null;
    const ruleSet = profileYear != null
        ? ruleSetForYear(ruleSets, profileYear)
        : ruleSets.find(r => r.key === cohortPick) ?? ruleSets[ruleSets.length - 1];
    const ge = useMemo<GeContext | undefined>(
        () => (generalEd && ruleSet ? { tagOf: makeGeTagger(generalEd, ruleSet, catalog.term.id), limits: ruleSet.perTermLimits } : undefined),
        [generalEd, ruleSet, catalog.term.id]);

    const prefs = useMemo(() => prefIds.map(id => byId.get(id)!).filter(Boolean), [prefIds, byId]);
    const res = useMemo(() => resolvePreferences(prefs, ge), [prefs, ge]);
    const plan = res.accepted;
    const credits = res.credits;
    const entryById = useMemo(() => new Map(res.entries.map(e => [e.course.id, e])), [res]);

    function reasonText(e: PrefEntry, list: Course[] = prefs): string {
        const r = e.reason;
        if (!r) return '';
        switch (r.kind) {
            case 'same': return t('tt.reasonSame', { n: r.by });
            case 'clash': return t('tt.reasonClash', { n: r.by, name: courseName(list[r.by - 1]) });
            case 'core': return t('tt.reasonCore', { max: r.max, ranks: r.by.join(t('tt.listSep')) });
            case 'diverse': return t('tt.reasonDiverse', { max: r.max, credits: r.credits });
        }
    }

    function showToast(message: string, undoIds: string[]) {
        window.clearTimeout(toastTimer.current);
        setToast({ message, undoIds });
        toastTimer.current = window.setTimeout(() => setToast(null), 7000);
    }

    function commit(next: string[], message: string) {
        const before = prefIds;
        setPrefIds(next);
        showToast(message, before);
    }

    /** 按「加入」：接在志願清單最後 */
    function addCourse(course: Course) {
        if (entryById.has(course.id)) return;
        const next = [...prefs, course];
        const last = previewAppend(prefs, course, ge);
        commit(next.map(c => c.id), last.status === 'alt'
            ? t('tt.appendedOut', { n: last.rank, name: courseName(course), reason: reasonText(last, next) })
            : t('tt.appended', { n: last.rank, name: courseName(course) }));
    }

    /** 拖進課表：優先排入，衝到的課往後並落選 */
    function placeCourse(course: Course) {
        if (entryById.get(course.id)?.status === 'in') return;
        const next = insertForPlacement(prefs, course, ge);
        const nowIn = new Set(resolvePreferences(next, ge).accepted.map(c => c.id));
        const lost = plan.filter(c => !nowIn.has(c.id));
        commit(next.map(c => c.id), lost.length
            ? t('tt.placedOut', { name: courseName(course), names: lost.map(c => t('tt.quoted', { name: courseName(c) })).join(t('tt.listSep')) })
            : t('tt.placed', { name: courseName(course) }));
    }

    function removeCourse(course: Course) {
        commit(prefIds.filter(id => id !== course.id), t('tt.removed', { name: courseName(course) }));
    }

    function moveCourse(from: number, to: number) {
        const next = movePreference(prefIds, from, to);
        if (next === prefIds) return;
        commit(next, t('tt.moved', { name: courseName(prefs[from]), n: next.indexOf(prefIds[from]) + 1 }));
    }

    function undo() {
        if (!toast) return;
        setPrefIds(toast.undoIds);
        setToast(null);
    }

    // ---------- 左側課程清單 ----------
    const list = useMemo(() => {
        const q = query.trim().toLowerCase();
        const out: Course[] = [];
        for (const c of catalog.courses) {
            if (geDomain && ge) {
                // 選了通識領域時跨開課單位列出（與學校課程查詢相同）
                const tag = ge.tagOf(c);
                if (!tag || (geDomain === 'unknown' ? tag.group !== 'unknown' : tag.group === 'unknown' || `${tag.group}:${tag.domain}` !== geDomain)) continue;
            } else if (dept && c.deptId !== dept) continue;
            if (year && String(c.year) !== year) continue;
            if (day === 'none' ? c.slots.length > 0 : day && !c.slots.some(s => String(s.day) === day)) continue;
            if (q && !`${c.name} ${c.nameEn} ${c.teacher} ${c.code} ${c.id}`.toLowerCase().includes(q)) continue;
            if (hideConflicts && !entryById.has(c.id) && previewAppend(prefs, c, ge).status === 'alt') continue;
            out.push(c);
        }
        return out.sort((a, b) => a.year - b.year || a.code.localeCompare(b.code));
    }, [catalog, dept, geDomain, year, day, query, hideConflicts, prefs, ge, entryById]);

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
    const preview = drag?.from === 'list' && entryById.get(drag.course.id)?.status !== 'in' ? drag.course : null;
    const replacedIds = useMemo(() => {
        if (!preview) return new Set<string>();
        const nowIn = new Set(resolvePreferences(insertForPlacement(prefs, preview, ge), ge).accepted.map(c => c.id));
        return new Set(plan.filter(c => !nowIn.has(c.id)).map(c => c.id));
    }, [preview, prefs, plan, ge]);

    const usedDays = new Set([...plan, ...(preview ? [preview] : [])].flatMap(c => c.slots.map(s => s.day)));
    const days = [1, 2, 3, 4, 5, ...(usedDays.has(6) ? [6] : []), ...(usedDays.has(0) ? [0] : [])];
    const col = (d: number) => days.indexOf(d) + 2;
    const unscheduled = plan.filter(c => c.slots.length === 0);
    const rankOf = (c: Course) => entryById.get(c.id)?.rank ?? 0;
    const hoverProps = (c: Course) => ({
        onMouseEnter: () => setHoverId(c.id),
        onMouseLeave: () => setHoverId(h => (h === c.id ? null : h)),
    });

    function onGridDrop(e: React.DragEvent) {
        e.preventDefault();
        if (drag?.from === 'list') placeCourse(drag.course);
        setDrag(null);
    }
    function onListDrop(e: React.DragEvent) {
        e.preventDefault();
        if (drag?.from === 'plan') removeCourse(drag.course);
        setDrag(null);
    }
    function onPrefDragOver(e: React.DragEvent<HTMLLIElement>, index: number) {
        if (drag?.from !== 'pref') return;
        e.preventDefault();
        const r = e.currentTarget.getBoundingClientRect();
        setDropAt(e.clientY < r.top + r.height / 2 ? index : index + 1);
    }
    function onPrefDrop(e: React.DragEvent) {
        e.preventDefault();
        if (drag?.from === 'pref' && dropAt !== null) {
            const from = prefIds.indexOf(drag.course.id);
            moveCourse(from, dropAt > from ? dropAt - 1 : dropAt);
        }
        setDrag(null);
        setDropAt(null);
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
                        <select value={dept} onChange={e => setDept(e.target.value)} aria-label={t('tt.deptFilter')} disabled={!!geDomain}>
                            <option value="">{t('tt.allDepts')}</option>
                            {deptGroups.map(([g, ds]) => (
                                <optgroup key={g} label={g}>
                                    {ds.map(d => <option key={d.id} value={d.id}>{deptName(d)}</option>)}
                                </optgroup>
                            ))}
                        </select>
                        <div className="tt-filter-row">
                            <select value={year} onChange={e => setYear(e.target.value)} aria-label={t('tt.yearFilter')}>
                                <option value="">{t('tt.allYears')}</option>
                                {[1, 2, 3, 4, 5, 6, 7].map(y => <option key={y} value={y}>{t('tt.yearN', { n: y })}</option>)}
                            </select>
                            <select value={day} onChange={e => setDay(e.target.value)} aria-label={t('tt.dayFilter')}>
                                <option value="">{t('tt.allDays')}</option>
                                {[1, 2, 3, 4, 5, 6, 0].map(d => <option key={d} value={d}>{dayName(d)}</option>)}
                                <option value="none">{t('tt.noFixedTime')}</option>
                            </select>
                        </div>
                        {ruleSet && (
                            <select value={geDomain} onChange={e => setGeDomain(e.target.value)} aria-label={t('tt.geFilter')}>
                                <option value="">{t('tt.geAll')}</option>
                                {(['core', 'diverse'] as const).map(g => (
                                    <optgroup key={g} label={t(g === 'core' ? 'tt.geCore' : 'tt.geDiverse')}>
                                        {ruleSet.domains.filter(d => d.group === g).map(d => (
                                            <option key={d.name} value={`${g}:${d.name}`}>{geLabel({ group: g, domain: d.name }, ruleSet)}</option>
                                        ))}
                                    </optgroup>
                                ))}
                                <option value="unknown">{t('tt.geTagUnknown')}</option>
                            </select>
                        )}
                        {ruleSet && (profileYear != null
                            ? <p className="tt-cohort-note">{t('tt.cohortAuto', { year: profileYear })}</p>
                            : (
                                <label className="tt-cohort">
                                    <span>{t('tt.cohort')}</span>
                                    <select value={ruleSet.key} onChange={e => setCohortPick(e.target.value)}>
                                        {ruleSets.map(r => <option key={r.key} value={r.key}>{t(r.admissionYearTo != null ? 'tt.cohortOld' : 'tt.cohortNew', { year: r.admissionYearTo ?? r.admissionYearFrom ?? '' })}</option>)}
                                    </select>
                                </label>
                            ))}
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
                            const entry = entryById.get(c.id);
                            const placed = entry?.status === 'in';
                            let note = '';
                            let lose = false;
                            if (entry) {
                                note = placed ? t('tt.inListIn', { n: entry.rank }) : t('tt.inListOut', { n: entry.rank, reason: reasonText(entry) });
                                lose = !placed;
                            } else {
                                const preview = previewAppend(prefs, c, ge);
                                if (preview.status === 'alt') {
                                    note = t('tt.willLose', { reason: reasonText(preview, [...prefs, c]) });
                                    lose = true;
                                }
                            }
                            const geTag = ge?.tagOf(c);
                            return (
                                <li
                                    key={c.id}
                                    className={`tt-card ${placed ? 'tt-card--in' : ''} ${hoverId === c.id ? 'tt-card--hover' : ''}`}
                                    draggable={!placed}
                                    onDragStart={e => {
                                        e.dataTransfer.effectAllowed = 'move';
                                        e.dataTransfer.setData('text/plain', c.id);
                                        setDrag({ course: c, from: 'list' });
                                    }}
                                    onDragEnd={() => setDrag(null)}
                                >
                                    <div className="tt-card-top">
                                        <span className={`tt-badge ${isRequired(c) ? 'tt-badge--req' : ''}`}>{typeLabel(c)}</span>
                                        <strong>{courseName(c)}</strong>
                                        <button
                                            type="button" className="tt-add" disabled={!!entry}
                                            onClick={() => addCourse(c)}
                                            aria-label={t('tt.addAria', { name: courseName(c) })}
                                        >{entry ? t('tt.added') : t('tt.add')}</button>
                                    </div>
                                    <div className="tt-card-meta">
                                        {t('tt.meta', { teacher: c.teacher, credits: c.credits, year: c.year })}{c.group && t('tt.group', { group: c.group })}
                                    </div>
                                    <div className="tt-card-meta">
                                        {timeLabel(c)}{t('tt.dot')}{courseDept(c)}{t('tt.dot')}{c.code}{t('tt.slash')}{c.id}
                                        {c.capacity ? t('tt.seats', { enrolled: c.enrolled ?? 0, capacity: c.capacity }) : ''}
                                    </div>
                                    {geTag && ruleSet && <div className="tt-card-ge"><span className="tt-ge">{geLabel(geTag, ruleSet)}</span></div>}
                                    {note && <div className={lose ? 'tt-card-clash' : 'tt-card-rank'}>{note}</div>}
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
                                className={`tt-block ${isRequired(c) ? 'tt-block--req' : ''} ${replacedIds.has(c.id) ? 'tt-block--replaced' : ''} ${hoverId === c.id ? 'tt-block--hover' : ''}`}
                                style={{ gridColumn: col(s.day), gridRow: `${s.start + 1} / ${s.end + 2}` }}
                                draggable
                                onDragStart={e => {
                                    e.dataTransfer.effectAllowed = 'move';
                                    e.dataTransfer.setData('text/plain', c.id);
                                    setDrag({ course: c, from: 'plan' });
                                }}
                                onDragEnd={() => setDrag(null)}
                                {...hoverProps(c)}
                                title={t('tt.blockTitle', { n: rankOf(c), name: courseName(c), teacher: c.teacher, time: timeLabel(c) })}
                            >
                                <span className="tt-rank">{rankOf(c)}</span>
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
                                <span key={c.id} className={`tt-chip ${hoverId === c.id ? 'tt-chip--hover' : ''}`} {...hoverProps(c)}>
                                    <span className="tt-rank">{rankOf(c)}</span>
                                    {t('tt.chip', { name: courseName(c), credits: c.credits })}
                                    <button type="button" onClick={() => removeCourse(c)} aria-label={t('tt.removeAria', { name: courseName(c) })}>×</button>
                                </span>
                            ))}
                        </div>
                    )}

                    <section className="tt-prefs" aria-labelledby="tt-prefs-title">
                        <div className="tt-prefs-head">
                            <h2 id="tt-prefs-title">{t('tt.prefsTitle')}</h2>
                            <span>{t('tt.prefsSummary', { n: prefs.length, k: plan.length })}</span>
                        </div>
                        <p className="tt-prefs-hint">{prefs.length ? t('tt.prefsHint') : t('tt.prefsEmpty')}</p>
                        <ol onDrop={onPrefDrop} onDragLeave={e => !e.currentTarget.contains(e.relatedTarget as Node) && setDropAt(null)}>
                            {res.entries.map((e, i) => (
                                <PrefRow
                                    key={e.course.id}
                                    entry={e}
                                    reason={reasonText(e)}
                                    geTag={ge && ruleSet ? (tag => (tag ? geLabel(tag, ruleSet) : ''))(ge.tagOf(e.course)) : ''}
                                    capLine={res.capLineBefore === e.rank}
                                    dropBefore={dropAt === i}
                                    dropAfter={dropAt === i + 1 && i === res.entries.length - 1}
                                    hover={hoverId === e.course.id}
                                    first={i === 0}
                                    last={i === res.entries.length - 1}
                                    dragging={drag?.from === 'pref' && drag.course.id === e.course.id}
                                    onDragStart={() => setDrag({ course: e.course, from: 'pref' })}
                                    onDragEnd={() => { setDrag(null); setDropAt(null); }}
                                    onDragOver={ev => onPrefDragOver(ev, i)}
                                    onMove={d => moveCourse(i, i + d)}
                                    onRemove={() => removeCourse(e.course)}
                                    {...hoverProps(e.course)}
                                />
                            ))}
                        </ol>
                    </section>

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

interface PrefRowProps {
    entry: PrefEntry;
    reason: string;
    /** 通識歸屬標籤（不是通識時為空字串） */
    geTag: string;
    capLine: boolean;
    dropBefore: boolean;
    dropAfter: boolean;
    hover: boolean;
    first: boolean;
    last: boolean;
    dragging: boolean;
    onDragStart: () => void;
    onDragEnd: () => void;
    onDragOver: (e: React.DragEvent<HTMLLIElement>) => void;
    onMove: (delta: number) => void;
    onRemove: () => void;
    onMouseEnter: () => void;
    onMouseLeave: () => void;
}

function PrefRow({ entry: e, reason, geTag, capLine, dropBefore, dropAfter, hover, first, last, dragging, onDragStart, onDragEnd, onDragOver, onMove, onRemove, onMouseEnter, onMouseLeave }: PrefRowProps) {
    const c = e.course;
    const name = courseName(c);
    return (
        <>
            {capLine && <li className="tt-capline" aria-hidden="true"><span>{t('tt.capLine', { max: CREDIT_MAX })}</span></li>}
            <li
                className={[
                    'tt-pref', `tt-pref--${e.status}`, e.overCap ? 'tt-pref--over' : '',
                    hover ? 'tt-pref--hover' : '', dragging ? 'tt-pref--dragging' : '',
                    dropBefore ? 'tt-pref--drop-before' : '', dropAfter ? 'tt-pref--drop-after' : '',
                ].join(' ')}
                draggable
                onDragStart={ev => {
                    ev.dataTransfer.effectAllowed = 'move';
                    ev.dataTransfer.setData('text/plain', c.id);
                    onDragStart();
                }}
                onDragEnd={onDragEnd}
                onDragOver={onDragOver}
                onMouseEnter={onMouseEnter}
                onMouseLeave={onMouseLeave}
            >
                <span className="tt-pref-rank">{e.rank}</span>
                <div className="tt-pref-main">
                    <strong>{name}{isRequired(c) && <span className="tt-badge tt-badge--req">{typeLabel(c)}</span>}</strong>
                    <span className="tt-pref-meta">
                        {c.teacher}{t('tt.dot')}{t('tt.credits', { credits: c.credits })}{t('tt.dot')}{timeLabel(c)}
                        {geTag && <span className="tt-ge">{geTag}</span>}
                    </span>
                </div>
                <span className="tt-pref-status">
                    {e.status === 'in'
                        ? <>{t('tt.statusIn')}{e.overCap && <em>{t('tt.overCap', { max: CREDIT_MAX })}</em>}</>
                        : <>{t('tt.statusOut')}<em>{reason}</em></>}
                </span>
                <span className="tt-pref-actions">
                    <button type="button" disabled={first} onClick={() => onMove(-1)} aria-label={t('tt.moveUp', { name })}><Icon d="M4 10l4-4 4 4" /></button>
                    <button type="button" disabled={last} onClick={() => onMove(1)} aria-label={t('tt.moveDown', { name })}><Icon d="M4 6l4 4 4-4" /></button>
                    <button type="button" onClick={onRemove} aria-label={t('tt.removeAria', { name })}><Icon d="M4.5 4.5l7 7M11.5 4.5l-7 7" /></button>
                </span>
            </li>
        </>
    );
}

function Icon({ d }: { d: string }) {
    return (
        <svg viewBox="0 0 16 16" fill="none" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
            <path d={d} />
        </svg>
    );
}
