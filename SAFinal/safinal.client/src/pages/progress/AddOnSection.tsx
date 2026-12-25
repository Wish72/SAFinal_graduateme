import { courseLabel, t } from '../../i18n';
import { Link } from 'react-router-dom';
import type { AddOnCourseState, AddOnGroup, AddOnProgress, AddOnRequiredItem } from '../../api/types';
import { fmt } from '../../lib/format';
import { ProgressBar } from '../../ui/Progress';
import StatusBadge from '../../ui/StatusBadge';
import CategoryCard from './CategoryCard';
import RequiredGapList, { type GapRow } from './RequiredGapList';

function courseBadge(state: AddOnCourseState) {
    if (state === 'done') return <StatusBadge state="done" />;
    if (state === 'pending') return <StatusBadge state="pending" />;
    if (state === 'in_progress') return <StatusBadge state="rule_missing" label={t('credits.reqInProgress')} />;
    return <span className="pr-items-meta">{t('addon.courseTodo')}</span>;
}

/** 必修一列：未完成列出狀態；已完成且由替代課完成時說明用了哪門課。 */
function requiredBadge(i: AddOnRequiredItem) {
    if (i.state === 'done') return <StatusBadge state="done" />;
    if (i.state === 'pending' || i.state === 'rule_missing') return <StatusBadge state="pending" />;
    if (i.enrollmentId !== null) return <StatusBadge state="rule_missing" label={t('credits.reqInProgress')} />;
    return null;
}

/** 已完成的必修一列（含由替代課完成的說明）；未完成的走共用的 RequiredGapList。 */
function RequiredList({ items }: { items: AddOnRequiredItem[] }) {
    return (
        <ul>
            {items.map(i => (
                <li key={i.code}>
                    <span>{courseLabel(i.courseName, i.courseNameEn)}</span>
                    <span className="pr-items-meta num">{t('credits.reqMetaNoTerm', { credits: fmt(i.credits) })}</span>
                    {requiredBadge(i)}
                    {gapExtra(i)}
                </li>
            ))}
        </ul>
    );
}

function gapExtra(i: AddOnRequiredItem) {
    return (
        <>
            {i.viaSubstitute && (
                <span className="pr-items-reason">{t('addon.viaSubstitute', { name: i.viaSubstitute.courseName })}</span>
            )}
            {i.state !== 'done' && i.substitutes.length > 0 && (
                <span className="pr-items-meta">{t('addon.substitutes', { names: i.substitutes.join(t('addon.yearsSep')) })}</span>
            )}
            {i.note && <span className="pr-items-reason pr-ao-note">{i.note}</span>}
        </>
    );
}

function Group({ g }: { g: AddOnGroup }) {
    const unit = g.kind === 'courses' ? t('addon.unitCourses') : t('addon.unitCredits');
    return (
        <div className="pr-ao-group">
            <div className="pr-sub-row">
                <span className="pr-sub-name">{g.name}</span>
                <span className="num">{t('addon.groupLine', { confirmed: fmt(g.confirmed), required: fmt(g.required), unit })}</span>
                <StatusBadge state={g.state} />
                {g.note && <span className="pr-items-meta">{g.note}</span>}
            </div>
            {g.courses.length > 0 && (
                <ul className="pr-ao-courses">
                    {g.courses.map(c => (
                        <li key={c.name}>
                            <span>{courseLabel(c.name, c.nameEn)}</span>
                            <span className="pr-items-meta num">{t('credits.reqMetaNoTerm', { credits: fmt(c.credits) })}</span>
                            {courseBadge(c.state)}
                        </li>
                    ))}
                </ul>
            )}
        </div>
    );
}

function AddOnCard({ addOn }: { addOn: AddOnProgress }) {
    const ok = addOn.state === 'ok';
    const showYears = addOn.availableYears.length > 0
        && !addOn.notes.some(n => addOn.availableYears.every(y => n.includes(String(y))));
    const gaps: GapRow[] = addOn.incompleteRequired.map(i => ({
        key: i.code, courseName: i.courseName, courseNameEn: i.courseNameEn, credits: i.credits, badge: requiredBadge(i), extra: gapExtra(i),
    }));
    return (
        <CategoryCard
            name={addOn.label}
            badge={ok && addOn.judge ? <StatusBadge state={addOn.judge} /> : undefined}
            bar={ok && addOn.required !== null
                ? (
                    <ProgressBar
                        value={addOn.required ? addOn.confirmed / addOn.required : 0}
                        label={t('addon.barLabel', { name: addOn.label, confirmed: fmt(addOn.confirmed), required: fmt(addOn.required) })}
                    />
                )
                : null}
            stats={ok ? (
                <dl className="pr-stats">
                    {addOn.required !== null && (
                        <div><dt>{t('credits.required')}</dt><dd className="num">{fmt(addOn.required)}</dd></div>
                    )}
                    <div><dt>{t('credits.confirmed')}</dt><dd className="num">{fmt(addOn.confirmed)}</dd></div>
                    {addOn.missing !== null && (
                        <div><dt>{t('credits.missing')}</dt><dd className="num">{fmt(addOn.missing)}</dd></div>
                    )}
                    <div><dt>{t('credits.pending')}</dt><dd className="num">{fmt(addOn.pending)}</dd></div>
                    {addOn.inProgress > 0 && (
                        <div><dt>{t('credits.inProgress')}</dt><dd className="num">{fmt(addOn.inProgress)}</dd></div>
                    )}
                </dl>
            ) : null}
        >
            {addOn.applies && <p className="pr-ao-applies">{addOn.applies}</p>}
            {addOn.notes.length > 0 && (
                <ul className="pg-notes pr-ao-notes">
                    {addOn.notes.map(n => <li key={n}>{n}</li>)}
                </ul>
            )}
            {showYears && (
                <p className="ui-sub">{t('addon.availableYears', { years: addOn.availableYears.join(t('addon.yearsSep')) })}</p>
            )}
            {addOn.state === 'unsupported_year' && (
                <p><Link className="ui-link" to="/profile">{t('addon.goProfile')}</Link></p>
            )}

            {ok && addOn.groups.length > 0 && (
                <div className="pr-sub" role="group" aria-label={t('addon.groups')}>
                    {addOn.groups.map(g => <Group key={g.name} g={g} />)}
                </div>
            )}

            {ok && addOn.requiredItems.length > 0 && <RequiredGapList rows={gaps} allDone={t('addon.allDone')} />}

            {ok && addOn.requiredItems.length > 0 && (
                <details className="pr-ao-all">
                    <summary>{t('addon.allRequired', { n: addOn.requiredItems.length })}</summary>
                    <div className="pr-items"><RequiredList items={addOn.requiredItems} /></div>
                </details>
            )}
        </CategoryCard>
    );
}

/** 加修進度：雙主修在前、輔系在後，每個加修一張摺疊卡（與本系各類別相同）。 */
export default function AddOnSection({ addOns }: { addOns: AddOnProgress[] }) {
    return (
        <section className="pr-section" aria-labelledby="pr-addon">
            <h2 id="pr-addon" className="pr-h2">{t('addon.title')}</h2>
            <div className="pr-cats">
                {addOns.map(a => <AddOnCard key={a.type} addOn={a} />)}
            </div>
        </section>
    );
}
