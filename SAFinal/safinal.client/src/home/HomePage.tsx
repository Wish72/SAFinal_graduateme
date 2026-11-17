import { t } from '../i18n';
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
    { n: 128, unit: t('home.stat.credits.unit'), label: t('home.stat.credits.label') },
    { n: 22, unit: t('home.stat.curricula.unit'), label: t('home.stat.curricula.label') },
    { n: 2090, unit: t('home.stat.sections.unit'), label: t('home.stat.sections.label') },
    { n: 89, unit: t('home.stat.articles.unit'), label: t('home.stat.articles.label') },
];

function Stats() {
    const { ref, inView } = useInView<HTMLElement>({ once: true, threshold: 0.2 });
    return (
        <section ref={ref} className={`home-stats${inView ? ' is-in' : ''}`} aria-label={t('home.stats.aria')}>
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
                <p className="home-stat-src">{t('home.stats.src')}</p>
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
                        <p className="home-kicker">{t('home.kicker')}</p>
                        <h1 id="home-h1" className="home-title">
                            <span className="home-title-l">{t('home.title1')}</span>
                            <span className="home-title-l home-title-hi">{t('home.title2')}</span>
                        </h1>
                        <p className="home-sub">
                            {t('home.lede')}
                        </p>
                        <div className="home-cta">
                            <Link to="/progress" className="home-btn home-btn-primary">
                                {t('home.cta1')}
                            </Link>
                            <Link to="/planner" className="home-btn home-btn-ghost">
                                {t('home.cta2')}
                            </Link>
                        </div>
                    </div>
                    <HeroStage />
                </div>
            </section>

            <Feature
                variant="a"
                id="home-progress"
                title={t('home.f1.title')}
                lead={t('home.f1.lead')}
                points={[t('home.f1.p1'), t('home.f1.p2')]}
                vignette={<VignetteProgress />}
                cta={{ to: '/progress', label: t('home.f1.cta') }}
                note={t('home.f1.note')}
            />

            <Feature
                variant="b"
                id="home-planner"
                title={t('home.f2.title')}
                lead={t('home.f2.lead')}
                points={[t('home.f2.p1'), t('home.f2.p2')]}
                vignette={<VignettePlanner />}
                cta={{ to: '/planner', label: t('home.f2.cta') }}
            />

            <Feature
                variant="c"
                id="home-chat"
                title={t('home.f3.title')}
                lead={t('home.f3.lead')}
                points={[t('home.f3.p1'), t('home.f3.p2')]}
                vignette={<VignetteChat />}
            />

            <Stats />

            <footer className="home-foot">
                <div className="home-wrap">
                    <p className="home-foot-main">{t('home.foot1')}</p>
                    <p className="home-foot-sub">{t('home.foot2')}</p>
                </div>
            </footer>
        </main>
    );
}
