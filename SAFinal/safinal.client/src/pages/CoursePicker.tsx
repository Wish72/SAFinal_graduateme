import { courseLabel, t } from '../i18n';
import { useId, useMemo, useState, type KeyboardEvent } from 'react';
import type { CurriculumCourse } from '../api/types';
import { fmt } from '../lib/format';
import type { ControlProps } from '../ui/Field';

const LIMIT = 80;

function groupLabel(c: CurriculumCourse): string {
    // 加修科目：分組標題由後端給（例如「輔系：資訊工程學系」），其下以小節（必修、選修群組）區分
    if (c.addOn && c.addOnGroup) return c.domain ? `${c.addOnGroup}・${c.domain}` : c.addOnGroup;
    if (c.category === null) return t('picker.selfEntered');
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
        const kw = q.trim().toLowerCase();
        const list = kw
            ? courses.filter(c => c.name.toLowerCase().includes(kw) || (c.nameEn ?? '').toLowerCase().includes(kw) || (c.domain ?? '').toLowerCase().includes(kw))
            : courses;
        const grouped = (items: CurriculumCourse[]) => {
            const groups = new Map<string, CurriculumCourse[]>();
            for (const c of items) groups.set(groupLabel(c), [...(groups.get(groupLabel(c)) ?? []), c]);
            return [...groups.values()].flat();
        };
        // 加修科目數量有限且要讓人一眼找到：只截斷本系課程，加修分組永遠完整列在後面
        return [...grouped(list.filter(c => !c.addOn)).slice(0, LIMIT), ...grouped(list.filter(c => c.addOn))];
    }, [courses, q]);
    const overflow = !q.trim() ? courses.filter(c => !c.addOn).length > LIMIT : false;

    if (picked) {
        return (
            <div className="cp-picked" id={control.id} tabIndex={-1}>
                <span>
                    <strong>{courseLabel(picked.name, picked.nameEn)}</strong>
                    {picked.addOn && <>&ensp;<span className="cp-tag">{t(picked.addOn === 'double_major' ? 'picker.addOnDouble' : 'picker.addOnMinor')}</span></>}
                    <span className="num">&emsp;{t('common.credits', { n: fmt(picked.credits) })}</span>
                </span>
                <button type="button" className="ui-btn ui-btn--ghost ui-btn--sm" onClick={() => onChange(null)}>{t('picker.change')}</button>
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
                {...control} className="ui-input" type="search" placeholder={t('picker.search')} autoComplete="off"
                role="combobox" aria-expanded="true" aria-controls={listId} aria-autocomplete="list"
                aria-activedescendant={filtered[active] ? `${listId}-${active}` : undefined}
                value={q} onChange={e => { setQ(e.target.value); setActive(0); }} onKeyDown={onKeyDown}
            />
            <div className="cp-list" role="listbox" id={listId} aria-label={t('picker.list')}>
                {filtered.length === 0 && <p className="cp-none">{t('picker.none')}</p>}
                {filtered.map((c, i) => {
                    const g = groupLabel(c);
                    const head = i === 0 || g !== groupLabel(filtered[i - 1]);
                    return (
                        <div key={`${g}-${c.courseId}-${i}`} role="presentation">
                            {head && <div className="cp-group" role="presentation">{g}</div>}
                            <div
                                id={`${listId}-${i}`} role="option" aria-selected={i === active}
                                className="cp-opt" data-active={i === active} tabIndex={-1}
                                onMouseDown={e => e.preventDefault()}
                                onClick={() => onChange(c.courseId)}
                            >
                                <span>
                                    {courseLabel(c.name, c.nameEn)}{c.required ? t('picker.required') : ''}
                                </span>
                                <span className="num">{fmt(c.credits)}</span>
                            </div>
                        </div>
                    );
                })}
            </div>
            {overflow && <p className="ui-hint">{t('picker.overflow', { n: LIMIT })}</p>}
        </div>
    );
}
