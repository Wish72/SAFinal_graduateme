import { useId, useMemo, useState, type KeyboardEvent } from 'react';
import type { CurriculumCourse } from '../api/types';
import { fmt } from '../lib/format';
import type { ControlProps } from '../ui/Field';

const LIMIT = 80;

function groupLabel(c: CurriculumCourse): string {
    if (c.category === null) return '先前自填過的課';
    const base = c.categoryName ?? c.category;
    return c.domain ? `${base}・${c.domain}` : base;
}

/** 可搜尋的課程選擇器（依類別／領域分組） */
export default function CoursePicker({ courses, value, onChange, control }: {
    courses: CurriculumCourse[];
    value: number | null;
    onChange: (id: number | null) => void;
    control: ControlProps;
}) {
    const [q, setQ] = useState('');
    const [active, setActive] = useState(0);
    const listId = useId();
    const picked = courses.find(c => c.courseId === value) ?? null;

    const filtered = useMemo(() => {
        const t = q.trim().toLowerCase();
        const list = t ? courses.filter(c => c.name.toLowerCase().includes(t) || (c.domain ?? '').toLowerCase().includes(t)) : courses;
        const groups = new Map<string, CurriculumCourse[]>();
        for (const c of list) groups.set(groupLabel(c), [...(groups.get(groupLabel(c)) ?? []), c]);
        return [...groups.values()].flat().slice(0, LIMIT);
    }, [courses, q]);
    const overflow = !q.trim() ? courses.length > LIMIT : false;

    if (picked) {
        return (
            <div className="cp-picked" id={control.id} tabIndex={-1}>
                <span>
                    <strong>{picked.name}</strong>
                    <span className="num">&emsp;{fmt(picked.credits)} 學分</span>
                </span>
                <button type="button" className="ui-btn ui-btn--ghost ui-btn--sm" onClick={() => onChange(null)}>變更課程</button>
            </div>
        );
    }

    function onKeyDown(e: KeyboardEvent<HTMLInputElement>) {
        if (e.key === 'ArrowDown') {
            e.preventDefault();
            setActive(i => Math.min(filtered.length - 1, i + 1));
        } else if (e.key === 'ArrowUp') {
            e.preventDefault();
            setActive(i => Math.max(0, i - 1));
        } else if (e.key === 'Enter' && filtered[active]) {
            e.preventDefault();
            onChange(filtered[active].courseId);
        }
    }

    return (
        <div className="cp">
            <input
                {...control} className="ui-input" type="search" placeholder="輸入課名搜尋" autoComplete="off"
                role="combobox" aria-expanded="true" aria-controls={listId} aria-autocomplete="list"
                aria-activedescendant={filtered[active] ? `${listId}-${filtered[active].courseId}` : undefined}
                value={q} onChange={e => { setQ(e.target.value); setActive(0); }} onKeyDown={onKeyDown}
            />
            <div className="cp-list" role="listbox" id={listId} aria-label="課程清單">
                {filtered.length === 0 && <p className="cp-none">沒有符合的課。若是通識或他系課，請切換成「不在清單內」。</p>}
                {filtered.map((c, i) => {
                    const g = groupLabel(c);
                    const head = i === 0 || g !== groupLabel(filtered[i - 1]);
                    return (
                        <div key={c.courseId} role="presentation">
                            {head && <div className="cp-group" role="presentation">{g}</div>}
                            <div
                                id={`${listId}-${c.courseId}`} role="option" aria-selected={i === active}
                                className="cp-opt" data-active={i === active} tabIndex={-1}
                                onMouseDown={e => e.preventDefault()}
                                onClick={() => onChange(c.courseId)}
                            >
                                <span>{c.name}{c.required ? '（必修）' : ''}</span>
                                <span className="num">{fmt(c.credits)}</span>
                            </div>
                        </div>
                    );
                })}
            </div>
            {overflow && <p className="ui-hint">只顯示前 {LIMIT} 門，輸入課名可縮小範圍。</p>}
        </div>
    );
}
