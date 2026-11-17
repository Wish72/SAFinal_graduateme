import { t } from '../i18n';
import type { JudgeState } from '../api/types';

export const STATE_LABEL: Record<JudgeState, string> = {
    done: t('state.done'),
    not_done: t('state.not_done'),
    pending: t('state.pending'),
    rule_missing: t('state.rule_missing'),
};
