/** 給 <Link> 套用按鈕外觀用 */
export function btnClass(variant: 'primary' | 'secondary' | 'ghost' = 'secondary', size: 'md' | 'sm' = 'md') {
    return `ui-btn ui-btn--${variant} ui-btn--${size}`;
}
