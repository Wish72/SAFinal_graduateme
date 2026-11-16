import { Navigate, Outlet, useLocation } from 'react-router-dom';
import { useAuth } from './authContext';

export default function RequireAuth() {
    const { user, loading } = useAuth();
    const loc = useLocation();

    if (loading) {
        return <div className="ui-page ui-loading" role="status" aria-live="polite">確認登入狀態中…</div>;
    }
    if (!user) {
        const next = encodeURIComponent(loc.pathname + loc.search + loc.hash);
        return <Navigate to={`/login?next=${next}`} replace />;
    }
    return <Outlet />;
}
