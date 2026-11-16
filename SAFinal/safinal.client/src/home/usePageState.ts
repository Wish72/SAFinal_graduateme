import { useSyncExternalStore } from 'react';

function subscribeReduced(cb: () => void) {
    const mq = window.matchMedia('(prefers-reduced-motion: reduce)');
    mq.addEventListener('change', cb);
    return () => mq.removeEventListener('change', cb);
}
const getReduced = () => window.matchMedia('(prefers-reduced-motion: reduce)').matches;

/** 使用者是否要求減少動態。 */
export function usePrefersReducedMotion() {
    return useSyncExternalStore(subscribeReduced, getReduced, () => false);
}

function subscribeVisible(cb: () => void) {
    document.addEventListener('visibilitychange', cb);
    return () => document.removeEventListener('visibilitychange', cb);
}
const getVisible = () => document.visibilityState !== 'hidden';

/** 分頁是否可見。 */
export function usePageVisible() {
    return useSyncExternalStore(subscribeVisible, getVisible, () => true);
}
