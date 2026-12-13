import { useCallback, useEffect, useState, type KeyboardEvent, type ReactNode } from 'react';
import { Link, useLocation, useNavigate } from 'react-router-dom';
import { ApiError } from '../api/client';
import { commonApi } from '../api/resources';
import type { Common, GeGroup, JudgeState } from '../api/types';
import { useAuth } from '../auth/authContext';
import { t } from '../i18n';
import { fmt } from '../lib/format';
import { btnClass } from '../ui/btnClass';
import Button from '../ui/Button';
import EmptyState from '../ui/EmptyState';
import { IconCheck, IconClock, IconDash, IconX } from '../ui/Icons';
import { STATE_LABEL } from '../ui/stateLabel';
import { EnglishSection, PhysicalEdSection } from './common/ChecklistSection';
import CourseSection from './common/CourseSection';
import { thresholdOf } from './common/helpers';
import { SectionFrame } from './common/shared';
import { EnglishTestSection, ShengengSection } from './common/ThresholdForms';
import './common/common.css';
import './pages.css';

interface Tab {
    id: string;
    label: string;
    state: JudgeState;
}

function TabState({ state }: { state: JudgeState }) {
    const Icon = state === 'done' ? IconCheck : state === 'not_done' ? IconX : state === 'pending' ? IconClock : IconDash;
    return <Icon className={`cm-ptab-state cm-ptab-state--${state}`} width={16} height={16} role="img" aria-hidden={false} aria-label={STATE_LABEL[state]} />;
}

export default function CommonPage() {
    const { hash } = useLocation();
    const navigate = useNavigate();
    const { user } = useAuth();
    const hasDept = !!user?.department;
    const [data, setData] = useState<Common | null>(null);
    const [error, setError] = useState('');
    const [tick, setTick] = useState(0);

    useEffect(() => {
        if (!hasDept) return;
        let alive = true;
        commonApi.get().then(
            d => {
                if (!alive) return;
                setData(d);
                setError('');
            },
            e => alive && setError(e instanceof ApiError ? e.message : t('cm.loadFailed')),
        );
        return () => {
            alive = false;
        };
    }, [tick, hasDept]);

    /** 儲存後重新取得；失敗時丟出錯誤，由各區塊顯示 */
    const reload = useCallback(async () => {
        setData(await commonApi.get());
    }, []);

    const group = (k: GeGroup['key']) => data?.generalEd.groups.find(g => g.key === k);
    const english = group('english');
    const core = group('core');
    const diverse = group('diverse');
    const holistic = group('holistic');

    const tabs: Tab[] = data
        ? [
            english && { id: 'cm-english', label: t('cm.sec.english'), state: english.state },
            core && { id: 'cm-core', label: t('cm.sec.core'), state: core.state },
            diverse && { id: 'cm-diverse', label: t('cm.sec.diverse'), state: diverse.state },
            holistic && { id: 'cm-holistic', label: t('cm.sec.holistic'), state: holistic.state },
            { id: 'cm-pe', label: t('cm.sec.pe'), state: thresholdOf(data, 'physical_ed')?.state ?? 'not_done' },
            { id: 'cm-shengeng', label: t('cm.sec.shengeng'), state: thresholdOf(data, 'shengeng')?.state ?? 'not_done' },
            { id: 'cm-english-test', label: t('cm.sec.englishTest'), state: thresholdOf(data, 'english_test')?.state ?? 'not_done' },
        ].filter((x): x is Tab => !!x)
        : [];

    // 目前標籤記在網址 hash：從學分進度連到 /common#cm-english 會直接開啟；找不到對應區塊就開第一個
    const wanted = hash.slice(1);
    const active = tabs.some(x => x.id === wanted) ? wanted : tabs[0]?.id;
    const select = useCallback((id: string) => navigate({ hash: id }, { replace: true }), [navigate]);

    // 手機上標籤列可橫向捲動：目前標籤置中，避免只露出一半
    useEffect(() => {
        const el = active ? document.getElementById(`${active}-tab`) : null;
        const list = el?.parentElement;
        if (el && list) list.scrollLeft = el.offsetLeft - (list.clientWidth - el.offsetWidth) / 2;
    }, [active]);

    function onTabKey(e: KeyboardEvent<HTMLDivElement>) {
        if (e.key !== 'ArrowRight' && e.key !== 'ArrowLeft' && e.key !== 'Home' && e.key !== 'End') return;
        e.preventDefault();
        const i = tabs.findIndex(x => x.id === active);
        const n = e.key === 'Home' ? 0
            : e.key === 'End' ? tabs.length - 1
                : (i + (e.key === 'ArrowRight' ? 1 : tabs.length - 1)) % tabs.length;
        select(tabs[n].id);
        document.getElementById(`${tabs[n].id}-tab`)?.focus();
    }

    const panel = (id: string, node: ReactNode) => (
        <div key={id} id={`${id}-panel`} role="tabpanel" aria-labelledby={`${id}-tab`} hidden={active !== id} className="cm-panel">
            {node}
        </div>
    );

    return (
        <div className="ui-page">
            <div className="ui-pagehead">
                <div>
                    <h1>{t('cm.title')}</h1>
                </div>
            </div>

            {!hasDept && (
                <EmptyState
                    title={t('cm.setupTitle')}
                    action={<Link className={btnClass('primary')} to="/profile">{t('common.goProfile')}</Link>}
                >
                    {t('cm.setupBody')}
                </EmptyState>
            )}

            {hasDept && error && (
                <p className="ui-formerror" role="alert">
                    {error}&emsp;<button type="button" className="ui-btn ui-btn--ghost ui-btn--sm" onClick={() => setTick(x => x + 1)}>{t('common.reload')}</button>
                </p>
            )}
            {hasDept && !data && !error && <p className="ui-loading" role="status">{t('common.loading')}</p>}

            {hasDept && data && (
                <>
                    <div className="cm-rules">
                        <p className="cm-rules-main">
                            <span className="cm-key">{t('cm.rules')}</span>
                            <strong>{t('cm.rulesLine', { name: data.ruleSet.name, year: data.student.admissionYear })}</strong>
                        </p>
                    </div>

                    <div className="cm-ptabs" role="tablist" aria-label={t('cm.jump')} onKeyDown={onTabKey}>
                        {tabs.map(x => (
                            <button
                                key={x.id} id={`${x.id}-tab`} type="button" role="tab" className="cm-ptab"
                                aria-selected={active === x.id} aria-controls={`${x.id}-panel`} tabIndex={active === x.id ? 0 : -1}
                                onClick={() => select(x.id)}
                            >
                                <TabState state={x.state} />
                                <span>{x.label}</span>
                            </button>
                        ))}
                    </div>

                    {english && panel('cm-english', <EnglishSection reload={reload} group={english} />)}
                    {core && panel('cm-core', <CourseSection data={data} reload={reload} group={core as GeGroup & { key: 'core' }} />)}
                    {diverse && panel('cm-diverse', <CourseSection data={data} reload={reload} group={diverse as GeGroup & { key: 'diverse' }} />)}
                    {holistic && panel('cm-holistic', (
                        <SectionFrame
                            id="cm-holistic" title={t('cm.sec.holistic')}
                            progress={t('cm.progCredits', { a: fmt(holistic.confirmed), b: fmt(holistic.required) })}
                            state={holistic.state}
                        >
                            <div><Button variant="secondary" onClick={() => select('cm-shengeng')}>{t('cm.holistic.go')}</Button></div>
                        </SectionFrame>
                    ))}
                    {panel('cm-pe', <PhysicalEdSection data={data} reload={reload} />)}
                    {panel('cm-shengeng', <ShengengSection data={data} reload={reload} />)}
                    {panel('cm-english-test', <EnglishTestSection data={data} reload={reload} />)}
                </>
            )}
        </div>
    );
}
