import { t } from '../i18n';
import { useEffect, useId, useRef, type ReactNode } from 'react';
import { IconX } from './Icons';

interface Props {
    title: string;
    onClose: () => void;
    children: ReactNode;
    wide?: boolean;
}

/**
 * 以原生 <dialog>.showModal() 實作：瀏覽器負責焦點圈定、Esc 關閉與關閉後還原焦點。
 * 父層用條件渲染決定是否掛載。
 */
export default function Dialog({ title, onClose, children, wide }: Props) {
    const ref = useRef<HTMLDialogElement>(null);
    const titleId = useId();

    useEffect(() => {
        const el = ref.current;
        if (el && !el.open) el.showModal();
    }, []);

    return (
        <dialog
            ref={ref}
            className={`ui-dialog ${wide ? 'ui-dialog--wide' : ''}`}
            aria-labelledby={titleId}
            onCancel={e => {
                e.preventDefault();
                onClose();
            }}
            onClick={e => {
                if (e.target === ref.current) onClose();
            }}
        >
            <div className="ui-dialog-inner">
                <div className="ui-dialog-head">
                    <h2 id={titleId}>{title}</h2>
                    <button type="button" className="ui-iconbtn" aria-label={t('common.close')} onClick={onClose}>
                        <IconX />
                    </button>
                </div>
                {children}
            </div>
        </dialog>
    );
}
