import { useCallback, useEffect, useMemo, useState, type ReactNode } from 'react';
import { ApiError, UNAUTHORIZED_EVENT } from '../api/client';
import { authApi } from '../api/resources';
import type { Me } from '../api/types';
import { AuthContext, type AuthValue } from './authContext';

export default function AuthProvider({ children }: { children: ReactNode }) {
    const [user, setUser] = useState<Me | null>(null);
    const [loading, setLoading] = useState(true);

    const refresh = useCallback(async () => {
        try {
            setUser(await authApi.me());
        } catch (e) {
            // 401＝未登入；其他錯誤（後端沒開）也先當作未登入，頁面各自再顯示錯誤
            if (!(e instanceof ApiError)) throw e;
            setUser(null);
        }
    }, []);

    useEffect(() => {
        let alive = true;
        authApi.me().then(
            me => alive && setUser(me),
            () => alive && setUser(null),
        ).finally(() => alive && setLoading(false));
        return () => {
            alive = false;
        };
    }, []);

    useEffect(() => {
        const onUnauthorized = () => setUser(null);
        window.addEventListener(UNAUTHORIZED_EVENT, onUnauthorized);
        return () => window.removeEventListener(UNAUTHORIZED_EVENT, onUnauthorized);
    }, []);

    const value = useMemo<AuthValue>(() => ({
        user,
        loading,
        setUser,
        refresh,
        login: async (studentNo, password) => {
            const me = await authApi.login(studentNo, password);
            setUser(me);
            return me;
        },
        logout: async () => {
            try {
                await authApi.logout();
            } finally {
                setUser(null);
            }
        },
    }), [user, loading, refresh]);

    return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}
