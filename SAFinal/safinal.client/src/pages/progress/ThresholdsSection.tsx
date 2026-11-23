import { t } from '../../i18n';
import { Link } from 'react-router-dom';
import type { RuleVersion, ThresholdProgress } from '../../api/types';
import { fmt } from '../../lib/format';
import StatusBadge from '../../ui/StatusBadge';

export default function ThresholdsSection({ items, ruleVersion }: { items: ThresholdProgress[]; ruleVersion?: RuleVersion | null }) {
    return (
        <section className="pr-section" aria-labelledby="pr-thresholds">
            <div className="pr-section-head">
                <h2 id="pr-thresholds" className="pr-h2">{t('thresholds.title')}</h2>
                <Link className="ui-link" to="/common#cm-pe">{t('thresholds.manage')}</Link>
            </div>
            {ruleVersion && (
                <p className="ui-sub pr-sec-sub">
                    {t('thresholds.ruleVersion', {
                        name: ruleVersion.name,
                        doc: ruleVersion.document,
                        version: ruleVersion.version ? t('cm.sourceVersion', { v: ruleVersion.version }) : '',
                        date: ruleVersion.retrievedOn,
                    })}
                </p>
            )}
            {items.length === 0 ? (
                <p className="th-empty">{t('thresholds.none')}</p>
            ) : (
                <ul className="pr-th">
                    {items.map(th => (
                        <li key={th.key}>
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
                            {th.items.length > 0 && (
                                <ul className="pr-th-items" aria-label={t('thresholds.itemsTitle')}>
                                    {th.items.map(i => (
                                        <li key={i.name}>
                                            <span className="pr-th-item-name">{i.name}</span>
                                            <span className="num pr-th-item-val">
                                                {i.current === null ? t('thresholds.unfilled') : fmt(i.current)}
                                                {i.target !== null && ` / ${fmt(i.target)}`}{i.unit ? ` ${i.unit}` : ''}
                                            </span>
                                            <StatusBadge state={i.state} />
                                            {i.note && <span className="pr-th-item-note">{i.note}</span>}
                                        </li>
                                    ))}
                                </ul>
                            )}
                        </li>
                    ))}
                </ul>
            )}
        </section>
    );
}
