import { lang, t } from '../i18n';

export class ApiError extends Error {
    status: number;
    code?: string;
    errors?: Record<string, string>;
    constructor(status: number, message: string, code?: string, errors?: Record<string, string>) {
        super(message);
        this.name = 'ApiError';
        this.status = status;
        this.code = code;
        this.errors = errors;
    }
}

/** 已登入狀態遇到 401 時通知 AuthProvider 清掉登入者 */
export const UNAUTHORIZED_EVENT = 'safinal:unauthorized';

const AUTH_QUIET = ['/api/auth/login', '/api/auth/me', '/api/auth/register', '/api/auth/resend', '/api/auth/verify'];

export async function api<T = void>(method: string, path: string, body?: unknown): Promise<T> {
    let res: Response;
    try {
        res = await fetch(path, {
            method,
            credentials: 'include',
            headers: {
                Accept: 'application/json',
                'Accept-Language': lang,
                ...(body !== undefined ? { 'Content-Type': 'application/json' } : {}),
            },
            body: body !== undefined ? JSON.stringify(body) : undefined,
        });
    } catch {
        throw new ApiError(0, t('api.offline'));
    }

    let data: unknown = null;
    if (res.status !== 204) {
        const text = await res.text();
        if (text) {
            try {
                data = JSON.parse(text);
            } catch {
                data = null;
            }
        }
    }

    if (!res.ok) {
        if (res.status === 401 && !AUTH_QUIET.includes(path)) {
            window.dispatchEvent(new Event(UNAUTHORIZED_EVENT));
        }
        const d = (data ?? {}) as { message?: string; code?: string; errors?: Record<string, string> };
        throw new ApiError(res.status, d.message || defaultMessage(res.status), d.code, d.errors);
    }
    return data as T;
}

function defaultMessage(status: number): string {
    if (status === 401) return t('api.401');
    if (status === 403) return t('api.403');
    if (status === 404) return t('api.404');
    if (status === 429) return t('api.429');
    if (status >= 500) return t('api.500');
    return t('api.failed');
}

export const get = <T>(path: string) => api<T>('GET', path);
export const post = <T = void>(path: string, body?: unknown) => api<T>('POST', path, body);
export const put = <T>(path: string, body: unknown) => api<T>('PUT', path, body);
export const del = <T = void>(path: string, body?: unknown) => api<T>('DELETE', path, body);

/** 後端欄位錯誤的鍵可能是 camelCase、PascalCase 或帶前綴（custom.name），用結尾比對 */
export function fieldError(errors: Record<string, string> | undefined, ...names: string[]): string | undefined {
    if (!errors) return undefined;
    for (const [k, v] of Object.entries(errors)) {
        const key = k.toLowerCase();
        if (names.some(n => key === n.toLowerCase() || key.endsWith('.' + n.toLowerCase()))) return v;
    }
    return undefined;
}
