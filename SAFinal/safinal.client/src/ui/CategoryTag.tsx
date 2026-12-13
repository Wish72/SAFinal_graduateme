import type { CategoryTone } from './categoryTone';

/** 課程類別標籤：色點＋文字，和帶圖示的狀態徽章區分 */
export default function CategoryTag({ tone, children }: { tone: CategoryTone; children: string }) {
    return <span className={`ui-cat ui-cat--${tone}`}>{children}</span>;
}
