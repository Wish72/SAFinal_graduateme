import type { InputHTMLAttributes, KeyboardEvent } from 'react';
import { t } from '../i18n';
import { IconDash, IconPlus } from './Icons';

interface Props extends Omit<InputHTMLAttributes<HTMLInputElement>, 'value' | 'onChange' | 'min' | 'max'> {
    value: string;
    onChange: (v: string) => void;
    min: number;
    max: number;
}

/** 學年度步進器：− ＋ 按鈕或方向鍵上下各調一年，也可直接輸入 3 位數 */
export default function YearStepper({ value, onChange, min, max, className, ...input }: Props) {
    const n = /^\d{3}$/.test(value) ? Number(value) : null;

    function step(d: number) {
        const base = n ?? max;
        onChange(String(Math.min(max, Math.max(min, base + d))));
    }

    function onKey(e: KeyboardEvent<HTMLInputElement>) {
        if (e.key === 'ArrowUp' || e.key === 'ArrowDown') {
            e.preventDefault();
            step(e.key === 'ArrowUp' ? 1 : -1);
        }
    }

    return (
        <div className={`ui-stepper${className ? ` ${className}` : ''}`}>
            <button
                type="button" className="ui-stepper-btn" aria-label={t('stepper.prevYear')}
                disabled={n !== null && n <= min} onClick={() => step(-1)}
            >
                <IconDash />
            </button>
            <input
                {...input} className="ui-stepper-input num" inputMode="numeric" maxLength={3}
                value={value} onChange={e => onChange(e.target.value.replace(/\D/g, ''))} onKeyDown={onKey}
            />
            <button
                type="button" className="ui-stepper-btn" aria-label={t('stepper.nextYear')}
                disabled={n !== null && n >= max} onClick={() => step(1)}
            >
                <IconPlus />
            </button>
        </div>
    );
}
