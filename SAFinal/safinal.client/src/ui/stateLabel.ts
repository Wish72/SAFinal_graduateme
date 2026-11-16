import type { JudgeState } from '../api/types';

export const STATE_LABEL: Record<JudgeState, string> = {
    done: '已完成',
    not_done: '未完成',
    pending: '待確認',
    rule_missing: '規則未取得',
};
