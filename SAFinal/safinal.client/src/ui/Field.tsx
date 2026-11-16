import { useId, type ReactNode } from 'react';

export interface ControlProps {
    id: string;
    'aria-describedby': string | undefined;
    'aria-invalid': true | undefined;
}

interface Props {
    label: ReactNode;
    error?: string | null;
    hint?: ReactNode;
    className?: string;
    children: (p: ControlProps) => ReactNode;
}

/** 欄位：label、控制項、提示與錯誤（錯誤顯示在欄位旁，role=alert 讓讀屏即時朗讀） */
export default function Field({ label, error, hint, className = '', children }: Props) {
    const uid = useId();
    const id = `f${uid.replace(/:/g, '')}`;
    const hintId = `${id}-hint`;
    const errId = `${id}-err`;
    const describedBy = [hint ? hintId : '', error ? errId : ''].filter(Boolean).join(' ') || undefined;
    return (
        <div className={`ui-field ${error ? 'ui-field--error' : ''} ${className}`}>
            <label className="ui-label" htmlFor={id}>{label}</label>
            {children({ id, 'aria-describedby': describedBy, 'aria-invalid': error ? true : undefined })}
            {hint && <p className="ui-hint" id={hintId}>{hint}</p>}
            {error && <p className="ui-error" id={errId} role="alert">{error}</p>}
        </div>
    );
}
