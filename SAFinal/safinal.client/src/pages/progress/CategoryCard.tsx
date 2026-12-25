import type { ReactNode } from 'react';
import { IconChevron } from '../../ui/Icons';

/**
 * 進度頁的摺疊卡：摺疊時只顯示標題、判定、進度條與數字，展開後才顯示 children。
 * 本系各學分類別與加修區塊共用同一個元件，兩邊的摺疊行為與樣式一致。
 */
export default function CategoryCard({ name, badge, bar, stats, open, id, children }: {
    name: string;
    badge?: ReactNode;
    bar?: ReactNode;
    stats?: ReactNode;
    open?: boolean;
    id?: string;
    children: ReactNode;
}) {
    return (
        <details className="pr-cat" open={open || undefined} id={id}>
            <summary>
                <div className="pr-cat-head">
                    <span className="pr-cat-name">{name}</span>
                    {badge}
                    <IconChevron className="pr-cat-chev" width={18} height={18} />
                </div>
                {bar}
                {stats}
            </summary>
            <div className="pr-cat-body">{children}</div>
        </details>
    );
}
