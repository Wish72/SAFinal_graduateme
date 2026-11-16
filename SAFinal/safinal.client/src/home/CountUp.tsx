import { useLayoutEffect, useRef } from 'react';
import { useInView } from './useInView';
import { usePrefersReducedMotion } from './usePageState';

interface Props {
    to: number;
    duration?: number;
}

const fmt = (n: number) => n.toLocaleString('en-US');

/** 進入視窗時從 0 滾到定值。直接改 textContent，不走 React state。減少動態時直接顯示定值。 */
export default function CountUp({ to, duration = 1400 }: Props) {
    const { ref, inView } = useInView<HTMLSpanElement>({ once: true, threshold: 0.6 });
    const reduced = usePrefersReducedMotion();
    const textRef = useRef<HTMLSpanElement>(null);

    useLayoutEffect(() => {
        const el = textRef.current;
        if (!el) return;
        if (reduced) {
            el.textContent = fmt(to);
            return;
        }
        el.textContent = '0';
        if (!inView) return;
        let raf = 0;
        const start = performance.now();
        const frame = (now: number) => {
            const p = Math.min(1, (now - start) / duration);
            const eased = 1 - Math.pow(1 - p, 4);
            el.textContent = fmt(Math.round(to * eased));
            if (p < 1) raf = requestAnimationFrame(frame);
        };
        raf = requestAnimationFrame(frame);
        return () => cancelAnimationFrame(raf);
    }, [reduced, inView, to, duration]);

    return (
        <span ref={ref} className="home-countup">
            <span className="home-sr">{fmt(to)}</span>
            <span ref={textRef} aria-hidden="true" />
        </span>
    );
}
