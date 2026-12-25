import { t } from '../i18n';
import { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { ApiError } from '../api/client';
import { progressApi } from '../api/resources';
import type { Progress } from '../api/types';
import { useAuth } from '../auth/authContext';
import { btnClass } from '../ui/btnClass';
import EmptyState from '../ui/EmptyState';
import AddOnSection from './progress/AddOnSection';
import CreditsSection from './progress/CreditsSection';
import ThresholdsSection from './progress/ThresholdsSection';
import './pages.css';
import './progress/progress.css';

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
                    {data && <p className="pr-applic">{data.applicability.label}</p>}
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
                    {data.credits && <CreditsSection credits={data.credits} required={data.required} />}
                    {data.addOns.length > 0 && <AddOnSection addOns={data.addOns} />}
                    {data.thresholds && <ThresholdsSection items={data.thresholds} />}
                </>
            )}

            {(data || !hasDept) && (
                <p className="pr-disclaimer">{t('progress.disclaimer')}</p>
            )}
        </div>
    );
}
