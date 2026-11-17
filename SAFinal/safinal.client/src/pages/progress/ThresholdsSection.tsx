import Rich from '../../i18n/Rich';
import { t } from '../../i18n';
import { Link } from 'react-router-dom';
import type { ThresholdProgress } from '../../api/types';
import { fmt } from '../../lib/format';
import StatusBadge from '../../ui/StatusBadge';

export default function ThresholdsSection({ items }: { items: ThresholdProgress[] }) {
    return (
        <section className="pr-section" aria-labelledby="pr-thresholds">
            <div className="pr-section-head">
                <h2 id="pr-thresholds" className="pr-h2">{t('thresholds.title')}</h2>
                <Link className="ui-link" to="/thresholds">{t('thresholds.manage')}</Link>
            </div>
            {items.length === 0 ? (
                <p className="th-empty">{t('thresholds.none')}</p>
            ) : (
                <ul className="pr-th">
                    {items.map(th => (
                        <li key={th.requirementId}>
                            <div className="pr-th-head">
                                <span className="pr-th-name">{th.name}</span>
                                <StatusBadge state={th.state} />
                            </div>
                            {th.basis && <p className="pr-th-line"><span className="pr-th-key">{t('thresholds.basis')}</span>{th.basis}</p>}
                            {th.detail && <p className="pr-th-line"><span className="pr-th-key">{t('thresholds.detail')}</span>{th.detail}</p>}
                            {th.shortfall !== null && th.shortfall > 0 && (
                                <p className="pr-th-line">
                                    <span className="pr-th-key">{t('thresholds.shortfall')}</span>
                                    <span className="num">{fmt(th.shortfall)}</span>{th.unit ? ` ${th.unit}` : ''}
                                </p>
                            )}
                            <p className="pr-th-line pr-th-count"><Rich k="thresholds.records" parts={{ n: <span className="num">{th.recordCount}</span> }} /></p>
                        </li>
                    ))}
                </ul>
            )}
        </section>
    );
}
