import { useState } from 'react';
import { commonApi } from '../../api/resources';
import type { CommonStatus, GeGroup } from '../../api/types';
import { t } from '../../i18n';
import { COMMON_STATUS_LABEL, fmt } from '../../lib/format';
import { errText, thresholdOf, type SectionProps } from './helpers';
import { SectionFrame, Segmented } from './shared';

type Value = 'none' | CommonStatus;

const OPTIONS: { value: Value; label: string; tone: 'none' | 'done' }[] = [
    { value: 'none', label: t('cm.seg.none'), tone: 'none' },
    { value: 'Passed', label: COMMON_STATUS_LABEL.Passed, tone: 'done' },
    { value: 'Waived', label: COMMON_STATUS_LABEL.Waived, tone: 'done' },
];

interface Row {
    key: string;
    name: string;
    meta?: string;
    status: CommonStatus | null;
}

/** 勾選式項目的列表：每列一組三段選項，點了就存 */
function Rows({ rows, onError, reload }: { rows: Row[]; onError: (m: string) => void; reload: () => Promise<void> }) {
    const [optimistic, setOptimistic] = useState<Record<string, Value>>({});

    async function set(key: string, v: Value) {
        onError('');
        setOptimistic(o => ({ ...o, [key]: v }));
        try {
            if (v === 'none') await commonApi.clearItem(key);
            else await commonApi.putItem(key, { status: v });
            await reload();
        } catch (e) {
            onError(errText(e));
        } finally {
            setOptimistic(o => {
                const rest = { ...o };
                delete rest[key];
                return rest;
            });
        }
    }

    return (
        <ul className="cm-rows">
            {rows.map(r => {
                const value: Value = optimistic[r.key] ?? r.status ?? 'none';
                return (
                    <li key={r.key} className="cm-row">
                        <span className="cm-row-name">
                            {r.name}
                            {r.meta && <span className="cm-row-meta num">{r.meta}</span>}
                        </span>
                        <Segmented
                            legend={t('cm.seg.legend', { name: r.name })}
                            value={value}
                            options={OPTIONS}
                            disabled={r.key in optimistic}
                            onChange={v => void set(r.key, v as Value)}
                        />
                    </li>
                );
            })}
        </ul>
    );
}

/** 通識英文：三門課各 2 學分 */
export function EnglishSection({ reload, group }: Pick<SectionProps, 'reload'> & { group: GeGroup }) {
    const [error, setError] = useState('');
    const rows: Row[] = group.courses.map(c => ({
        key: c.key, name: c.name, meta: t('cm.credits', { n: fmt(c.credits) }), status: c.status,
    }));
    return (
        <SectionFrame
            id="cm-english" title={t('cm.sec.english')}
            progress={t('cm.progCredits', { a: fmt(group.confirmed), b: fmt(group.required) })}
            state={group.state} notes={group.notes}
        >
            <Rows rows={rows} onError={setError} reload={reload} />
            {error && <p className="ui-formerror" role="alert">{error}</p>}
        </SectionFrame>
    );
}

/** 體育：四個學期 */
export function PhysicalEdSection({ data, reload }: SectionProps) {
    const [error, setError] = useState('');
    const byKey = new Map(data.items.map(i => [i.key, i.status]));
    const rows: Row[] = data.physicalEd.semesters.map(s => ({ key: s.key, name: s.name, status: byKey.get(s.key) ?? null }));
    const done = rows.filter(r => r.status === 'Passed' || r.status === 'Waived').length;
    const th = thresholdOf(data, 'physical_ed');
    return (
        <SectionFrame
            id="cm-pe" title={t('cm.sec.pe')}
            progress={t('cm.progSemesters', { a: done, b: data.physicalEd.required })}
            state={th?.state ?? 'not_done'}
        >
            <Rows rows={rows} onError={setError} reload={reload} />
            {error && <p className="ui-formerror" role="alert">{error}</p>}
            <p className="cm-result-line" style={{ marginTop: 'var(--s-3)' }}>
                <span className="cm-key">{t('cm.pe.basis')}</span>{data.physicalEd.basis}
            </p>
            {th?.detail && <p className="cm-result-line"><span className="cm-key">{t('cm.result')}</span>{th.detail}</p>}
        </SectionFrame>
    );
}
