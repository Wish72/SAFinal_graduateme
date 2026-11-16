export default function DevVerifyBox({ url }: { url: string }) {
    return (
        <div className="au-dev">
            <p className="au-dev-tag">開發模式</p>
            <p>目前是開發環境，不會真的寄信。可以直接開啟驗證連結完成驗證。</p>
            <a className="ui-btn ui-btn--secondary ui-btn--sm" href={url}>開發模式：直接開啟驗證連結</a>
        </div>
    );
}
