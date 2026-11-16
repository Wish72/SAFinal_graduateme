import type { JudgeState } from '../api/types';
import { STATE_LABEL } from './stateLabel';
import { IconCheck, IconClock, IconDash, IconX } from './Icons';


type Tone = JudgeState;

export default function StatusBadge({ state, label }: { state: Tone; label?: string }) {
    const Icon = state === 'done' ? IconCheck : state === 'not_done' ? IconX : state === 'pending' ? IconClock : IconDash;
    return (
        <span className={`ui-badge ui-badge--${state}`}>
            <Icon width={14} height={14} />
            {label ?? STATE_LABEL[state]}
        </span>
    );
}
