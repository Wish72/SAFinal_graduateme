import { t } from '../i18n';
import { Navigate, Outlet, useLocation } from 'react-router-dom';
import { useAuth } from './authContext';

export default function RequireAuth() {
    const { user, loading } = useAuth();
    const loc = useLocation();

    if (loading) {
        return <div className="ui-page ui-loading" role="status" aria-live="polite">{t('auth.checking')}</div>;
    }
    if (!user) {
        const next = encodeURIComponent(loc.pathname + loc.search + loc.hash);
        return <Navigate to={`/login?next=${next}`} replace />;
    }
    return <Outlet />;
}
