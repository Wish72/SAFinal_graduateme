import { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { ApiError } from '../api/client';
import { commonApi } from '../api/resources';
import type { Common, GeGroup } from '../api/types';
import { useAuth } from '../auth/authContext';
import { t } from '../i18n';
import { fmt } from '../lib/format';
import { btnClass } from '../ui/btnClass';
import EmptyState from '../ui/EmptyState';
import { EnglishSection, PhysicalEdSection } from './common/ChecklistSection';
import CourseSection from './common/CourseSection';
import { SectionFrame } from './common/shared';
import { EnglishTestSection, ShengengSection } from './common/ThresholdForms';
import './common/common.css';
import './pages.css';

export default function CommonPage() {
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

    const jumps = data
        ? [
            english && ['cm-english', t('cm.sec.english')],
            core && ['cm-core', t('cm.sec.core')],
            diverse && ['cm-diverse', t('cm.sec.diverse')],
            holistic && ['cm-holistic', t('cm.sec.holistic')],
            ['cm-pe', t('cm.sec.pe')],
            ['cm-shengeng', t('cm.sec.shengeng')],
            ['cm-english-test', t('cm.sec.englishTest')],
        ].filter((x): x is [string, string] => !!x)
        : [];

    return (
        <div className="ui-page">
            <div className="ui-pagehead">
                <div>
                    <h1>{t('cm.title')}</h1>
                    <p className="ui-lede">{t('cm.lede')}</p>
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
                        <p className="cm-rules-src">
                            <span className="cm-key">{t('cm.sourceLabel')}</span>
                            <span>
                                {t('cm.sourceLine', {
                                    doc: data.ruleSet.source.document,
                                    version: data.ruleSet.source.version ? t('cm.sourceVersion', { v: data.ruleSet.source.version }) : '',
                                    date: data.ruleSet.source.retrievedOn,
                                })}
                                {data.ruleSet.source.applies && <>；{t('cm.sourceApplies', { applies: data.ruleSet.source.applies })}</>}
                                {data.ruleSet.source.url && /^https?:\/\//.test(data.ruleSet.source.url) && (
                                    <>{'　'}<a className="ui-link" href={data.ruleSet.source.url} target="_blank" rel="noreferrer">{t('cm.sourceLink')}</a></>
                                )}
                            </span>
                        </p>
                    </div>

                    <nav className="cm-jump" aria-label={t('cm.jump')}>
                        {jumps.map(([id, label]) => <a key={id} href={`#${id}`} className="cm-jump-link">{label}</a>)}
                    </nav>

                    {english && <EnglishSection reload={reload} group={english} />}
                    {core && <CourseSection data={data} reload={reload} group={core as GeGroup & { key: 'core' }} />}
                    {diverse && <CourseSection data={data} reload={reload} group={diverse as GeGroup & { key: 'diverse' }} />}
                    {holistic && (
                        <SectionFrame
                            id="cm-holistic" title={t('cm.sec.holistic')}
                            progress={t('cm.progCredits', { a: fmt(holistic.confirmed), b: fmt(holistic.required) })}
                            state={holistic.state} notes={holistic.notes}
                        >
                            <p>{t('cm.holistic.body')}</p>
                            <p><a className="ui-link" href="#cm-shengeng">{t('cm.holistic.go')}</a></p>
                        </SectionFrame>
                    )}
                    <PhysicalEdSection data={data} reload={reload} />
                    <ShengengSection data={data} reload={reload} />
                    <EnglishTestSection data={data} reload={reload} />
                </>
            )}
        </div>
    );
}
