import type { ReactNode } from 'react';
import { courseLabel, t } from '../../i18n';
import { fmt } from '../../lib/format';

export interface GapRow {
    key: string;
    courseName: string;
    courseNameEn?: string | null;
    credits: number;
    /** 表定修習學期（有才顯示） */
    listedTerm?: string | null;
    badge?: ReactNode;
    /** 列尾的補充說明（替代科目、備註等） */
    extra?: ReactNode;
}

/**
 * 「尚未取得學分的必修」清單：本系必修類別與加修區塊共用，標題、列的樣式與全部完成時的說明都相同。
 * rows 是尚未完成的必修；沒有任何一列時顯示 allDone。
 */
export default function RequiredGapList({ rows, allDone }: { rows: GapRow[]; allDone: string }) {
    if (rows.length === 0) return <p className="ui-sub">{allDone}</p>;
    return (
        <div className="pr-items">
            <h4>{t('credits.reqMissing')}</h4>
            <ul>
                {rows.map(r => (
                    <li key={r.key}>
                        <span>{courseLabel(r.courseName, r.courseNameEn)}</span>
                        <span className="pr-items-meta num">
                            {r.listedTerm
                                ? t('credits.reqMeta', { credits: fmt(r.credits), term: r.listedTerm })
                                : t('credits.reqMetaNoTerm', { credits: fmt(r.credits) })}
                        </span>
                        {r.badge}
                        {r.extra}
                    </li>
                ))}
            </ul>
        </div>
    );
}
