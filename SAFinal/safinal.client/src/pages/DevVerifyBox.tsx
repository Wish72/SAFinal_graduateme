import { t } from '../i18n';
export default function DevVerifyBox({ url }: { url: string }) {
    return (
        <div className="au-dev">
            <p className="au-dev-tag">{t('dev.tag')}</p>
            <p>{t('dev.body')}</p>
            <a className="ui-btn ui-btn--secondary ui-btn--sm" href={url}>{t('dev.open')}</a>
        </div>
    );
}
