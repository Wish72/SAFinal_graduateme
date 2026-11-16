import { useEffect, useRef, useState, type KeyboardEvent } from 'react';
import { Link } from 'react-router-dom';
import { ApiError } from '../api/client';
import { chatApi } from '../api/resources';
import type { ChatResponse } from '../api/types';
import { IconChat, IconSend, IconX } from '../ui/Icons';
import { CHAT_CLEARED_EVENT, CHAT_KEY } from './chatStore';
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
const EXAMPLES = ['這學期最少要修幾學分？', '抵免學分要怎麼申請？', '一學期最多可以修幾學分？'];

function loadMsgs(): Msg[] {
    try {
        const raw = localStorage.getItem(CHAT_KEY);
        const v = raw ? JSON.parse(raw) : [];
        return Array.isArray(v) ? v : [];
    } catch {
        return [];
    }
}

export default function ChatWidget() {
    const [open, setOpen] = useState(false);
    const [msgs, setMsgs] = useState<Msg[]>(loadMsgs);
    const [text, setText] = useState('');
    const [busy, setBusy] = useState(false);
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

    useEffect(() => {
        const onCleared = () => setMsgs([]);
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

    async function send(raw: string) {
        const q = raw.trim();
        if (!q || busy) return;
        if (q.length > MAX_LEN) return;
        setText('');
        setBusy(true);
        setMsgs(m => [...m, { id: ++seq.current, role: 'user', text: q }]);
        try {
            const resp = await chatApi.ask(q);
            setMsgs(m => [...m, { id: ++seq.current, role: 'bot', text: resp.answer, resp }]);
        } catch (e) {
            const message = e instanceof ApiError
                ? (e.status === 429 ? '發問太頻繁，請稍後再試' : e.message)
                : '送出失敗，請稍後再試';
            setMsgs(m => [...m, { id: ++seq.current, role: 'bot', text: message, error: true }]);
        } finally {
            setBusy(false);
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
                    className="ch-panel" role="dialog" aria-label="課業諮詢"
                    onKeyDown={e => e.key === 'Escape' && close()}
                >
                    <header className="ch-head">
                        <h2>課業諮詢</h2>
                        <div className="ch-head-actions">
                            {msgs.length > 0 && (
                                <button type="button" className="ch-clear" onClick={() => setMsgs([])}>清除對話</button>
                            )}
                            <button type="button" className="ui-iconbtn" aria-label="關閉課業諮詢" onClick={close}>
                                <IconX />
                            </button>
                        </div>
                    </header>

                    <div className="ch-log" ref={logRef} role="log" aria-live="polite" aria-relevant="additions">
                        {msgs.length === 0 && !busy && (
                            <div className="ch-intro">
                                <p>問學分、選課、抵免、學籍的規定，我會根據學則、選課實施辦法與抵免學分辦法的條文回答，並附上出處。</p>
                                <ul className="ch-examples">
                                    {EXAMPLES.map(q => (
                                        <li key={q}>
                                            <button type="button" onClick={() => void send(q)}>{q}</button>
                                        </li>
                                    ))}
                                </ul>
                            </div>
                        )}
                        {msgs.map(m => <Bubble key={m.id} m={m} onNavigate={close} />)}
                        {busy && <div className="ch-msg ch-msg--bot ch-wait">查詢條文中…</div>}
                    </div>

                    <form
                        className="ch-form"
                        onSubmit={e => {
                            e.preventDefault();
                            void send(text);
                        }}
                    >
                        <label className="ch-sr" htmlFor="ch-input">輸入問題</label>
                        <textarea
                            id="ch-input" ref={inputRef} className="ui-textarea ch-input" rows={2}
                            maxLength={MAX_LEN} value={text} placeholder="輸入問題，Enter 送出、Shift+Enter 換行"
                            onChange={e => setText(e.target.value)} onKeyDown={onKeyDown}
                        />
                        <div className="ch-form-foot">
                            <span className="ch-count num">{text.length} / {MAX_LEN}</span>
                            <button type="submit" className="ui-btn ui-btn--primary ui-btn--sm" disabled={busy || !text.trim()} aria-busy={busy}>
                                {busy ? <span className="ui-spinner" aria-hidden="true" /> : <IconSend width={16} height={16} />}
                                送出問題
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
                課業諮詢
            </button>
        </div>
    );
}

function Bubble({ m, onNavigate }: { m: Msg; onNavigate: () => void }) {
    if (m.role === 'user') return <div className="ch-msg ch-msg--user">{m.text}</div>;
    const r = m.resp;
    return (
        <div className={`ch-msg ch-msg--bot ${m.error ? 'ch-msg--err' : ''}`}>
            <p className="ch-text">{m.text}</p>
            {r?.kind === 'redirect' && (
                <Link to={r.redirectTo || '/progress'} className="ui-btn ui-btn--secondary ui-btn--sm ch-go" onClick={onNavigate}>
                    前往學分進度
                </Link>
            )}
            {r && r.citations.length > 0 && (
                <div className="ch-cites">
                    <div className="ch-cites-title">出處</div>
                    {r.citations.map(c => (
                        <details key={c.articleId} className="ch-cite">
                            <summary>{c.cite}</summary>
                            <p>{c.excerpt}</p>
                        </details>
                    ))}
                </div>
            )}
            {r && (
                <p className="ch-disclaimer">
                    {r.disclaimer}
                    {r.regulations.length > 0 && (
                        <>
                            <br />
                            法規修正日期：{r.regulations.map(g => `${g.name} ${g.amended}`).join('、')}
                        </>
                    )}
                </p>
            )}
        </div>
    );
}
