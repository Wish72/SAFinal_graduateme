import { t } from '../i18n';
import { Link } from 'react-router-dom';
import { btnClass } from '../ui/btnClass';
import EmptyState from '../ui/EmptyState';

export default function NotFoundPage() {
    return (
        <div className="ui-page">
            <EmptyState
                title={t('notfound.title')}
                action={<Link to="/progress" className={btnClass('primary')}>{t('notfound.action')}</Link>}
            >
                {t('notfound.body')}
            </EmptyState>
        </div>
    );
}
