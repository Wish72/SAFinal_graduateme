import Rich from '../i18n/Rich';
import { t } from '../i18n';
import { memo } from 'react';
import {
    BARS,
    BAR_H,
    BAR_PENDING_W,
    BAR_W,
    BAR_X,
    BLOCKS,
    BLOCK_NEW,
    GRID,
    RING,
    RING_C,
    RING_GOAL,
    SQ,
    SQ_N,
    blockRect,
    sqPos,
    type Block,
} from './heroGeo';

const DAYS = [t('dayShort.1'), t('dayShort.2'), t('dayShort.3'), t('dayShort.4'), t('dayShort.5')];

function BlockShape({ b, dataT, isNew }: { b: Block; dataT: string; isNew?: boolean }) {
    const r = blockRect(b);
    const amber = b.tone === 'amber';
    return (
        <g data-t={dataT}>
            <rect
                x={r.x}
                y={r.y}
                width={r.w}
                height={r.h}
                strokeWidth={isNew ? 3 : undefined}
                className={isNew ? 'home-fx-amber home-sk-ink' : amber ? 'home-fx-amber' : 'home-fx-ink'}
            />
            <rect x={r.x + 8} y={r.y + 10} width={34} height={6} className={amber ? 'home-fx-onaccent home-op-55' : 'home-fx-bg home-op-55'} />
            <rect x={r.x + 8} y={r.y + 22} width={22} height={6} className={amber ? 'home-fx-onaccent home-op-55' : 'home-fx-bg home-op-55'} />
        </g>
    );
}

/** 首屏動畫舞台的 SVG 內容。靜態標記，時間軸從外面用 data-t 掛上去，所以用 memo 避免重繪。 */
const HeroSvg = memo(function HeroSvg() {
    const gridW = GRID.cw * GRID.cols;
    const gridH = GRID.rh * GRID.rows;
    const rn = blockRect(BLOCK_NEW);
    return (
        <svg viewBox="0 0 480 400" className="home-hs" aria-hidden="true" focusable="false">
            <defs>
                <pattern id="home-hatch-hero" width="8" height="8" patternUnits="userSpaceOnUse" patternTransform="rotate(45)">
                    <rect width="8" height="8" className="home-fx-pendingbg" />
                    <rect width="4" height="8" className="home-fx-pending" />
                </pattern>
            </defs>

            {/* 第一幕：一格一學分的方塊 */}
            {Array.from({ length: SQ_N }, (_, i) => {
                const p = sqPos(i);
                return <rect key={i} data-t={`sq${i}`} x={p.x} y={p.y} width={SQ} height={SQ} className="home-fx-amber" />;
            })}

            {/* 圓環 */}
            <g data-t="ring">
                <circle cx={RING.cx} cy={RING.cy} r={RING.r} strokeWidth={RING.sw} className="home-nofill home-sk-track" />
                <g transform={`rotate(-90 ${RING.cx} ${RING.cy})`}>
                    <circle
                        data-t="rp"
                        cx={RING.cx}
                        cy={RING.cy}
                        r={RING.r}
                        strokeWidth={RING.sw}
                        strokeDasharray={RING_C}
                        strokeDashoffset={RING_C * (1 - RING_GOAL)}
                        className="home-nofill home-sk-amber"
                    />
                </g>
                <text
                    data-num
                    x={RING.cx}
                    y={RING.cy}
                    textAnchor="middle"
                    dominantBaseline="central"
                    fontSize={56}
                    className="home-svgtext home-num home-fx-ink"
                >
                    86
                </text>
            </g>
            <text data-t="den" x={RING.cx} y={RING.cy + 38} textAnchor="middle" fontSize={15} className="home-svgtext home-fx-muted">
                {t('hero.of128')}
            </text>

            {/* 三條類別橫條 */}
            {BARS.map((b, i) => (
                <g key={b.label} data-t={`bar${i}`}>
                    <text x={BAR_X} y={b.y - 10} fontSize={15} className="home-svgtext home-fx-ink">
                        {b.label}
                    </text>
                    <rect x={BAR_X} y={b.y} width={BAR_W} height={BAR_H} className="home-fx-track" />
                    <rect data-t={`bf${i}`} x={BAR_X} y={b.y} width={b.w} height={BAR_H} className="home-fx-amber" />
                    {i === 2 && (
                        <>
                            <rect data-t="bh" x={BAR_X + b.w} y={b.y} width={BAR_PENDING_W} height={BAR_H} fill="url(#home-hatch-hero)" />
                            <text
                                data-t="bq"
                                x={BAR_X + BAR_W}
                                y={b.y - 10}
                                textAnchor="end"
                                fontSize={15}
                                className="home-svgtext home-fx-pending"
                            >
                                {t('hero.pending')}
                            </text>
                        </>
                    )}
                </g>
            ))}

            {/* 第二幕：週課表 */}
            <g data-t="grid">
                {Array.from({ length: GRID.rows + 1 }, (_, k) => (
                    <path
                        key={`h${k}`}
                        data-t={`gl${k}`}
                        d={`M${GRID.x} ${GRID.y + k * GRID.rh}h${gridW}`}
                        pathLength={1}
                        strokeDasharray={1}
                        strokeDashoffset={0}
                        strokeWidth={1.5}
                        className="home-nofill home-sk-strong"
                    />
                ))}
                {Array.from({ length: GRID.cols + 1 }, (_, k) => (
                    <path
                        key={`v${k}`}
                        data-t={`gl${GRID.rows + 1 + k}`}
                        d={`M${GRID.x + k * GRID.cw} ${GRID.y}v${gridH}`}
                        pathLength={1}
                        strokeDasharray={1}
                        strokeDashoffset={0}
                        strokeWidth={1.5}
                        className="home-nofill home-sk-strong"
                    />
                ))}
                {DAYS.map((d, c) => (
                    <text
                        key={d}
                        data-t={`gh${c}`}
                        x={GRID.x + c * GRID.cw + GRID.cw / 2}
                        y={GRID.y - 10}
                        textAnchor="middle"
                        fontSize={14}
                        className="home-svgtext home-fx-muted"
                    >
                        {d}
                    </text>
                ))}
            </g>

            {BLOCKS.map((b, i) => (
                <BlockShape key={i} b={b} dataT={`blk${i}`} />
            ))}
            <BlockShape b={BLOCK_NEW} dataT="blkN" isNew />
            <circle data-t="rip" cx={rn.cx} cy={rn.cy} r={40} strokeWidth={3} className="home-nofill home-sk-amber" />

            <g data-t="pill">
                <rect x={318} y={24} width={122} height={40} className="home-fx-ink" />
                <g data-t="pulse">
                    <text x={379} y={44} textAnchor="middle" dominantBaseline="central" fontSize={16} className="home-svgtext home-fx-bg">
                        <Rich k="hero.planned" parts={{ n: <tspan data-cnt className="home-num">18</tspan> }} />
                    </text>
                </g>
            </g>
        </svg>
    );
});

export default HeroSvg;
