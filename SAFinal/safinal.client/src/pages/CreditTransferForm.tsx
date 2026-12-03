import { useMemo, useState, type FormEvent } from 'react';
import { ApiError, fieldError } from '../api/client';
import { enrollmentApi } from '../api/resources';
import type { CreditTransferOutcome, CurriculumCourse, Enrollment } from '../api/types';
import { courseLabel, t, type MsgKey } from '../i18n';
import { fmt } from '../lib/format';
import Button from '../ui/Button';
import Dialog from '../ui/Dialog';
import Field from '../ui/Field';

const OUTCOMES: [CreditTransferOutcome, MsgKey][] = [
    ['Course', 'enr.transfer.optCourse'], ['OtherDept', 'enr.transfer.optOtherDept'], ['NotGranted', 'enr.transfer.optNone'],
];

/** 抵免對象清單的分組順序：必修在前 */
const CATEGORY_ORDER = ['college_required', 'dept_required', 'dept_elective'];

function transferText(e: Enrollment): string {
    const x = e.creditTransfer!;
    if (x.outcome === 'OtherDept') return t('enr.transfer.optOtherDept');
    if (x.outcome === 'NotGranted') return t('enr.transfer.optNone');
    const name = courseLabel(x.targetCourseName ?? '', x.targetCourseNameEn);
    return x.targetCategoryName
        ? t('enr.transfer.toCourse', { cat: x.targetCategoryName, name })
        : t('enr.transfer.toCourseNoCat', { name });
}

/** 列表類別欄的抵免標註：結果、（不套用時的原因）、學生自行登錄聲明 */
export function TransferNote({ enrollment }: { enrollment: Enrollment }) {
    const x = enrollment.creditTransfer;
    if (!x) return null;
    return (
        <>
            <span className="rc-sub">{transferText(enrollment)}</span>
            {/* 不套用時：紀錄仍有類別＝原課程回到版本內；沒有類別＝抵免對象不在版本內 */}
            {!x.applies && <span className="rc-sub">{t(enrollment.category ? 'enr.transfer.inactiveOriginal' : 'enr.transfer.inactiveTarget')}</span>}
            <span className="rc-sub">{t('enr.transfer.disclaimer')}</span>
        </>
    );
}

export default function CreditTransferForm({ enrollment, courses, onClose, onSaved }: {
    enrollment: Enrollment;
    /** 本人適用版本的課程清單（GET /api/curriculum/courses） */
    courses: CurriculumCourse[];
    onClose: () => void;
    onSaved: (msg: string) => void;
}) {
    const current = enrollment.creditTransfer ?? null;
    const editable = enrollment.canTransfer === true;
    const groups = useMemo(() => {
        const rank = (c: CurriculumCourse) => {
            const i = CATEGORY_ORDER.indexOf(c.category ?? '');
            return i < 0 ? CATEGORY_ORDER.length : i;
        };
        const m = new Map<string, CurriculumCourse[]>();
        for (const c of courses.filter(c => c.category !== null).sort((a, b) => rank(a) - rank(b))) {
            const label = c.categoryName ?? c.category!;
            m.set(label, [...(m.get(label) ?? []), c]);
        }
        return [...m.entries()];
    }, [courses]);

    const [outcome, setOutcome] = useState<CreditTransferOutcome | null>(current?.outcome ?? null);
    const [target, setTarget] = useState(current?.targetCourseId ? String(current.targetCourseId) : '');
    const [errs, setErrs] = useState<Record<string, string>>({});
    const [formError, setFormError] = useState('');
    const [busy, setBusy] = useState<'save' | 'clear' | null>(null);
    // 原本登錄的抵免對象已不在目前清單內時，視為尚未選擇
    const targetValue = groups.some(([, list]) => list.some(c => String(c.courseId) === target)) ? target : '';

    async function run(kind: 'save' | 'clear', action: () => Promise<unknown>, done: MsgKey) {
        setBusy(kind);
        setFormError('');
        try {
            await action();
            onSaved(t(done));
        } catch (err) {
            setBusy(null);
            if (!(err instanceof ApiError)) {
                setFormError(t('common.saveFailed'));
                return;
            }
            const mapped: Record<string, string> = {};
            const o = fieldError(err.errors, 'outcome');
            const c = fieldError(err.errors, 'targetCourseId');
            if (o) mapped.outcome = o;
            if (c) mapped.target = c;
            setErrs(mapped);
            if (!o && !c) setFormError(err.message);
        }
    }

    function onSubmit(e: FormEvent) {
        e.preventDefault();
        const next: Record<string, string> = {};
        if (!outcome) next.outcome = t('enr.transfer.errOutcome');
        else if (outcome === 'Course' && !targetValue) next.target = t('enr.transfer.errTarget');
        setErrs(next);
        if (Object.keys(next).length) return;
        void run('save', () => enrollmentApi.setCreditTransfer(enrollment.id,
            outcome === 'Course' ? { outcome, targetCourseId: Number(targetValue) } : { outcome: outcome! }), 'enr.transfer.saved');
    }

    return (
        <Dialog title={t('enr.transfer.title')} onClose={() => !busy && onClose()} wide>
            <form className="ui-form" onSubmit={onSubmit} noValidate>
                <div>
                    <div className="ui-label">{t('enr.course')}</div>
                    <p>
                        <strong>{courseLabel(enrollment.courseName, enrollment.courseNameEn)}</strong>
                        <span className="num">&emsp;{t('common.credits', { n: fmt(enrollment.credits) })}&emsp;{enrollment.term}</span>
                    </p>
                </div>
                <p className="ui-formnote">{t(editable ? 'enr.transfer.intro' : 'enr.transfer.locked')}</p>

                {editable ? (
                    <>
                        <fieldset className="ui-fieldset">
                            <legend>{t('enr.transfer.legend')}</legend>
                            <div className="ui-choices">
                                {OUTCOMES.map(([o, label]) => (
                                    <label key={o} className="ui-choice">
                                        <input type="radio" name="outcome" checked={outcome === o} onChange={() => { setOutcome(o); setErrs({}); }} />
                                        <span>{t(label)}</span>
                                    </label>
                                ))}
                            </div>
                            {errs.outcome && <p className="ui-error" role="alert">{errs.outcome}</p>}
                        </fieldset>

                        {outcome === 'Course' && (groups.length === 0 ? (
                            <p className="ui-formnote" role="status">{t('enr.transfer.noTargets')}</p>
                        ) : (
                            <Field label={t('enr.transfer.target')} error={errs.target}>
                                {p => (
                                    <select {...p} className="ui-select" value={targetValue} onChange={e => setTarget(e.target.value)}>
                                        <option value="">{t('enr.transfer.chooseTarget')}</option>
                                        {groups.map(([category, list]) => (
                                            <optgroup key={category} label={category}>
                                                {list.map(c => (
                                                    <option key={c.courseId} value={c.courseId}>
                                                        {courseLabel(c.name, c.nameEn)} · {t('common.credits', { n: fmt(c.credits) })}
                                                    </option>
                                                ))}
                                            </optgroup>
                                        ))}
                                    </select>
                                )}
                            </Field>
                        ))}
                    </>
                ) : (
                    <div><TransferNote enrollment={enrollment} /></div>
                )}

                <div aria-live="polite">
                    {formError && <p className="ui-formerror" role="alert">{formError}</p>}
                </div>

                <div className="ui-dialog-foot" style={{ marginTop: 0 }}>
                    {current && (
                        <Button loading={busy === 'clear'} disabled={busy !== null}
                            onClick={() => void run('clear', () => enrollmentApi.clearCreditTransfer(enrollment.id), 'enr.transfer.cleared')}>
                            {t('enr.transfer.clear')}
                        </Button>
                    )}
                    <Button onClick={onClose} disabled={busy !== null}>{t('common.cancel')}</Button>
                    {editable && <Button type="submit" variant="primary" loading={busy === 'save'} disabled={busy !== null}>{t('enr.transfer.save')}</Button>}
                </div>
            </form>
        </Dialog>
    );
}
