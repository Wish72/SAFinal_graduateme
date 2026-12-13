import Rich from '../../i18n/Rich';
import { courseLabel, t } from '../../i18n';
import { Link } from 'react-router-dom';
import type { CreditCategory, CreditItem, Progress, RequiredItem } from '../../api/types';
import { fmt } from '../../lib/format';
import { IconChevron } from '../../ui/Icons';
import { ProgressBar, ProgressRing } from '../../ui/Progress';
import StatusBadge from '../../ui/StatusBadge';

type Credits = NonNullable<Progress['credits']>;

/** 有逐門必修清單的學分類別；其他類別每人選法不同，不列缺的課。 */
const REQUIRED_CATEGORY_KEYS: readonly string[] = ['college_required', 'dept_required'];

/**
 * 尚未取得學分的必修後面標示的狀態。API 只給 state 與備註，依欄位推斷：
 * 待確認照 state；未完成而有對應紀錄是修習中，沒有紀錄但有備註是未通過，其餘是還沒修（不標）。
 */
function gapBadge(i: RequiredItem) {
    if (i.state === 'pending' || i.state === 'rule_missing') return <StatusBadge state="pending" />;
    if (i.enrollmentId !== null) return <StatusBadge state="rule_missing" label={t('credits.reqInProgress')} />;
    if (i.note) return <StatusBadge state="not_done" label={t('credits.reqFailed')} />;
    return null;
}

function RequiredGaps({ items }: { items: RequiredItem[] }) {
    const missing = items.filter(i => i.state !== 'done');
    if (missing.length === 0) {
        return <p className="ui-sub">{t('credits.reqAllDone')}</p>;
    }
    return (
        <div className="pr-items">
            <h4>{t('credits.reqMissing')}</h4>
            <ul>
                {missing.map(i => (
                    <li key={i.code}>
                        <span>{courseLabel(i.courseName, i.courseNameEn)}</span>
                        <span className="pr-items-meta num">
                            {i.listedTerm
                                ? t('credits.reqMeta', { credits: fmt(i.credits), term: i.listedTerm })
                                : t('credits.reqMetaNoTerm', { credits: fmt(i.credits) })}
                        </span>
                        {gapBadge(i)}
                    </li>
                ))}
            </ul>
        </div>
    );
}

function Items({ title, items, showReason }: { title: string; items: CreditItem[]; showReason?: boolean }) {
    if (items.length === 0) return null;
    return (
        <div className="pr-items">
            <h4>{title}</h4>
            <ul>
                {items.map(i => (
                    <li key={`${i.enrollmentId}-${i.term}`}>
                        <Link className="ui-link" to={`/enrollments#e${i.enrollmentId}`}>{courseLabel(i.courseName, i.courseNameEn)}</Link>
                        <span className="pr-items-meta num">{t('credits.itemMeta', { term: i.term, credits: fmt(i.credits) })}</span>
                        {showReason && i.reason && <span className="pr-items-reason">{i.reason}</span>}
                    </li>
                ))}
            </ul>
        </div>
    );
}

function Category({ c, required }: { c: CreditCategory; required: RequiredItem[] | null }) {
    const missingRule = c.state === 'rule_missing';
    const ratio = c.required ? c.confirmed / c.required : 0;
    const reqItems = required && REQUIRED_CATEGORY_KEYS.includes(c.key) ? required.filter(i => i.category === c.key) : null;
    return (
        <details className="pr-cat" open={c.subItems.length > 0 || undefined}>
            <summary>
                <div className="pr-cat-head">
                    <span className="pr-cat-name">{c.name}</span>
                    <StatusBadge state={c.state} />
                    <IconChevron className="pr-cat-chev" width={18} height={18} />
                </div>
                {!missingRule && c.required !== null && (
                    <ProgressBar value={ratio} label={t('credits.barLabel', { name: c.name, confirmed: fmt(c.confirmed), required: fmt(c.required) })} />
                )}
                <dl className="pr-stats">
                    {!missingRule && (
                        <div><dt>{t('credits.required')}</dt><dd className="num">{fmt(c.required)}</dd></div>
                    )}
                    <div><dt>{t('credits.confirmed')}</dt><dd className="num">{fmt(c.confirmed)}</dd></div>
                    {!missingRule && (
                        <div><dt>{t('credits.missing')}</dt><dd className="num">{fmt(c.missing)}</dd></div>
                    )}
                    <div><dt>{t('credits.pending')}</dt><dd className="num">{fmt(c.pending)}</dd></div>
                    {c.inProgress > 0 && (
                        <div><dt>{t('credits.inProgress')}</dt><dd className="num">{fmt(c.inProgress)}</dd></div>
                    )}
                </dl>
            </summary>

            <div className="pr-cat-body">
                {reqItems && reqItems.length > 0 && <RequiredGaps items={reqItems} />}
                {c.subItems.length > 0 && (
                    <div className="pr-sub" aria-label={t('credits.subTitle')} role="group">
                        {c.subItems.map(s => (
                            <div key={s.key} className="pr-sub-row">
                                <span className="pr-sub-name">{s.name}</span>
                                <span className="num">{fmt(s.confirmed)} / {fmt(s.required)}</span>
                                <StatusBadge state={s.state} />
                                {s.inProgress > 0 && <span className="pr-items-meta num">{t('credits.subInProgress', { n: fmt(s.inProgress) })}</span>}
                                {s.pending > 0 && <span className="pr-items-meta num">{t('credits.subPending', { n: fmt(s.pending) })}</span>}
                            </div>
                        ))}
                        <Link className="ui-link pr-sub-link" to="/common#cm-english">{t('credits.subManage')}</Link>
                    </div>
                )}
                {c.sub.length > 0 && (
                    <div className="pr-sub">
                        {c.sub.map(s => (
                            <div key={s.key} className="pr-sub-row">
                                <span>{s.name}</span>
                                <span className="num">{fmt(s.confirmed)} / {fmt(s.required)}</span>
                                <StatusBadge state={s.state} />
                            </div>
                        ))}
                    </div>
                )}
                <Items title={t('credits.counted')} items={c.counted} />
                <Items title={t('credits.notCounted')} items={c.notCounted} showReason />
                <Items title={t('credits.pendingItems')} items={c.pendingItems} showReason />
                {c.counted.length + c.notCounted.length + c.pendingItems.length === 0 && c.sub.length === 0 && c.subItems.length === 0 && (!reqItems || reqItems.length === 0) && (
                    <p className="ui-sub">{t('credits.noRecords')}</p>
                )}
            </div>
        </details>
    );
}

export default function CreditsSection({ credits, required }: { credits: Credits; required: RequiredItem[] | null }) {
    const tot = credits.total;
    const un = credits.uncategorized;
    return (
        <section className="pr-section" aria-labelledby="pr-credits">
            <h2 id="pr-credits" className="pr-h2">{t('credits.title')}</h2>

            <div className="pr-total">
                <ProgressRing
                    value={tot.required ? tot.confirmed / tot.required : 0}
                    label={t('credits.ringLabel', { confirmed: fmt(tot.confirmed), required: fmt(tot.required) })}
                >
                    <span className="pr-ring-main num">{fmt(tot.confirmed)}</span>
                    <span className="pr-ring-sub num">/ {fmt(tot.required)}</span>
                </ProgressRing>
                <div>
                    <p className="pr-total-line">
                        <Rich
                            k="credits.totalLine"
                            parts={{
                                confirmed: <strong className="num">{fmt(tot.confirmed)}</strong>,
                                required: <span className="num">{fmt(tot.required)}</span>,
                                missing: <strong className="num">{fmt(tot.missing)}</strong>,
                            }}
                        />
                    </p>
                </div>
            </div>

            <div className="pr-cats">
                {credits.categories.map(c => <Category key={c.key} c={c} required={required} />)}
            </div>

            {(un.notCounted.length > 0 || un.pendingItems.length > 0) && (
                <div className="pr-uncat">
                    <h3>{t('credits.uncatTitle')}</h3>
                    <Items title={t('credits.uncatNot')} items={un.notCounted} showReason />
                    <Items title={t('credits.pending')} items={un.pendingItems} showReason />
                </div>
            )}
        </section>
    );
}
