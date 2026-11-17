import { t } from '../i18n';
import { createTimeline } from './timeline';
import { useTimelineStage } from './useTimelineStage';

/* 預選排課：新課落下 → 衝堂的舊課被換掉 → 按「復原」舊課回來。整個畫面框在瀏覽器視窗裡，表示資料只在本機。 */

const LOOP = 6000;
const X0 = 20;
const Y0 = 42;
const CW = 70;
const RH = 42;

const cell = (c: number, r: number) => ({ x: X0 + c * CW + 4, y: Y0 + r * RH + 4, w: CW - 8, h: RH - 8 });
const BLOCKS = [
    { id: 'a', c: 0, r: 0, tone: 'amber', from: -1 },
    { id: 'c', c: 1, r: 0, tone: 'ink', from: -1 },
    { id: 'd', c: 3, r: 2, tone: 'amber', from: 1 },
    { id: 'b', c: 2, r: 1, tone: 'ink', from: 1 }, // 被置換的舊課
] as const;
const NEW = cell(2, 1);

function build(root: HTMLElement) {
    return createTimeline(root, LOOP, (T) => {
        T('[data-t="all"]', { o: 1 }).move(5400, 5900, { o: 0 });
        for (let j = 0; j < 9; j++) T(`[data-t="l${j}"]`, { d: 1 }).move(100 + j * 40, 500 + j * 40, { d: 0 }, 'out');
        BLOCKS.forEach((b, i) => {
            const s = 450 + i * 70;
            const tr = T(`[data-t="b-${b.id}"]`, { x: b.from * 200, o: 0 })
                .set(s, { o: 1 })
                .move(s, s + 450, { x: 0 }, 'out');
            if (b.id === 'b') tr.move(2300, 2750, { x: 90, o: 0 }).move(3950, 4450, { x: 0, o: 1 }, 'out');
        });
        T('[data-t="new"]', { y: -120, o: 0 })
            .set(1900, { o: 1 })
            .move(1900, 2350, { y: 0 }, 'out')
            .move(3900, 4300, { y: -120, o: 0 });
        T('[data-t="rip"]', { s: 0.5, o: 0 }).set(2350, { o: 0.9 }).move(2350, 2800, { s: 1.5, o: 0 }, 'out');
        T('[data-t="tag"]', { y: 6, o: 0 }).move(2500, 2800, { y: 0, o: 1 }, 'out').move(3900, 4100, { o: 0 });
        T('[data-t="undo"]', { o: 0.4, s: 1 })
            .move(2800, 3100, { o: 1 }, 'out')
            .move(3700, 3800, { s: 0.92 }, 'out')
            .move(3800, 3950, { s: 1 });
    });
}

export default function VignettePlanner() {
    const { ref } = useTimelineStage(build);
    const lines = [
        ...Array.from({ length: 4 }, (_, k) => `M${X0} ${Y0 + k * RH}h${CW * 4}`),
        ...Array.from({ length: 5 }, (_, k) => `M${X0 + k * CW} ${Y0}v${RH * 3}`),
    ];
    return (
        <div ref={ref} className="home-vig home-vig-ink">
            <svg viewBox="0 0 320 220" className="home-vsvg" aria-hidden="true" focusable="false">
                {/* 瀏覽器視窗 */}
                <rect x={2} y={2} width={316} height={216} rx={10} strokeWidth={2} className="home-fx-surface home-sk-strong" />
                <path d="M2 30h316" strokeWidth={2} className="home-nofill home-sk-strong" />
                {[18, 30, 42].map((x) => (
                    <circle key={x} cx={x} cy={16} r={3.5} className="home-fx-strong" />
                ))}
                <text x={304} y={17} textAnchor="end" dominantBaseline="central" fontSize={12} className="home-svgtext home-fx-muted">
                    {t('vig.browserOnly')}
                </text>

                <g data-t="all">
                    {lines.map((d, j) => (
                        <path
                            key={j}
                            data-t={`l${j}`}
                            d={d}
                            pathLength={1}
                            strokeDasharray={1}
                            strokeDashoffset={0}
                            strokeWidth={1.5}
                            className="home-nofill home-sk-strong"
                        />
                    ))}
                    {BLOCKS.map((b) => {
                        const r = cell(b.c, b.r);
                        return (
                            <g key={b.id} data-t={`b-${b.id}`} opacity={b.id === 'b' ? 0 : undefined}>
                                <rect x={r.x} y={r.y} width={r.w} height={r.h} className={b.tone === 'amber' ? 'home-fx-amber' : 'home-fx-ink'} />
                                <rect
                                    x={r.x + 7}
                                    y={r.y + 9}
                                    width={26}
                                    height={5}
                                    className={b.tone === 'amber' ? 'home-fx-onaccent home-op-55' : 'home-fx-bg home-op-55'}
                                />
                                <rect
                                    x={r.x + 7}
                                    y={r.y + 19}
                                    width={16}
                                    height={5}
                                    className={b.tone === 'amber' ? 'home-fx-onaccent home-op-55' : 'home-fx-bg home-op-55'}
                                />
                            </g>
                        );
                    })}
                    <g data-t="new">
                        <rect x={NEW.x} y={NEW.y} width={NEW.w} height={NEW.h} strokeWidth={3} className="home-fx-amber home-sk-ink" />
                        <rect x={NEW.x + 7} y={NEW.y + 9} width={26} height={5} className="home-fx-onaccent home-op-55" />
                        <rect x={NEW.x + 7} y={NEW.y + 19} width={16} height={5} className="home-fx-onaccent home-op-55" />
                    </g>
                    <circle data-t="rip" cx={NEW.x + NEW.w / 2} cy={NEW.y + NEW.h / 2} r={26} strokeWidth={3} className="home-nofill home-sk-amber" opacity={0} />

                    <g data-t="tag">
                        <rect x={20} y={180} width={96} height={26} rx={6} className="home-chip-done" />
                        <text x={68} y={193} textAnchor="middle" dominantBaseline="central" fontSize={13} className="home-svgtext home-chiptext-done">
                            {t('vig.swapped')}
                        </text>
                    </g>
                    <g data-t="undo">
                        <rect x={236} y={180} width={64} height={26} rx={6} strokeWidth={2} className="home-fx-surface home-sk-ink" />
                        <text x={268} y={193} textAnchor="middle" dominantBaseline="central" fontSize={13} className="home-svgtext home-fx-ink">
                            {t('tt.undo')}
                        </text>
                    </g>
                </g>
            </svg>
        </div>
    );
}
