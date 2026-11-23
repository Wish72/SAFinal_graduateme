import { ApiError } from '../../api/client';
import type { Common, ThresholdProgress } from '../../api/types';
import { t } from '../../i18n';

/** 子區塊共用的屬性：整頁資料與「重新取得」 */
export interface SectionProps {
    data: Common;
    reload: () => Promise<void>;
}

export function errText(e: unknown, fallback = t('common.saveFailed')): string {
    return e instanceof ApiError ? e.message : fallback;
}

export function thresholdOf(data: Common, key: ThresholdProgress['key']): ThresholdProgress | undefined {
    return data.thresholds.find(x => x.key === key);
}

/** 數字欄位的字串轉換：空白視為未填 */
export function parseNum(s: string): number | null | 'bad' {
    const v = s.trim();
    if (v === '') return null;
    const n = Number(v);
    return Number.isFinite(n) ? n : 'bad';
}
