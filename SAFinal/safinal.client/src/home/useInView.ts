import { useEffect, useRef, useState } from 'react';

interface Options {
    /** true：第一次進入視窗後就不再追蹤（進場動畫用）。 */
    once?: boolean;
    threshold?: number;
    rootMargin?: string;
}

/** 追蹤元素是否在視窗內。state 只在進出視窗時變動，不會每幀更新。 */
export function useInView<T extends Element>({ once = false, threshold = 0.2, rootMargin = '0px' }: Options = {}) {
    const ref = useRef<T>(null);
    const [inView, setInView] = useState(false);

    useEffect(() => {
        const el = ref.current;
        if (!el) return;
        if (typeof IntersectionObserver === 'undefined') {
            // 沒有 IntersectionObserver 的環境：視為一直可見，內容仍可讀。
            const id = requestAnimationFrame(() => setInView(true));
            return () => cancelAnimationFrame(id);
        }
        const io = new IntersectionObserver(
            (entries) => {
                for (const e of entries) {
                    setInView(e.isIntersecting);
                    if (e.isIntersecting && once) io.disconnect();
                }
            },
            { threshold, rootMargin },
        );
        io.observe(el);
        return () => io.disconnect();
    }, [once, threshold, rootMargin]);

    return { ref, inView };
}
