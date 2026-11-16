import type { ReactNode } from 'react';

/** 空狀態：靠左的一段說明加一個下一步動作，不用置中大圖示 */
export default function EmptyState({ title, children, action }: {
    title: string;
    children?: ReactNode;
    action?: ReactNode;
}) {
    return (
        <div className="ui-empty">
            <h3>{title}</h3>
            {children && <p>{children}</p>}
            {action && <div className="ui-empty-action">{action}</div>}
        </div>
    );
}
