import { displayName, isEn, t, type MsgKey } from '../i18n';
import type { Course, Department } from './types';

/** 開課資料裡的中文欄位（課別、星期、學院）在英文模式的顯示。課名用選課網頁的英文課名，不自行翻譯。 */

export const courseName = (c: Course) => displayName(c);

const TYPE_KEYS: Record<string, MsgKey> = {
    系定必修: 'tt.type.deptRequired',
    系定選修: 'tt.type.deptElective',
    校定必修: 'tt.type.univRequired',
    校定選修: 'tt.type.univElective',
};

export function typeLabel(c: Course): string {
    const k = TYPE_KEYS[c.type];
    return k ? t(k) : c.type;
}

const DAY_KEYS: MsgKey[] = ['day.0', 'day.1', 'day.2', 'day.3', 'day.4', 'day.5', 'day.6'];
export const dayName = (day: number) => t(DAY_KEYS[day]);
const DAY_SHORT: MsgKey[] = ['dayShort.0', 'dayShort.1', 'dayShort.2', 'dayShort.3', 'dayShort.4', 'dayShort.5', 'dayShort.6'];

/** 上課時間：中文沿用資料裡的文字；英文由節次資料組出「Thu 08:10-10:00」 */
export function timeLabel(c: Course): string {
    if (!isEn) return c.timeText;
    if (c.slots.length === 0) return t('tt.noTime');
    return c.slots.map(s => `${t(DAY_SHORT[s.day])} ${s.startTime}-${s.endTime}`).join(', ');
}

export const deptName = (d: Department) => (isEn && d.nameEn ? d.nameEn : d.name);
export const courseDept = (c: Course) => (isEn && c.deptEn ? c.deptEn : c.dept);

const COLLEGE_KEYS: Record<string, MsgKey> = {
    醫學院: 'college.medicine',
    工學院: 'college.engineering',
    管理學院: 'college.management',
    '智慧運算學院': 'college.computing',
    通識中心: 'college.generalEd',
};

export function collegeName(name: string | null): string {
    if (name === null) return t('college.other');
    const k = COLLEGE_KEYS[name];
    return k ? t(k) : name;
}
