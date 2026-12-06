import { displayName, t, type MsgKey } from '../i18n';
import { useEffect, useRef, useState, type KeyboardEvent, type ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { ApiError } from '../api/client';
import { chatApi, metaApi } from '../api/resources';
import type { Citation, ChatResponse, ChatSourceType, ChatStage, DepartmentMeta } from '../api/types';
import { useAuth } from '../auth/authContext';
import { IconChat, IconSend, IconX } from '../ui/Icons';
import { CHAT_CLEARED_EVENT, CHAT_KEY, CHAT_SCOPE_KEY } from './chatStore';
import './chat.css';

interface Msg {
    id: number;
    role: 'user' | 'bot';
    text: string;
    resp?: ChatResponse;
    error?: boolean;
}

const MAX_LEN = 300;
const MAX_STORED = 40;
const MAX_HISTORY = 6;
const EXAMPLES = [t('chat.ex1'), t('chat.ex2'), t('chat.ex3')];

function loadMsgs(): Msg[] {
    try {
        const raw = localStorage.getItem(CHAT_KEY);
        const v = raw ? JSON.parse(raw) : [];
        return Array.isArray(v) ? v : [];
    } catch {
        return [];
    }
}

interface Scope {
    department: string;
    year: string;
}
const EMPTY_SCOPE: Scope = { department: '', year: '' };

/** 沒存過（null）才會用登入者資料預填；存過空範圍代表使用者清除過 */
function loadScope(): Scope | null {
    try {
        const raw = localStorage.getItem(CHAT_SCOPE_KEY);
        if (!raw) return null;
        const v = JSON.parse(raw) as Partial<Scope>;
        return { department: typeof v.department === 'string' ? v.department : '', year: typeof v.year === 'string' ? v.year : '' };
    } catch {
        return null;
    }
}
function saveScope(sc: Scope) {
    try {
        localStorage.setItem(CHAT_SCOPE_KEY, JSON.stringify(sc));
    } catch {
        /* 寫不進去就只留在記憶體 */
    }
}

export default function ChatWidget() {
    const [open, setOpen] = useState(false);
    const [msgs, setMsgs] = useState<Msg[]>(loadMsgs);
    const [text, setText] = useState('');
    const [busy, setBusy] = useState(false);
    const [stage, setStage] = useState<ChatStage | null>(null);
    const [scope, setScopeState] = useState<Scope>(() => loadScope() ?? EMPTY_SCOPE);
    const [prefilled, setPrefilled] = useState(() => loadScope() !== null);
    const [depts, setDepts] = useState<DepartmentMeta[]>([]);
    const { user } = useAuth();
    // 登入者預填一次（只在從沒存過範圍時）；在 render 期間調整 state，不用 effect
    if (!prefilled && user) {
        setPrefilled(true);
        const next = { department: user.department ?? '', year: user.admissionYear ? String(user.admissionYear) : '' };
        if (next.department || next.year) {
            setScopeState(next);
            saveScope(next);
        }
    }
    // 年度選項依所選系所的年度清單；系所清單載入後，已選年度不在清單內就清除（含 localStorage 的舊值與切換系所）
    const years = yearOptions(depts, scope.department);
    if (depts.length > 0 && scope.year && !years.includes(scope.year)) {
        const next = { ...scope, year: '' };
        setScopeState(next);
        saveScope(next);
    }
    const logRef = useRef<HTMLDivElement>(null);
    const inputRef = useRef<HTMLTextAreaElement>(null);
    const launcherRef = useRef<HTMLButtonElement>(null);
    const seq = useRef(Math.max(0, ...loadMsgs().map(m => m.id)));

    useEffect(() => {
        try {
            localStorage.setItem(CHAT_KEY, JSON.stringify(msgs.slice(-MAX_STORED)));
        } catch {
            /* 寫不進去就只留在記憶體 */
        }
    }, [msgs]);

    function setScope(next: Scope) {
        setScopeState(next);
        saveScope(next);
    }

    // 系所選項：開啟聊天框時才取一次
    useEffect(() => {
        if (!open || depts.length > 0) return;
        let alive = true;
        metaApi.departments().then(d => alive && setDepts(d), () => { /* 選單維持空的，仍可發問 */ });
        return () => { alive = false; };
    }, [open, depts.length]);

    useEffect(() => {
        const onCleared = () => {
            setMsgs([]);
            setScopeState(EMPTY_SCOPE);
            setPrefilled(true);
        };
        window.addEventListener(CHAT_CLEARED_EVENT, onCleared);
        return () => window.removeEventListener(CHAT_CLEARED_EVENT, onCleared);
    }, []);

    useEffect(() => {
        if (open) {
            inputRef.current?.focus();
            const el = logRef.current;
            if (el) el.scrollTop = el.scrollHeight;
        }
    }, [open, msgs, busy]);

    /** 反問選項是系所或年度時，同步帶入下拉選單，回傳本次請求要用的範圍 */
    function applyOption(opt: string, base: Scope): Scope {
        const ym = /^(\d{3})\s*學年度入學/.exec(opt) ?? /^(\d{3})$/.exec(opt);
        if (ym) return { ...base, year: ym[1] };
        const d = depts.find(x => x.department === opt || x.nameEn === opt);
        return d ? { ...base, department: d.department } : base;
    }

    async function send(raw: string, fromOption = false) {
        const q = raw.trim();
        if (!q || busy) return;
        if (q.length > MAX_LEN) return;
        const sc = fromOption ? applyOption(q, scope) : scope;
        if (sc !== scope) setScope(sc);
        const history = msgs
            .filter(m => !m.error && m.text.trim())
            .slice(-MAX_HISTORY)
            .map(m => ({ role: m.role === 'user' ? 'user' as const : 'assistant' as const, text: m.text.slice(0, MAX_LEN) }));
        setText('');
        setBusy(true);
        setStage(null);
        setMsgs(m => [...m, { id: ++seq.current, role: 'user', text: q }]);
        try {
            const resp = await chatApi.ask({
                question: q,
                department: sc.department || undefined,
                admissionYear: sc.year ? Number(sc.year) : undefined,
                history,
            }, setStage);
            setMsgs(m => [...m, { id: ++seq.current, role: 'bot', text: resp.answer, resp }]);
        } catch (e) {
            const message = e instanceof ApiError
                ? (e.status === 429 ? t('api.429') : e.message)
                : t('chat.sendFailed');
            setMsgs(m => [...m, { id: ++seq.current, role: 'bot', text: message, error: true }]);
        } finally {
            setBusy(false);
            setStage(null);
        }
    }

    function onKeyDown(e: KeyboardEvent<HTMLTextAreaElement>) {
        if (e.key === 'Enter' && !e.shiftKey && !e.nativeEvent.isComposing) {
            e.preventDefault();
            void send(text);
        }
    }

    function close() {
        setOpen(false);
        launcherRef.current?.focus();
    }

    return (
        <div className="ch">
            {open && (
                <section
                    className="ch-panel" role="dialog" aria-label={t('chat.title')}
                    onKeyDown={e => e.key === 'Escape' && close()}
                >
                    <header className="ch-head">
                        <h2>{t('chat.title')}</h2>
                        <div className="ch-head-actions">
                            {msgs.length > 0 && (
                                <button type="button" className="ch-clear" onClick={() => setMsgs([])}>{t('chat.clear')}</button>
                            )}
                            <button type="button" className="ui-iconbtn" aria-label={t('chat.closeAria')} onClick={close}>
                                <IconX />
                            </button>
                        </div>
                    </header>

                    <div className="ch-log" ref={logRef} role="log" aria-live="polite" aria-relevant="additions">
                        {msgs.length === 0 && !busy && (
                            <div className="ch-intro">
                                <p>{t('chat.intro')}</p>
                                <ul className="ch-examples">
                                    {EXAMPLES.map(q => (
                                        <li key={q}>
                                            <button type="button" onClick={() => void send(q)}>{q}</button>
                                        </li>
                                    ))}
                                </ul>
                            </div>
                        )}
                        {msgs.map((m, i) => (
                            <Bubble
                                key={m.id} m={m} onNavigate={close}
                                depts={depts} live={i === msgs.length - 1 && !busy}
                                onPick={opt => void send(opt, true)}
                            />
                        ))}
                        {busy && (
                            <div className="ch-msg ch-msg--bot ch-wait">
                                <span className="ui-spinner" aria-hidden="true" />
                                {stage ? t(`chat.stage.${stage}` as MsgKey) : t('chat.waiting')}
                            </div>
                        )}
                    </div>

                    <form
                        className="ch-form"
                        onSubmit={e => {
                            e.preventDefault();
                            void send(text);
                        }}
                    >
                        <div className="ch-scope" role="group" aria-label={t('chat.scope')}>
                            <label className="ch-sr" htmlFor="ch-dept">{t('chat.dept')}</label>
                            <select
                                id="ch-dept" className="ui-select ch-sel" value={scope.department}
                                onChange={e => setScope({ ...scope, department: e.target.value })}
                            >
                                <option value="">{t('chat.deptAny')}</option>
                                {scope.department && !depts.some(d => d.department === scope.department) && (
                                    <option value={scope.department}>{scope.department}</option>
                                )}
                                {depts.map(d => (
                                    <option key={d.department} value={d.department}>{displayName({ name: d.department, nameEn: d.nameEn })}</option>
                                ))}
                            </select>
                            <label className="ch-sr" htmlFor="ch-year">{t('chat.year')}</label>
                            <select
                                id="ch-year" className="ui-select ch-sel ch-sel--year" value={scope.year}
                                onChange={e => setScope({ ...scope, year: e.target.value })}
                            >
                                <option value="">{t('chat.yearAny')}</option>
                                {years.map(y => <option key={y} value={y}>{t('chat.yearOpt', { y })}</option>)}
                            </select>
                            {(scope.department || scope.year) && (
                                <button type="button" className="ch-clear" onClick={() => setScope(EMPTY_SCOPE)}>{t('chat.scopeClear')}</button>
                            )}
                        </div>
                        <label className="ch-sr" htmlFor="ch-input">{t('chat.inputLabel')}</label>
                        <textarea
                            id="ch-input" ref={inputRef} className="ui-textarea ch-input" rows={2}
                            maxLength={MAX_LEN} value={text} placeholder={t('chat.placeholder')}
                            onChange={e => setText(e.target.value)} onKeyDown={onKeyDown}
                        />
                        <div className="ch-form-foot">
                            <span className="ch-count num">{text.length} / {MAX_LEN}</span>
                            <button type="submit" className="ui-btn ui-btn--primary ui-btn--sm" disabled={busy || !text.trim()} aria-busy={busy}>
                                {busy ? <span className="ui-spinner" aria-hidden="true" /> : <IconSend width={16} height={16} />}
                                {t('chat.send')}
                            </button>
                        </div>
                    </form>
                </section>
            )}

            <button
                ref={launcherRef} type="button" className="ch-launch" aria-expanded={open}
                onClick={() => (open ? close() : setOpen(true))}
            >
                <IconChat />
                {t('chat.title')}
            </button>
        </div>
    );
}

/** 年度選項：選了系所就用該系的年度清單，沒選就是所有系所年度的聯集（由小到大） */
function yearOptions(depts: DepartmentMeta[], department: string): string[] {
    const list = department
        ? depts.find(d => d.department === department)?.admissionYears ?? []
        : depts.flatMap(d => d.admissionYears ?? []);
    return [...new Set(list)].sort((a, b) => a - b).map(String);
}

const TYPE_KEYS: Record<ChatSourceType, MsgKey> = {
    regulation: 'chat.type.regulation',
    curriculum: 'chat.type.curriculum',
    common: 'chat.type.common',
};
const typeLabel = (type: ChatSourceType | undefined) => (type && TYPE_KEYS[type] ? t(TYPE_KEYS[type]) : null);

/** 只放行 http(s) 連結，避免資料中出現其他協定 */
const safeUrl = (u: string | null | undefined) => (u && /^https?:\/\//i.test(u) ? u : null);

const citeDomId = (msgId: number, idx: number) => `ch-cite-${msgId}-${idx}`;

/** 點出處標記：展開並捲到對應出處，短暫標亮（動態減少時不做捲動動畫） */
function jumpToCite(msgId: number, idx: number) {
    const el = document.getElementById(citeDomId(msgId, idx)) as HTMLDetailsElement | null;
    if (!el) return;
    el.open = true;
    const reduce = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    el.scrollIntoView({ block: 'nearest', behavior: reduce ? 'auto' : 'smooth' });
    el.classList.remove('ch-cite--hit');
    void el.offsetWidth; // 重新觸發標亮動畫
    el.classList.add('ch-cite--hit');
    window.setTimeout(() => el.classList.remove('ch-cite--hit'), 1800);
}

/** 把正文中的 [n]（1..citations.length）切成上標按鈕；範圍外的保持原文字 */
function renderCited(text: string, citations: Citation[], msgId: number): ReactNode[] {
    return text.split(/(\[\d+\])/).map((part, i) => {
        const mt = /^\[(\d+)\]$/.exec(part);
        const n = mt ? Number(mt[1]) : 0;
        if (n < 1 || n > citations.length) return part;
        return (
            <sup key={i} className="ch-ref">
                <button
                    type="button" className="ch-ref-btn"
                    aria-label={t('chat.refAria', { n, name: citations[n - 1].cite })}
                    onClick={() => jumpToCite(msgId, n - 1)}
                >
                    {n}
                </button>
            </sup>
        );
    });
}

interface BubbleProps {
    m: Msg;
    onNavigate: () => void;
    onPick: (opt: string) => void;
    depts: DepartmentMeta[];
    live: boolean;
}

function Bubble({ m, onNavigate, onPick, depts, live }: BubbleProps) {
    if (m.role === 'user') return <div className="ch-msg ch-msg--user">{m.text}</div>;
    const r = m.resp;
    const citations = r?.citations ?? [];
    const sources = r?.sources ?? [];
    const showMode = r && (r.kind === 'answer' || r.kind === 'not_found');
    const optLabel = (o: string) => {
        const d = depts.find(x => x.department === o);
        return d ? displayName({ name: d.department, nameEn: d.nameEn }) : o;
    };
    return (
        <div className={`ch-msg ch-msg--bot ${m.error ? 'ch-msg--err' : ''}`}>
            {r?.kind === 'guide' && <span className="ch-tag ch-tag--guide">{r.mode === 'llm' ? t('chat.mode.llm') : t('chat.mode.extract')}</span>}
            <p className="ch-text">
                {r?.kind === 'answer' && r.mode === 'llm' && citations.length > 0
                    ? renderCited(m.text, citations, m.id)
                    : m.text}
            </p>
            {r?.kind === 'redirect' && (
                <Link to={r.redirectTo || '/progress'} className="ui-btn ui-btn--secondary ui-btn--sm ch-go" onClick={onNavigate}>
                    {t('common.goProgress')}
                </Link>
            )}
            {r?.clarify && r.clarify.options.length > 0 && (
                <div className="ch-options" role="group" aria-label={t('chat.clarifyPick')}>
                    {r.clarify.options.map(o => (
                        <button key={o} type="button" className="ch-opt" disabled={!live} onClick={() => onPick(o)}>
                            {optLabel(o)}
                        </button>
                    ))}
                </div>
            )}
            {showMode && (
                <p className="ch-meta">
                    <span className="ch-tag">{r.mode === 'llm' ? t('chat.mode.llm') : t('chat.mode.extract')}</span>
                    {r.mode === 'extract' && r.kind === 'answer' && r.fallbackReason && (
                        <span className="ch-reason">{t(`chat.fb.${r.fallbackReason}` as MsgKey)}</span>
                    )}
                </p>
            )}
            {citations.length > 0 && (
                <div className="ch-cites">
                    <div className="ch-cites-title">{t('chat.cites')}</div>
                    {citations.map(c => {
                        const url = safeUrl(c.sourceUrl);
                        const label = typeLabel(c.sourceType);
                        return (
                            <details key={c.articleId} id={citeDomId(m.id, citations.indexOf(c))} className="ch-cite">
                                <summary>
                                    {label && <span className="ch-tag">{label}</span>}
                                    <span className="ch-cite-name">{c.cite}</span>
                                </summary>
                                <p>{c.excerpt}</p>
                                {url && (
                                    <a className="ch-pdf" href={url} target="_blank" rel="noopener noreferrer">{t('chat.pdf')}</a>
                                )}
                            </details>
                        );
                    })}
                </div>
            )}
            {r && (
                <div className="ch-disclaimer">
                    <p>{r.disclaimer}</p>
                    {sources.length > 0 && (
                        <details className="ch-srcs">
                            <summary>{t('chat.sources')}</summary>
                            <ul>
                                {sources.map(g => (
                                    <li key={`${g.type}-${g.name}`}>
                                        {typeLabel(g.type) && <span className="ch-srctype">{typeLabel(g.type)}</span>}
                                        {g.name}{g.date ? ` ${g.date}` : ''}
                                    </li>
                                ))}
                            </ul>
                        </details>
                    )}
                </div>
            )}
        </div>
    );
}
