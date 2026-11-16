import { useState } from 'react';
import { Link } from 'react-router-dom';
import type { RequiredItem } from '../../api/types';
import { fmt } from '../../lib/format';
import StatusBadge from '../../ui/StatusBadge';

function substituteText(v: unknown): string | null {
    if (!v) return null;
    if (typeof v === 'string') return v;
    if (typeof v === 'object') {
        const parts = Object.values(v as Record<string, unknown>).filter((x): x is string | number => typeof x === 'string' || typeof x === 'number');
        return parts.length ? parts.join('，') : null;
    }
    return null;
}

export default function RequiredSection({ items }: { items: RequiredItem[] }) {
    const [onlyOpen, setOnlyOpen] = useState(false);
    const shown = onlyOpen ? items.filter(i => i.state === 'not_done') : items;
    const doneCount = items.filter(i => i.state === 'done').length;

    return (
        <section className="pr-section" aria-labelledby="pr-required">
            <div className="pr-section-head">
                <h2 id="pr-required" className="pr-h2">必修</h2>
                <label className="ui-check pr-toggle">
                    <input type="checkbox" checked={onlyOpen} onChange={e => setOnlyOpen(e.target.checked)} />
                    <span>只看未完成</span>
                </label>
            </div>
            <p className="ui-sub pr-sec-sub">共 <span className="num">{items.length}</span> 門，已完成 <span className="num">{doneCount}</span> 門</p>

            {shown.length === 0 ? (
                <p className="th-empty">目前沒有未完成的必修。</p>
            ) : (
                <table className="ui-table rc-table pr-req">
                    <thead>
                        <tr>
                            <th scope="col">課程</th>
                            <th scope="col" className="ui-right">學分</th>
                            <th scope="col">建議學期</th>
                            <th scope="col">狀態</th>
                            <th scope="col">說明</th>
                        </tr>
                    </thead>
                    <tbody>
                        {shown.map(i => {
                            const sub = substituteText(i.viaSubstitute);
                            return (
                                <tr key={i.code}>
                                    <td className="rc-cell-main">
                                        <span className="rc-name">{i.courseName}</span>
                                        <span className="rc-sub num">{i.code}</span>
                                    </td>
                                    <td className="ui-right num" data-label="學分">{fmt(i.credits)}</td>
                                    <td data-label="建議學期">{i.listedTerm ?? '—'}</td>
                                    <td><StatusBadge state={i.state} /></td>
                                    <td className="pr-req-note">
                                        {i.enrollmentId !== null && i.state === 'done' && (
                                            <Link className="ui-link" to={`/enrollments#e${i.enrollmentId}`}>
                                                {sub ? '查看替代課修課紀錄' : '查看修課紀錄'}{i.term ? `（${i.term}）` : ''}
                                            </Link>
                                        )}
                                        {sub && <span className="pr-req-sub">替代完成：{sub}</span>}
                                        {i.note && <span>{i.note}</span>}
                                    </td>
                                </tr>
                            );
                        })}
                    </tbody>
                </table>
            )}
        </section>
    );
}
