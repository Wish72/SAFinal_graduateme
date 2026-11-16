import type { ReactNode } from 'react';

function clamp(v: number) {
    return Number.isFinite(v) ? Math.max(0, Math.min(1, v)) : 0;
}

export function ProgressRing({ value, size = 132, label, children }: {
    value: number;
    size?: number;
    label: string;
    children?: ReactNode;
}) {
    const stroke = 10;
    const r = (size - stroke) / 2;
    const c = 2 * Math.PI * r;
    const v = clamp(value);
    return (
        <div className="ui-ring" style={{ width: size, height: size }} role="img" aria-label={label}>
            <svg width={size} height={size} viewBox={`0 0 ${size} ${size}`} aria-hidden="true">
                <circle className="ui-ring-track" cx={size / 2} cy={size / 2} r={r} strokeWidth={stroke} fill="none" />
                <circle
                    className="ui-ring-fill" cx={size / 2} cy={size / 2} r={r} strokeWidth={stroke} fill="none"
                    strokeLinecap="round"
                    strokeDasharray={c}
                    style={{ ['--ring-from' as string]: c, ['--ring-to' as string]: c * (1 - v) }}
                    transform={`rotate(-90 ${size / 2} ${size / 2})`}
                />
            </svg>
            <div className="ui-ring-center">{children}</div>
        </div>
    );
}

export function ProgressBar({ value, label }: { value: number; label: string }) {
    const v = clamp(value);
    return (
        <div className="ui-bar" role="img" aria-label={label}>
            <div className="ui-bar-fill" style={{ transform: `scaleX(${v})` }} />
        </div>
    );
}
