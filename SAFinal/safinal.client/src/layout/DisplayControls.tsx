import { isEn, setLang, t, type MsgKey } from '../i18n';
import { setTheme, useTheme, type Theme } from '../theme/theme';
import { IconMonitor, IconMoon, IconSun } from '../ui/Icons';

const THEMES: { value: Theme; label: MsgKey; icon: typeof IconSun }[] = [
    { value: 'light', label: 'theme.light', icon: IconSun },
    { value: 'dark', label: 'theme.dark', icon: IconMoon },
    { value: 'system', label: 'theme.system', icon: IconMonitor },
];

/** 頁首的主題與語言選擇。兩組都是單選，選項少且要隨時看得到目前的選擇，所以用分段按鈕而不是下拉選單。 */
export default function DisplayControls() {
    const theme = useTheme();
    return (
        <div className="sh-display">
            <div className="sh-seg" role="radiogroup" aria-label={t('theme.label')}>
                {THEMES.map(o => (
                    <button
                        key={o.value} type="button" role="radio" aria-checked={theme === o.value}
                        aria-label={t(o.label)} title={t(o.label)}
                        className="sh-seg-btn sh-seg-btn--icon" onClick={() => setTheme(o.value)}
                    >
                        <o.icon width={16} height={16} />
                        <span className="sh-seg-text">{t(o.label)}</span>
                    </button>
                ))}
            </div>
            <div className="sh-seg" role="radiogroup" aria-label={t('lang.label')}>
                <button
                    type="button" role="radio" aria-checked={!isEn} lang="zh-Hant" aria-label="繁體中文"
                    className="sh-seg-btn" onClick={() => setLang('zh-TW')}
                >
                    中文
                </button>
                <button
                    type="button" role="radio" aria-checked={isEn} lang="en" aria-label="English"
                    className="sh-seg-btn" onClick={() => setLang('en')}
                >
                    EN
                </button>
            </div>
        </div>
    );
}
