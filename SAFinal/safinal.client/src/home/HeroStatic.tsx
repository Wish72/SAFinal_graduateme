import { t } from '../i18n';
import { RING_GOAL } from './heroGeo';

/** 減少動態時的靜態合成畫面：圓環填好、課表排好、泡泡展開。 */
const CX = 100;
const CY = 96;
const R = 52;
const C = 2 * Math.PI * R;

const COLS = 5;
const CW = 80;
const RH = 40;
const GX = 40;
const GY = 186;
const blocks = [
    { c: 0, r: 0, tone: 'amber' },
    { c: 1, r: 1, tone: 'ink' },
    { c: 2, r: 0, tone: 'amber', ring: true },
    { c: 3, r: 1, tone: 'ink' },
    { c: 4, r: 0, tone: 'amber' },
] as const;

export default function HeroStatic() {
    return (
        <svg viewBox="0 0 480 400" className="home-hs" aria-hidden="true" focusable="false">
            <defs>
                <pattern id="home-hatch-static" width="8" height="8" patternUnits="userSpaceOnUse" patternTransform="rotate(45)">
                    <rect width="8" height="8" className="home-fx-pendingbg" />
                    <rect width="4" height="8" className="home-fx-pending" />
                </pattern>
            </defs>

            {/* 圓環＋橫條 */}
            <circle cx={CX} cy={CY} r={R} strokeWidth={16} className="home-nofill home-sk-track" />
            <g transform={`rotate(-90 ${CX} ${CY})`}>
                <circle
                    cx={CX}
                    cy={CY}
                    r={R}
                    strokeWidth={16}
                    strokeDasharray={C}
                    strokeDashoffset={C * (1 - RING_GOAL)}
                    className="home-nofill home-sk-amber"
                />
            </g>
            <text x={CX} y={CY - 2} textAnchor="middle" dominantBaseline="central" fontSize={40} className="home-svgtext home-num home-fx-ink">
                86
            </text>
            <text x={CX} y={CY + 26} textAnchor="middle" fontSize={13} className="home-svgtext home-fx-muted">
                {t('hero.of128')}
            </text>
            {[
                { y: 62, label: t('hero.required'), w: 150 },
                { y: 100, label: t('hero.elective'), w: 100 },
                { y: 138, label: t('hero.general'), w: 70 },
            ].map((b, i) => (
                <g key={b.label}>
                    <text x={190} y={b.y - 6} fontSize={13} className="home-svgtext home-fx-ink">
                        {b.label}
                    </text>
                    <rect x={190} y={b.y} width={250} height={12} className="home-fx-track" />
                    <rect x={190} y={b.y} width={b.w} height={12} className="home-fx-amber" />
                    {i === 2 && <rect x={190 + b.w} y={b.y} width={56} height={12} fill="url(#home-hatch-static)" />}
                    {i === 2 && (
                        <text x={440} y={b.y - 6} textAnchor="end" fontSize={13} className="home-svgtext home-fx-pending">
                            {t('hero.pending')}
                        </text>
                    )}
                </g>
            ))}

            {/* 週課表 */}
            {Array.from({ length: 3 }, (_, k) => (
                <path key={`h${k}`} d={`M${GX} ${GY + k * RH}h${CW * COLS}`} strokeWidth={1.5} className="home-nofill home-sk-strong" />
            ))}
            {Array.from({ length: COLS + 1 }, (_, k) => (
                <path key={`v${k}`} d={`M${GX + k * CW} ${GY}v${RH * 2}`} strokeWidth={1.5} className="home-nofill home-sk-strong" />
            ))}
            {blocks.map((b, i) => (
                <rect
                    key={i}
                    x={GX + b.c * CW + 4}
                    y={GY + b.r * RH + 4}
                    width={CW - 8}
                    height={RH - 8}
                    strokeWidth={'ring' in b ? 3 : undefined}
                    className={'ring' in b ? 'home-fx-amber home-sk-ink' : b.tone === 'amber' ? 'home-fx-amber' : 'home-fx-ink'}
                />
            ))}

            {/* 回答泡泡＋條號標籤 */}
            <rect x={40} y={284} width={300} height={62} rx={16} strokeWidth={2.5} className="home-fx-surface home-sk-ink" />
            <rect x={60} y={300} width={230} height={9} className="home-fx-ink" />
            <rect x={60} y={320} width={160} height={9} className="home-fx-strong" />
            <rect x={40} y={354} width={126} height={32} rx={8} strokeWidth={2.5} className="home-fx-amber home-sk-ink" />
            <text x={103} y={370} textAnchor="middle" dominantBaseline="central" fontSize={15} className="home-svgtext home-fx-onaccent">
                {t('hero.cite')}
            </text>
        </svg>
    );
}
