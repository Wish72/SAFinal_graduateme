import en from './en';
import zh, { type Messages } from './zh-TW';

/**
 * 介面語言（design D2）。語言在載入時決定一次，切換時存檔並重新載入頁面：
 * 後端文字（學分原因、類別名稱、錯誤訊息）要用新語言重新取得，模組層級的標籤常數也能直接用 t()。
 * 預選排課的課表存在 localStorage，重新載入後內容不變。
 */
export type Lang = 'zh-TW' | 'en';
export type MsgKey = keyof Messages;

export const LANG_KEY = 'safinal.lang';

function detect(): Lang {
    try {
        const v = localStorage.getItem(LANG_KEY);
        if (v === 'zh-TW' || v === 'en') return v;
    } catch {
        // 讀不到就依瀏覽器語言
    }
    return /^zh\b/i.test(navigator.language || '') ? 'zh-TW' : 'en';
}

export const lang: Lang = detect();
export const isEn = lang === 'en';

const dict: Messages = isEn ? en : zh;

document.documentElement.lang = isEn ? 'en' : 'zh-Hant';
document.title = dict['app.title'];

/** 取得目前語言的文字；{name} 會換成 params 裡的值。 */
export function t(key: MsgKey, params?: Record<string, string | number>): string {
    const s = dict[key];
    if (!params) return s;
    return s.replace(/\{(\w+)\}/g, (m, k: string) => (k in params ? String(params[k]) : m));
}

export function setLang(next: Lang) {
    if (next === lang) return;
    try {
        localStorage.setItem(LANG_KEY, next);
    } catch {
        return;
    }
    window.location.reload();
}

/** 課程名稱：英文模式用選課網頁的英文課名，沒有就顯示中文（不自行翻譯）。 */
export function courseLabel(name: string, nameEn?: string | null): string {
    return isEn && nameEn ? nameEn : name;
}

/** 同上，接受含 name／nameEn 的物件（課程、系所）。 */
export function displayName(c: { name: string; nameEn?: string | null }): string {
    return isEn && c.nameEn ? c.nameEn : c.name;
}
