import { t } from '../i18n';
import { createTimeline } from './timeline';
import { useTimelineStage } from './useTimelineStage';

/* 課業諮詢：有出處的回答附條號標籤；查不到的就老實說查不到，標籤是虛線空框。 */

const LOOP = 7000;

function build(root: HTMLElement) {
    return createTimeline(root, LOOP, (T) => {
        T('[data-t="all"]', { o: 1 }).move(6200, 6700, { o: 0 });
        T('[data-t="u1"]', { x: 40, o: 0 }).move(200, 600, { x: 0, o: 1 }, 'out');
        T('[data-t="a1"]', { sx: 0.3, sy: 0.5, o: 0 }).from('0% 0%').move(700, 1100, { sx: 1, sy: 1, o: 1 }, 'out');
        T('[data-t="l1a"]', { sx: 0 }).from('0% 50%').move(1000, 1400, { sx: 1 }, 'out');
        T('[data-t="l1b"]', { sx: 0 }).from('0% 50%').move(1080, 1480, { sx: 1 }, 'out');
        T('[data-t="t1"]', { y: -12, o: 0 }).move(1500, 1900, { y: 0, o: 1 }, 'out');

        T('[data-t="u2"]', { x: 40, o: 0 }).move(3000, 3400, { x: 0, o: 1 }, 'out');
        T('[data-t="a2"]', { sx: 0.3, sy: 0.5, o: 0 }).from('0% 0%').move(3600, 4000, { sx: 1, sy: 1, o: 1 }, 'out');
        T('[data-t="x2"]', { o: 0 }).move(3900, 4200, { o: 1 }, 'out');
        T('[data-t="t2"]', { y: -12, o: 0 }).move(4200, 4600, { y: 0, o: 1 }, 'out');
    });
}

export default function VignetteChat() {
    const { ref } = useTimelineStage(build);
    return (
        <div ref={ref} className="home-vig home-vig-ink">
            <svg viewBox="0 0 320 220" className="home-vsvg" aria-hidden="true" focusable="false">
                <g data-t="all">
                    {/* 第一問：查得到，附條號 */}
                    <g data-t="u1">
                        <rect x={150} y={10} width={162} height={28} rx={14} className="home-fx-ink" />
                        <text x={231} y={24} textAnchor="middle" dominantBaseline="central" fontSize={12} className="home-svgtext home-fx-bg">
                            {t('vig.q1')}
                        </text>
                    </g>
                    <rect data-t="a1" x={8} y={46} width={232} height={46} rx={12} strokeWidth={2} className="home-fx-surface home-sk-ink" />
                    <rect data-t="l1a" x={20} y={58} width={180} height={7} className="home-fx-ink" />
                    <rect data-t="l1b" x={20} y={72} width={120} height={7} className="home-fx-strong" />
                    <g data-t="t1">
                        <rect x={8} y={84} width={108} height={24} rx={6} strokeWidth={2} className="home-fx-amber home-sk-ink" />
                        <text x={62} y={96} textAnchor="middle" dominantBaseline="central" fontSize={12} className="home-svgtext home-fx-onaccent">
                            {t('hero.cite')}
                        </text>
                    </g>

                    {/* 第二問：規定裡沒有，直說查不到 */}
                    <g data-t="u2">
                        <rect x={150} y={124} width={162} height={28} rx={14} className="home-fx-ink" />
                        <text x={231} y={138} textAnchor="middle" dominantBaseline="central" fontSize={12} className="home-svgtext home-fx-bg">
                            {t('vig.q2')}
                        </text>
                    </g>
                    <rect data-t="a2" x={8} y={160} width={232} height={34} rx={12} strokeWidth={2} className="home-fx-surface home-sk-ink" />
                    <text data-t="x2" x={20} y={174} dominantBaseline="central" fontSize={12} className="home-svgtext home-fx-ink">
                        {t('vig.a2')}
                    </text>
                    <g data-t="t2">
                        <rect
                            x={8}
                            y={188}
                            width={108}
                            height={24}
                            rx={6}
                            strokeWidth={2}
                            strokeDasharray="5 4"
                            className="home-fx-surface home-sk-muted"
                        />
                        <text x={62} y={200} textAnchor="middle" dominantBaseline="central" fontSize={12} className="home-svgtext home-fx-muted">
                            {t('vig.noArticle')}
                        </text>
                    </g>
                </g>
            </svg>
        </div>
    );
}
