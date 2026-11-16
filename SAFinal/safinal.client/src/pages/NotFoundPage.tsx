import { Link } from 'react-router-dom';
import { btnClass } from '../ui/btnClass';
import EmptyState from '../ui/EmptyState';

export default function NotFoundPage() {
    return (
        <div className="ui-page">
            <EmptyState
                title="找不到這個頁面"
                action={<Link to="/progress" className={btnClass('primary')}>前往學分進度</Link>}
            >
                網址可能已經變更。從上方導覽列選擇要前往的頁面。
            </EmptyState>
        </div>
    );
}
