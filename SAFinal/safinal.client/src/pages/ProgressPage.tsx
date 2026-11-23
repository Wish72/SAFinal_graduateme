import { t } from '../i18n';
import { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { ApiError } from '../api/client';
import { progressApi } from '../api/resources';
import type { Applicability, Progress } from '../api/types';
import { useAuth } from '../auth/authContext';
import { btnClass } from '../ui/btnClass';
import EmptyState from '../ui/EmptyState';
import CreditsSection from './progress/CreditsSection';
import RequiredSection from './progress/RequiredSection';
import ThresholdsSection from './progress/ThresholdsSection';
import './pages.css';
import './progress/progress.css';

function ApplicabilityLine({ a }: { a: Applicability }) {
    const extra: string[] = [];
    if (a.state === 'ok') {
        if (a.versionLabel && !a.label.includes(a.versionLabel)) extra.push(t('progress.version', { v: a.versionLabel }));
        if (a.revisedOn) extra.push(t('progress.revised', { d: a.revisedOn.slice(0, 10) }));
        if (a.carriedOver && !/沿用|carried over/i.test(a.label)) {
            extra.push(t('progress.carried', { from: a.carriedOverFromYear ?? a.documentYear ?? '', year: a.admissionYear ?? '' }));
        }
        if (a.rulesConfirmed === false) extra.push(t('progress.unverified'));
        if (a.completeness === 'RequiredOnly') extra.push(t('progress.requiredOnly'));
        if (a.needTrack) extra.push(t('progress.needTrack'));
    }
    const notes = a.notes.filter(n => !a.label.includes(n));
    return (
        <div className="pr-applic">
            <p className="pr-applic-label">{a.label}</p>
            {[...extra, ...notes].length > 0 && (
                <ul className="pr-applic-notes">
                    {[...extra, ...notes].map(n => <li key={n}>{n}</li>)}
                </ul>
            )}
        </div>
    );
}

export default function ProgressPage() {
    const { user } = useAuth();
    const hasDept = !!user?.department;
    const [data, setData] = useState<Progress | null>(null);
    const [error, setError] = useState('');

    const [tick, setTick] = useState(0);
    const reload = useCallback(() => setTick(t => t + 1), []);

    useEffect(() => {
        if (!hasDept) return;
        let alive = true;
        progressApi.get().then(
            d => {
                if (!alive) return;
                setData(d);
                setError('');
            },
            e => alive && setError(e instanceof ApiError ? e.message : t('common.loadFailed')),
        );
        return () => {
            alive = false;
        };
    }, [hasDept, tick]);

    return (
        <div className="ui-page">
            <div className="ui-pagehead">
                <div>
                    <h1>{t('progress.title')}</h1>
                    {data && <ApplicabilityLine a={data.applicability} />}
                </div>
            </div>

            {!hasDept && (
                <EmptyState
                    title={t('progress.setupTitle')}
                    action={<Link to="/profile" className={btnClass('primary')}>{t('common.goProfile')}</Link>}
                >
                    {t('progress.setupBody')}
                </EmptyState>
            )}

            {hasDept && error && (
                <p className="ui-formerror" role="alert">
                    {error}&emsp;<button type="button" className="ui-btn ui-btn--ghost ui-btn--sm" onClick={reload}>{t('common.reload')}</button>
                </p>
            )}
            {hasDept && !data && !error && <p className="ui-loading" role="status">{t('progress.calculating')}</p>}

            {data && data.applicability.state === 'unsupported_year' && (
                <EmptyState title={t('progress.badYearTitle')}>
                    {t('progress.badYearBody')}
                </EmptyState>
            )}
            {data && data.applicability.state === 'no_assignment' && (
                <EmptyState title={t('progress.noAssignTitle')}>
                    {t('progress.noAssignBody')}
                </EmptyState>
            )}
            {data && data.applicability.state === 'need_study_mode' && (
                <EmptyState
                    title={t('progress.needModeTitle')}
                    action={<Link to="/profile" className={btnClass('primary')}>{t('common.goProfile')}</Link>}
                >
                    {t('progress.needModeBody')}
                </EmptyState>
            )}

            {data && data.applicability.state === 'ok' && (
                <>
                    {data.credits && <CreditsSection credits={data.credits} />}
                    {data.required && <RequiredSection items={data.required} />}
                    {data.thresholds && <ThresholdsSection items={data.thresholds} ruleVersion={data.ruleVersion} />}
                </>
            )}

            {(data || !hasDept) && (
                <p className="pr-disclaimer">{t('progress.disclaimer')}</p>
            )}
        </div>
    );
}
