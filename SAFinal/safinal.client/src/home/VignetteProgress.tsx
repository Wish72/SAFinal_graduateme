import { t } from '../i18n';
import { createTimeline } from './timeline';
import { useTimelineStage } from './useTimelineStage';

/* 畢業進度：已確認的弧線長出來，資訊不足的那段是斜紋「待確認」，不被硬算成已修或沒修。 */

const LOOP = 6000;
const CX = 78;
const CY = 104;
const R = 46;
const SW = 16;
const C = 2 * Math.PI * R;
const CONFIRMED = 0.58;
const PENDING_END = 0.75;

function arc(a0: number, a1: number) {
    const p = (a: number) => {
        const rad = (a * Math.PI) / 180;
        return `${(CX + R * Math.cos(rad)).toFixed(2)} ${(CY + R * Math.sin(rad)).toFixed(2)}`;
    };
    const s = -90 + a0 * 360;
    const e = -90 + a1 * 360;
    return `M${p(s)}A${R} ${R} 0 ${e - s > 180 ? 1 : 0} 1 ${p(e)}`;
}

const ROWS = [
    { label: t('vig.done'), cls: 'done' },
    { label: t('vig.done'), cls: 'done' },
    { label: t('hero.pending'), cls: 'pending' },
    { label: t('vig.missing'), cls: 'notdone' },
] as const;

function build(root: HTMLElement) {
    return createTimeline(root, LOOP, (T) => {
        T('[data-t="all"]', { o: 1 }).move(5200, 5700, { o: 0 });
        T('[data-t="rg"]', { o: 0, s: 0.8 }).move(200, 700, { o: 1, s: 1 }, 'out');
        T('[data-t="ra"]', { d: C }).move(400, 1500, { d: C * (1 - CONFIRMED) }, 'out');
        T('[data-t="rpd"]', { o: 0 }).move(1500, 1800, { o: 1 }, 'out');
        T('[data-t="lg"]', { o: 0 }).move(1800, 2100, { o: 1 }, 'out');
        ROWS.forEach((_, i) => {
            T(`[data-t="r${i}"]`, { x: 20, o: 0 }).move(200 + i * 70, 560 + i * 70, { x: 0, o: 1 }, 'out');
            T(`[data-t="c${i}"]`, { x: 10, o: 0 }).move(2000 + i * 450, 2300 + i * 450, { x: 0, o: 1 }, 'out');
        });
    });
}

export default function VignetteProgress() {
    const { ref } = useTimelineStage(build);
    return (
        <div ref={ref} className="home-vig home-vig-amber">
            <svg viewBox="0 0 320 220" className="home-vsvg" aria-hidden="true" focusable="false">
                <defs>
                    <pattern id="home-hatch-vp" width="8" height="8" patternUnits="userSpaceOnUse" patternTransform="rotate(45)">
                        <rect width="8" height="8" className="home-fx-pendingbg" />
                        <rect width="3.5" height="8" className="home-fx-pending" />
                    </pattern>
                </defs>
                <g data-t="all">
                    <g data-t="rg">
                        <circle cx={CX} cy={CY} r={R} strokeWidth={SW} className="home-nofill home-sk-track" />
                        <g transform={`rotate(-90 ${CX} ${CY})`}>
                            <circle
                                data-t="ra"
                                cx={CX}
                                cy={CY}
                                r={R}
                                strokeWidth={SW}
                                strokeDasharray={C}
                                strokeDashoffset={C * (1 - CONFIRMED)}
                                className="home-nofill home-sk-amber"
                            />
                        </g>
                        <path data-t="rpd" d={arc(CONFIRMED, PENDING_END)} strokeWidth={SW} strokeDasharray="4 4" className="home-nofill home-sk-pending" />
                    </g>
                    <g data-t="lg">
                        <rect x={26} y={176} width={12} height={12} className="home-fx-amber" />
                        <text x={44} y={187} fontSize={12} className="home-svgtext home-fx-ink">
                            {t('vig.confirmed')}
                        </text>
                        <rect x={96} y={176} width={12} height={12} fill="url(#home-hatch-vp)" />
                        <text x={114} y={187} fontSize={12} className="home-svgtext home-fx-pending">
                            {t('hero.pending')}
                        </text>
                    </g>
                    {ROWS.map((r, i) => {
                        const y = 24 + i * 42;
                        return (
                            <g key={i}>
                                <g data-t={`r${i}`}>
                                    <rect x={152} y={y + 6} width={[34, 28, 36, 30][i]} height={7} className="home-fx-strong" />
                                    <rect x={152} y={y + 17} width={[20, 24, 16, 22][i]} height={7} className="home-fx-track" />
                                    <rect x={196} y={y} width={112} height={28} rx={6} className="home-fx-track" opacity={0.5} />
                                </g>
                                <g data-t={`c${i}`}>
                                    <rect x={196} y={y} width={112} height={28} rx={6} className={`home-chip-${r.cls}`} />
                                    {r.cls === 'pending' && <rect x={206} y={y + 8} width={12} height={12} fill="url(#home-hatch-vp)" />}
                                    <text
                                        x={r.cls === 'pending' ? 260 : 252}
                                        y={y + 14}
                                        textAnchor="middle"
                                        dominantBaseline="central"
                                        fontSize={13}
                                        className={`home-svgtext home-chiptext-${r.cls}`}
                                    >
                                        {r.label}
                                    </text>
                                </g>
                            </g>
                        );
                    })}
                </g>
            </svg>
        </div>
    );
}
