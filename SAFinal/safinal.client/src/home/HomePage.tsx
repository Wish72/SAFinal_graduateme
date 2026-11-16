import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import CountUp from './CountUp';
import HeroStage from './HeroStage';
import VignetteChat from './VignetteChat';
import VignettePlanner from './VignettePlanner';
import VignetteProgress from './VignetteProgress';
import { useInView } from './useInView';
import './home.css';

interface FeatureProps {
    variant: 'a' | 'b' | 'c';
    id: string;
    title: string;
    lead: string;
    points: string[];
    vignette: ReactNode;
    cta?: { to: string; label: string };
    note?: string;
}

/** 功能段落：版面隨 variant 左右交錯、底色不同；捲進視窗時才進場。 */
function Feature({ variant, id, title, lead, points, vignette, cta, note }: FeatureProps) {
    const { ref, inView } = useInView<HTMLElement>({ once: true, threshold: 0.15 });
    return (
        <section ref={ref} id={id} className={`home-feat home-feat-${variant}${inView ? ' is-in' : ''}`} aria-labelledby={`${id}-h`}>
            <div className="home-wrap home-feat-grid">
                <div className="home-feat-text">
                    <h2 id={`${id}-h`} className="home-feat-h home-rv" style={{ ['--i' as string]: 0 }}>
                        {title}
                    </h2>
                    <p className="home-feat-lead home-rv" style={{ ['--i' as string]: 1 }}>
                        {lead}
                    </p>
                    <ul className="home-points">
                        {points.map((p, i) => (
                            <li key={p} className="home-rv" style={{ ['--i' as string]: 2 + i }}>
                                {p}
                            </li>
                        ))}
                    </ul>
                    {cta && (
                        <Link to={cta.to} className="home-link home-rv" style={{ ['--i' as string]: 2 + points.length }}>
                            {cta.label}
                            <span aria-hidden="true" className="home-link-arrow">
                                →
                            </span>
                        </Link>
                    )}
                    {note && (
                        <p className="home-feat-note home-rv" style={{ ['--i' as string]: 2 + points.length }}>
                            {note}
                        </p>
                    )}
                </div>
                <div className="home-feat-art home-rv" style={{ ['--i' as string]: 1 }}>
                    {vignette}
                </div>
            </div>
        </section>
    );
}

const STATS = [
    { n: 128, unit: '學分', label: '畢業總學分' },
    { n: 22, unit: '個', label: '學系／學制科目表' },
    { n: 2090, unit: '班', label: '115-1 開課班級' },
    { n: 89, unit: '條', label: '三份法規條文' },
];

function Stats() {
    const { ref, inView } = useInView<HTMLElement>({ once: true, threshold: 0.2 });
    return (
        <section ref={ref} className={`home-stats${inView ? ' is-in' : ''}`} aria-label="資料來源">
            <div className="home-wrap">
                <ul className="home-stat-list">
                    {STATS.map((s, i) => (
                        <li key={s.label} className="home-stat home-rv" style={{ ['--i' as string]: i }}>
                            <div className="home-stat-n num">
                                <CountUp to={s.n} />
                                <span className="home-stat-unit">{s.unit}</span>
                            </div>
                            <div className="home-stat-l">{s.label}</div>
                        </li>
                    ))}
                </ul>
                <p className="home-stat-src">資料來自學校公開的科目表、課程查詢與法規，沒有另外加工或估算。</p>
            </div>
        </section>
    );
}

export default function HomePage() {
    return (
        <main className="home">
            <section className="home-hero" aria-labelledby="home-h1">
                <div className="home-wrap home-hero-grid">
                    <div className="home-hero-copy">
                        <p className="home-kicker">長庚大學 大學部畢業學分試算</p>
                        <h1 id="home-h1" className="home-title">
                            <span className="home-title-l">離畢業，</span>
                            <span className="home-title-l home-title-hi">還差多少？</span>
                        </h1>
                        <p className="home-sub">
                            填好修課紀錄，依入學年度的科目表算出每一類學分、每一門必修的進度。資訊不夠的項目，標成「待確認」，不亂猜。
                        </p>
                        <div className="home-cta">
                            <Link to="/progress" className="home-btn home-btn-primary">
                                查看我的畢業進度
                            </Link>
                            <Link to="/planner" className="home-btn home-btn-ghost">
                                先排排看下學期
                            </Link>
                        </div>
                    </div>
                    <HeroStage />
                </div>
            </section>

            <Feature
                variant="a"
                id="home-progress"
                title="待確認，就說待確認"
                lead="資訊不足的項目不會被硬算成已修，也不會被當成沒修。每一類學分都拆成「要求、已確認、尚缺、待確認」，逐門必修也各有狀態。"
                points={['依入學年度套用對應的必選修科目表', '已收錄 22 個學系／學制，畢業門檻一併列出']}
                vignette={<VignetteProgress />}
                cta={{ to: '/progress', label: '填修課紀錄，看畢業進度' }}
                note="需要登入。"
            />

            <Feature
                variant="b"
                id="home-planner"
                title="衝堂，直接換"
                lead="把課從清單拖進週課表。撞到同一時段，新的會直接換掉舊的，已選學分即時加總。換錯了，按一下復原。"
                points={['最新學期 115-1，共 2,090 個開課班級', '預選結果只存在你的瀏覽器，不用登入']}
                vignette={<VignettePlanner />}
                cta={{ to: '/planner', label: '去排下學期的課表' }}
            />

            <Feature
                variant="c"
                id="home-chat"
                title="每個答案，都有條號"
                lead="課業諮詢依學則、選課實施辦法、抵免學分辦法回答，每則回答附上條號出處。規定裡查不到的，就直接說查不到。"
                points={['三份法規，共 89 條', '不用登入，頁面右下角的對話按鈕就能開始問']}
                vignette={<VignetteChat />}
            />

            <Stats />

            <footer className="home-foot">
                <div className="home-wrap">
                    <p className="home-foot-main">試算結果僅供參考，正式畢業資格由學校審核。</p>
                    <p className="home-foot-sub">不串接校務系統，資料由你自己填寫。</p>
                </div>
            </footer>
        </main>
    );
}
