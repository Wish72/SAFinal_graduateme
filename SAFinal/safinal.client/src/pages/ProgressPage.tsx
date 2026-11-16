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
        if (a.versionLabel && !a.label.includes(a.versionLabel)) extra.push(`版本：${a.versionLabel}`);
        if (a.revisedOn) extra.push(`修訂日期：${a.revisedOn.slice(0, 10)}`);
        if (a.carriedOver && !a.label.includes('沿用')) {
            extra.push(`沿用${a.carriedOverFromYear ?? a.documentYear ?? ''}年度版本，系方未公告 ${a.admissionYear} 年度`);
        }
        if (a.rulesConfirmed === false) extra.push('規則尚未核對，各類別列為待確認');
        if (a.completeness === 'RequiredOnly') extra.push('只取得必修科目表，選修類別規則未取得');
        if (a.needTrack) extra.push('此年度有分組，分組要求列為待確認');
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
            e => alive && setError(e instanceof ApiError ? e.message : '載入失敗'),
        );
        return () => {
            alive = false;
        };
    }, [hasDept, tick]);

    return (
        <div className="ui-page">
            <div className="ui-pagehead">
                <div>
                    <h1>學分進度</h1>
                    {data && <ApplicabilityLine a={data.applicability} />}
                </div>
            </div>

            {!hasDept && (
                <EmptyState
                    title="先設定基本資料"
                    action={<Link to="/profile" className={btnClass('primary')}>前往基本資料</Link>}
                >
                    進度要依系所、學制與入學年度找出適用的科目表。設定好之後，這裡會顯示學分、必修與門檻的計算結果。
                </EmptyState>
            )}

            {hasDept && error && (
                <p className="ui-formerror" role="alert">
                    {error}&emsp;<button type="button" className="ui-btn ui-btn--ghost ui-btn--sm" onClick={reload}>重新載入</button>
                </p>
            )}
            {hasDept && !data && !error && <p className="ui-loading" role="status">計算中…</p>}

            {data && data.applicability.state === 'unsupported_year' && (
                <EmptyState title="尚未支援此年度">
                    目前只提供 112～115 學年度入學的科目表。你的資料仍然保留，但這個年度不會顯示任何判定。
                </EmptyState>
            )}
            {data && data.applicability.state === 'no_assignment' && (
                <EmptyState title="尚未支援此系所或年度">
                    還沒有這個系所與年度的科目表，所以無法計算進度。若系所或年度填錯，可以到基本資料修改。
                </EmptyState>
            )}
            {data && data.applicability.state === 'need_study_mode' && (
                <EmptyState
                    title="請先選擇修讀方式"
                    action={<Link to="/profile" className={btnClass('primary')}>前往基本資料</Link>}
                >
                    這個系所的科目表依修讀方式不同。選好之後才能計算，目前所有項目都先視為待確認。
                </EmptyState>
            )}

            {data && data.applicability.state === 'ok' && (
                <>
                    {data.credits && <CreditsSection credits={data.credits} />}
                    {data.required && <RequiredSection items={data.required} />}
                    {data.thresholds && <ThresholdsSection items={data.thresholds} />}
                </>
            )}

            {(data || !hasDept) && (
                <p className="pr-disclaimer">試算結果僅供參考，正式畢業資格由學校審核</p>
            )}
        </div>
    );
}
