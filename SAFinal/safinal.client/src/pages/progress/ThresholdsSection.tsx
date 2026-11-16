import { Link } from 'react-router-dom';
import type { ThresholdProgress } from '../../api/types';
import { fmt } from '../../lib/format';
import StatusBadge from '../../ui/StatusBadge';

export default function ThresholdsSection({ items }: { items: ThresholdProgress[] }) {
    return (
        <section className="pr-section" aria-labelledby="pr-thresholds">
            <div className="pr-section-head">
                <h2 id="pr-thresholds" className="pr-h2">畢業門檻</h2>
                <Link className="ui-link" to="/thresholds">管理門檻紀錄</Link>
            </div>
            {items.length === 0 ? (
                <p className="th-empty">這個版本沒有列出畢業門檻。</p>
            ) : (
                <ul className="pr-th">
                    {items.map(t => (
                        <li key={t.requirementId}>
                            <div className="pr-th-head">
                                <span className="pr-th-name">{t.name}</span>
                                <StatusBadge state={t.state} />
                            </div>
                            {t.basis && <p className="pr-th-line"><span className="pr-th-key">判定依據</span>{t.basis}</p>}
                            {t.detail && <p className="pr-th-line"><span className="pr-th-key">說明</span>{t.detail}</p>}
                            {t.shortfall !== null && t.shortfall > 0 && (
                                <p className="pr-th-line">
                                    <span className="pr-th-key">尚缺</span>
                                    <span className="num">{fmt(t.shortfall)}</span>{t.unit ? ` ${t.unit}` : ''}
                                </p>
                            )}
                            <p className="pr-th-line pr-th-count"><span className="num">{t.recordCount}</span> 筆紀錄</p>
                        </li>
                    ))}
                </ul>
            )}
        </section>
    );
}
