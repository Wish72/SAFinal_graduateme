import { useCallback, useEffect, useRef } from 'react';
import { useInView } from './useInView';
import { usePageVisible, usePrefersReducedMotion } from './usePageState';

function seekOne(a: Animation, ms: number) {
    a.currentTime = ms;
}

export type Builder = (root: HTMLElement) => Animation[];

/**
 * 管理一個循環動畫舞台：
 * - 減少動態時不建立動畫（畫面維持靜態完成狀態）
 * - 離開視窗、分頁隱藏、或 paused 時整批暫停
 */
export function useTimelineStage(build: Builder, paused = false) {
    const { ref, inView } = useInView<HTMLDivElement>({ threshold: 0.15 });
    const animsRef = useRef<Animation[]>([]);
    const reduced = usePrefersReducedMotion();
    const visible = usePageVisible();
    const playing = !reduced && inView && visible && !paused;

    useEffect(() => {
        const root = ref.current;
        if (reduced || !root) return;
        const anims = build(root);
        animsRef.current = anims;
        return () => {
            anims.forEach((a) => a.cancel());
            animsRef.current = [];
        };
    }, [reduced, build, ref]);

    useEffect(() => {
        for (const a of animsRef.current) {
            if (playing) a.play();
            else a.pause();
        }
    }, [playing, reduced]);

    /** 整批跳到時間軸的某個時間點（毫秒）。 */
    const seek = useCallback((ms: number) => {
        animsRef.current.forEach((a) => seekOne(a, ms));
    }, []);

    return { ref, animsRef, reduced, playing, seek };
}
