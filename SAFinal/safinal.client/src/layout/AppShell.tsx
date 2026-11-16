import { useEffect, useRef, useState } from 'react';
import { Link, NavLink, Outlet, useNavigate } from 'react-router-dom';
import { useAuth } from '../auth/authContext';
import ChatWidget from '../chat/ChatWidget';
import { IconChevron, IconMenu, IconX } from '../ui/Icons';
import './shell.css';

const NAV = [
    { to: '/planner', label: '預選排課' },
    { to: '/progress', label: '學分進度' },
    { to: '/enrollments', label: '修課紀錄' },
    { to: '/thresholds', label: '門檻紀錄' },
];

export default function AppShell() {
    const { user, loading, logout } = useAuth();
    const navigate = useNavigate();
    const [menuOpen, setMenuOpen] = useState(false); // 手機選單
    const [userOpen, setUserOpen] = useState(false); // 桌面學號選單
    const userRef = useRef<HTMLDivElement>(null);

    useEffect(() => {
        if (!userOpen) return;
        const onDown = (e: MouseEvent) => {
            if (userRef.current && !userRef.current.contains(e.target as Node)) setUserOpen(false);
        };
        const onKey = (e: KeyboardEvent) => {
            if (e.key === 'Escape') setUserOpen(false);
        };
        document.addEventListener('mousedown', onDown);
        document.addEventListener('keydown', onKey);
        return () => {
            document.removeEventListener('mousedown', onDown);
            document.removeEventListener('keydown', onKey);
        };
    }, [userOpen]);

    function closeAll() {
        setMenuOpen(false);
        setUserOpen(false);
    }

    async function onLogout() {
        closeAll();
        await logout();
        navigate('/');
    }

    return (
        <div className="sh">
            <a className="sh-skip" href="#main">跳到主要內容</a>
            <header className="sh-bar">
                <div className="sh-bar-in">
                    <Link to="/" className="sh-brand" onClick={closeAll}>長庚畢業進度</Link>

                    <button
                        type="button" className="ui-iconbtn sh-toggle"
                        aria-label={menuOpen ? '關閉選單' : '開啟選單'} aria-expanded={menuOpen} aria-controls="sh-menu"
                        onClick={() => setMenuOpen(o => !o)}
                    >
                        {menuOpen ? <IconX /> : <IconMenu />}
                    </button>

                    <div id="sh-menu" className={`sh-menu ${menuOpen ? 'sh-menu--open' : ''}`}>
                        <nav className="sh-nav" aria-label="主要導覽">
                            {NAV.map(n => (
                                <NavLink
                                    key={n.to} to={n.to} onClick={closeAll}
                                    className={({ isActive }) => `sh-link ${isActive ? 'sh-link--on' : ''}`}
                                >
                                    {n.label}
                                </NavLink>
                            ))}
                        </nav>

                        <div className="sh-account">
                            {loading ? null : user ? (
                                <div className="sh-user" ref={userRef}>
                                    <button
                                        type="button" className="sh-user-btn num"
                                        aria-expanded={userOpen} aria-haspopup="true"
                                        onClick={() => setUserOpen(o => !o)}
                                    >
                                        {user.studentNo}
                                        <IconChevron width={16} height={16} />
                                    </button>
                                    <div className="sh-user-label num">{user.studentNo}</div>
                                    <div className={`sh-pop ${userOpen ? 'sh-pop--open' : ''}`}>
                                        <NavLink to="/profile" className="sh-pop-item" onClick={closeAll}>基本資料</NavLink>
                                        <NavLink to="/settings" className="sh-pop-item" onClick={closeAll}>帳號設定</NavLink>
                                        <button type="button" className="sh-pop-item" onClick={onLogout}>登出</button>
                                    </div>
                                </div>
                            ) : (
                                <div className="sh-auth">
                                    <Link to="/login" className="ui-btn ui-btn--secondary ui-btn--sm" onClick={closeAll}>登入</Link>
                                    <Link to="/register" className="ui-btn ui-btn--primary ui-btn--sm" onClick={closeAll}>註冊</Link>
                                </div>
                            )}
                        </div>
                    </div>
                </div>
            </header>
            <main id="main" className="sh-main">
                <Outlet />
            </main>
            <ChatWidget />
        </div>
    );
}
