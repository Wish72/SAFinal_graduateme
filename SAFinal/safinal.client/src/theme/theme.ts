import { useSyncExternalStore } from 'react';

/** 主題選擇（design D1）：light／dark 寫在 <html data-theme>，system 不設屬性，交給 CSS 的 color-scheme 跟隨系統。 */
export type Theme = 'light' | 'dark' | 'system';

export const THEME_KEY = 'safinal.theme';
const listeners = new Set<() => void>();

function read(): Theme {
    try {
        const v = localStorage.getItem(THEME_KEY);
        return v === 'light' || v === 'dark' ? v : 'system';
    } catch {
        return 'system';
    }
}

let current: Theme = read();

function apply(theme: Theme) {
    const root = document.documentElement;
    if (theme === 'system') delete root.dataset.theme;
    else root.dataset.theme = theme;
}

export function setTheme(theme: Theme) {
    current = theme;
    try {
        localStorage.setItem(THEME_KEY, theme);
    } catch {
        // 無法寫入（隱私模式等）：這次瀏覽仍套用
    }
    apply(theme);
    listeners.forEach(l => l());
}

function subscribe(l: () => void) {
    listeners.add(l);
    return () => {
        listeners.delete(l);
    };
}

export function useTheme(): Theme {
    return useSyncExternalStore(subscribe, () => current);
}
