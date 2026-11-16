import { createContext, useContext } from 'react';
import type { Me } from '../api/types';

export interface AuthValue {
    user: Me | null;
    loading: boolean;
    login: (studentNo: string, password: string) => Promise<Me>;
    logout: () => Promise<void>;
    refresh: () => Promise<void>;
    setUser: (u: Me | null) => void;
}

export const AuthContext = createContext<AuthValue | null>(null);

export function useAuth(): AuthValue {
    const v = useContext(AuthContext);
    if (!v) throw new Error('useAuth 必須在 AuthProvider 內使用');
    return v;
}
