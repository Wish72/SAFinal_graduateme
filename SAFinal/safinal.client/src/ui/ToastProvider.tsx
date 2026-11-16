import { useCallback, useMemo, useRef, useState, type ReactNode } from 'react';
import { ToastContext } from './toastContext';

interface Item {
    id: number;
    message: string;
}

export default function ToastProvider({ children }: { children: ReactNode }) {
    const [items, setItems] = useState<Item[]>([]);
    const seq = useRef(0);

    const show = useCallback((message: string) => {
        const id = ++seq.current;
        setItems(list => [...list.slice(-2), { id, message }]);
        window.setTimeout(() => setItems(list => list.filter(i => i.id !== id)), 4500);
    }, []);

    const api = useMemo(() => ({ show }), [show]);

    return (
        <ToastContext.Provider value={api}>
            {children}
            <div className="ui-toasts" role="status" aria-live="polite">
                {items.map(i => (
                    <div key={i.id} className="ui-toast">{i.message}</div>
                ))}
            </div>
        </ToastContext.Provider>
    );
}
