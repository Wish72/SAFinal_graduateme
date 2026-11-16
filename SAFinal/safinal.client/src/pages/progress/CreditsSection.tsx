import { Link } from 'react-router-dom';
import type { CreditCategory, CreditItem, Progress } from '../../api/types';
import { fmt } from '../../lib/format';
import { IconChevron } from '../../ui/Icons';
import { ProgressBar, ProgressRing } from '../../ui/Progress';
import StatusBadge from '../../ui/StatusBadge';

type Credits = NonNullable<Progress['credits']>;

function Items({ title, items, showReason }: { title: string; items: CreditItem[]; showReason?: boolean }) {
    if (items.length === 0) return null;
    return (
        <div className="pr-items">
            <h4>{title}</h4>
            <ul>
                {items.map(i => (
                    <li key={`${i.enrollmentId}-${i.term}`}>
                        <Link className="ui-link" to={`/enrollments#e${i.enrollmentId}`}>{i.courseName}</Link>
                        <span className="pr-items-meta num">{i.term}・{fmt(i.credits)} 學分</span>
                        {showReason && i.reason && <span className="pr-items-reason">{i.reason}</span>}
                    </li>
                ))}
            </ul>
        </div>
    );
}

function Category({ c }: { c: CreditCategory }) {
    const missingRule = c.state === 'rule_missing';
    const ratio = c.required ? c.confirmed / c.required : 0;
    return (
        <details className="pr-cat">
            <summary>
                <div className="pr-cat-head">
                    <span className="pr-cat-name">{c.name}</span>
                    <StatusBadge state={c.state} />
                    <IconChevron className="pr-cat-chev" width={18} height={18} />
                </div>
                {!missingRule && c.required !== null && (
                    <ProgressBar value={ratio} label={`${c.name}：已確認 ${fmt(c.confirmed)} 學分，要求 ${fmt(c.required)} 學分`} />
                )}
                <dl className="pr-stats">
                    {!missingRule && (
                        <div><dt>要求</dt><dd className="num">{fmt(c.required)}</dd></div>
                    )}
                    <div><dt>已確認</dt><dd className="num">{fmt(c.confirmed)}</dd></div>
                    {!missingRule && (
                        <div><dt>尚缺</dt><dd className="num">{fmt(c.missing)}</dd></div>
                    )}
                    <div><dt>待確認</dt><dd className="num">{fmt(c.pending)}</dd></div>
                </dl>
                {missingRule && <p className="pr-cat-note">規則未取得：還沒有這個類別的學分要求，無法判定。</p>}
                {c.inProgress > 0 && <p className="pr-cat-note">修習中 <span className="num">{fmt(c.inProgress)}</span> 學分，尚未計入已確認。</p>}
            </summary>

            <div className="pr-cat-body">
                {c.notes.length > 0 && (
                    <ul className="pr-cat-notes">{c.notes.map(n => <li key={n}>{n}</li>)}</ul>
                )}
                {c.sub.length > 0 && (
                    <div className="pr-sub">
                        {c.sub.map(s => (
                            <div key={s.key} className="pr-sub-row">
                                <span>{s.name}</span>
                                <span className="num">{fmt(s.confirmed)} / {fmt(s.required)}</span>
                                <StatusBadge state={s.state} />
                                {s.note && <span className="pr-sub-note">{s.note}</span>}
                            </div>
                        ))}
                    </div>
                )}
                <Items title="採計的課" items={c.counted} />
                <Items title="不採計的課" items={c.notCounted} showReason />
                <Items title="待確認的課" items={c.pendingItems} showReason />
                {c.counted.length + c.notCounted.length + c.pendingItems.length === 0 && c.sub.length === 0 && c.notes.length === 0 && (
                    <p className="ui-sub">這個類別還沒有相關的修課紀錄。</p>
                )}
            </div>
        </details>
    );
}

export default function CreditsSection({ credits }: { credits: Credits }) {
    const t = credits.total;
    const un = credits.uncategorized;
    return (
        <section className="pr-section" aria-labelledby="pr-credits">
            <h2 id="pr-credits" className="pr-h2">學分</h2>

            <div className="pr-total">
                <ProgressRing
                    value={t.required ? t.confirmed / t.required : 0}
                    label={`總學分：已確認 ${fmt(t.confirmed)}，要求 ${fmt(t.required)}`}
                >
                    <span className="pr-ring-main num">{fmt(t.confirmed)}</span>
                    <span className="pr-ring-sub num">/ {fmt(t.required)}</span>
                </ProgressRing>
                <div>
                    <p className="pr-total-line">
                        已確認 <strong className="num">{fmt(t.confirmed)}</strong> 學分，畢業要求 <span className="num">{fmt(t.required)}</span>，
                        尚缺 <strong className="num">{fmt(t.missing)}</strong>
                    </p>
                    <p className="ui-sub">
                        待確認 <span className="num">{fmt(t.pending)}</span> 學分・修習中 <span className="num">{fmt(t.inProgress)}</span> 學分（這兩項不計入已確認）
                    </p>
                </div>
            </div>

            <div className="pr-cats">
                {credits.categories.map(c => <Category key={c.key} c={c} />)}
            </div>

            {(un.notCounted.length > 0 || un.pendingItems.length > 0) && (
                <div className="pr-uncat">
                    <h3>不屬於任何類別的紀錄</h3>
                    <Items title="不採計" items={un.notCounted} showReason />
                    <Items title="待確認" items={un.pendingItems} showReason />
                </div>
            )}
        </section>
    );
}
