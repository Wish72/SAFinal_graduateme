import type { ButtonHTMLAttributes } from 'react';

interface Props extends ButtonHTMLAttributes<HTMLButtonElement> {
    variant?: 'primary' | 'secondary' | 'ghost' | 'danger';
    size?: 'md' | 'sm';
    loading?: boolean;
}

export default function Button({
    variant = 'secondary', size = 'md', loading = false, className = '', disabled, children, type = 'button', ...rest
}: Props) {
    return (
        <button
            type={type}
            className={`ui-btn ui-btn--${variant} ui-btn--${size} ${className}`}
            disabled={disabled || loading}
            aria-busy={loading || undefined}
            {...rest}
        >
            {loading && <span className="ui-spinner" aria-hidden="true" />}
            {children}
        </button>
    );
}
