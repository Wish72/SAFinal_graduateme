import { useCallback, useEffect, useState } from 'react';
import HeroStatic from './HeroStatic';
import HeroSvg from './HeroSvg';
import { CREDIT_STEPS, LOOP, RING_C, SCENE_START } from './heroGeo';
import { buildHero } from './heroTimeline';
import { usePrefersReducedMotion } from './usePageState';
import { useTimelineStage } from './useTimelineStage';

const SCENES = [
    { name: '學分', detail: '方塊堆成圓環，數字從 0 跳到 86，旁邊三條類別橫條長出來' },
    { name: '排課', detail: '圓環縮成徽章，週課表畫出來，色塊卡位，新色塊直接置換舊色塊' },
    { name: '諮詢', detail: '色塊收成對話泡泡，回答展開，底下滑出條號標籤' },
] as const;
const SCENE_END = [SCENE_START[1], SCENE_START[2], LOOP];

const LABEL =
    '示意動畫，分三幕：第一幕，方塊堆疊成圓環，顯示已確認 86 學分、畢業需要 128 學分，其中一類標示待確認；' +
    '第二幕，週課表排入課程色塊，新色塊直接置換衝堂的舊色塊，學分即時加總；' +
    '第三幕，對話泡泡回答問題，並附上條號出處「學則 第13條」。';

/** 只在不減少動態時使用的舞台：時間軸由 WAAPI 播放，數字用 rAF 直接寫 textContent。 */
function LiveStage() {
    const [userPaused, setUserPaused] = useState(false);
    const [scene, setScene] = useState(0);
    const { ref, animsRef, playing, seek } = useTimelineStage(buildHero, userPaused);

    /** 讀主時間軸目前的時間，更新數字與幕標記。不觸發整頁重繪（只有換幕時 setState）。 */
    const tick = useCallback(() => {
        const root = ref.current;
        const master = animsRef.current[0];
        if (!root || !master) return;
        const raw = master.currentTime;
        const t = (typeof raw === 'number' ? raw : 0) % LOOP;

        // 圓環中央：跟著描邊進度走，所以數字與圓弧永遠一致
        const numEl = root.querySelector('[data-num]');
        const rp = root.querySelector('[data-t="rp"]');
        if (numEl && rp) {
            let n = 0;
            if (t >= 2700 && t < 10500) {
                if (t < 4100) {
                    const off = parseFloat(getComputedStyle(rp).strokeDashoffset);
                    n = Math.max(0, Math.min(86, Math.round((1 - off / RING_C) * 128)));
                } else n = 86;
            }
            const s = String(n);
            if (numEl.textContent !== s) numEl.textContent = s;
        }

        // 角落預選學分
        const cnt = root.querySelector('[data-cnt]');
        if (cnt) {
            let v = 0;
            if (t < 10500) for (const [at, val] of CREDIT_STEPS) if (t >= at) v = val;
            const s = String(v);
            if (cnt.textContent !== s) cnt.textContent = s;
        }

        const sc = t < SCENE_START[1] ? 0 : t < SCENE_START[2] ? 1 : 2;
        root.querySelectorAll<HTMLElement>('[data-mark-fill]').forEach((el, k) => {
            const p = k < sc ? 1 : k === sc ? (t - SCENE_START[k]) / (SCENE_END[k] - SCENE_START[k]) : 0;
            el.style.transform = `scaleX(${Math.max(0, Math.min(1, p)).toFixed(3)})`;
        });
        setScene(sc);
    }, [ref, animsRef]);

    useEffect(() => {
        if (!playing) {
            tick();
            return;
        }
        let raf = 0;
        const loop = () => {
            tick();
            raf = requestAnimationFrame(loop);
        };
        raf = requestAnimationFrame(loop);
        return () => cancelAnimationFrame(raf);
    }, [playing, tick]);

    const jump = (i: number) => {
        seek(SCENE_START[i]);
        tick();
    };

    return (
        <div ref={ref} className="home-stagewrap">
            <div className="home-stage" role="img" aria-label={LABEL}>
                <HeroSvg />
            </div>
            <div className="home-controls">
                <div className="home-marks" role="group" aria-label="跳到動畫的某一幕">
                    {SCENES.map((s, i) => (
                        <button
                            key={s.name}
                            type="button"
                            className="home-mark"
                            aria-current={scene === i ? 'step' : undefined}
                            aria-label={`第 ${i + 1} 幕：${s.name}`}
                            title={s.detail}
                            onClick={() => jump(i)}
                        >
                            <span className="home-mark-fill" data-mark-fill aria-hidden="true" />
                            <span className="home-mark-idx num" aria-hidden="true">
                                {i + 1}
                            </span>
                            <span className="home-mark-name">{s.name}</span>
                        </button>
                    ))}
                </div>
                <button
                    type="button"
                    className="home-pause"
                    aria-label={userPaused ? '播放動畫' : '暫停動畫'}
                    aria-pressed={userPaused}
                    onClick={() => setUserPaused((v) => !v)}
                >
                    <svg viewBox="0 0 20 20" width="20" height="20" aria-hidden="true" focusable="false">
                        {userPaused ? (
                            <path d="M6 3.5v13l11-6.5z" fill="currentColor" />
                        ) : (
                            <>
                                <rect x="4.5" y="3.5" width="4" height="13" fill="currentColor" />
                                <rect x="11.5" y="3.5" width="4" height="13" fill="currentColor" />
                            </>
                        )}
                    </svg>
                </button>
            </div>
        </div>
    );
}

function StaticStage() {
    return (
        <div className="home-stagewrap">
            <div className="home-stage" role="img" aria-label={LABEL}>
                <HeroStatic />
            </div>
        </div>
    );
}

export default function HeroStage() {
    const reduced = usePrefersReducedMotion();
    return reduced ? <StaticStage /> : <LiveStage />;
}
