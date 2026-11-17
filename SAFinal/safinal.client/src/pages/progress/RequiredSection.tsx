import Rich from '../../i18n/Rich';
import { courseLabel, t } from '../../i18n';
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
        return parts.length ? parts.join(t('required.sep')) : null;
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
                <h2 id="pr-required" className="pr-h2">{t('required.title')}</h2>
                <label className="ui-check pr-toggle">
                    <input type="checkbox" checked={onlyOpen} onChange={e => setOnlyOpen(e.target.checked)} />
                    <span>{t('required.onlyOpen')}</span>
                </label>
            </div>
            <p className="ui-sub pr-sec-sub"><Rich k="required.summary" parts={{ total: <span className="num">{items.length}</span>, done: <span className="num">{doneCount}</span> }} /></p>

            {shown.length === 0 ? (
                <p className="th-empty">{t('required.allDone')}</p>
            ) : (
                <table className="ui-table rc-table pr-req">
                    <thead>
                        <tr>
                            <th scope="col">{t('required.course')}</th>
                            <th scope="col" className="ui-right">{t('required.credits')}</th>
                            <th scope="col">{t('required.term')}</th>
                            <th scope="col">{t('required.status')}</th>
                            <th scope="col">{t('required.note')}</th>
                        </tr>
                    </thead>
                    <tbody>
                        {shown.map(i => {
                            const sub = substituteText(i.viaSubstitute);
                            return (
                                <tr key={i.code}>
                                    <td className="rc-cell-main">
                                        <span className="rc-name">{courseLabel(i.courseName, i.courseNameEn)}</span>
                                        <span className="rc-sub num">{i.code}</span>
                                    </td>
                                    <td className="ui-right num" data-label={t('required.credits')}>{fmt(i.credits)}</td>
                                    <td data-label={t('required.term')}>{i.listedTerm ?? '—'}</td>
                                    <td><StatusBadge state={i.state} /></td>
                                    <td className="pr-req-note">
                                        {i.enrollmentId !== null && i.state === 'done' && (
                                            <Link className="ui-link" to={`/enrollments#e${i.enrollmentId}`}>
                                                {sub ? t('required.viewSub') : t('required.view')}{i.term ? t('required.termParen', { term: i.term }) : ''}
                                            </Link>
                                        )}
                                        {sub && <span className="pr-req-sub">{t('required.subDone', { sub })}</span>}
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
