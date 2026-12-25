import type { DeclaredCategory } from '../api/types';

export type CategoryTone = 'req' | 'elec' | 'other' | 'plain';

/** 必修（系必修、學院共構必修）、系選修、他系選修各一色；其他類別（通識、體育等）不上色 */
export function categoryTone(category: string | null, declared: DeclaredCategory | null): CategoryTone {
    if (category === 'dept_required' || category === 'college_required') return 'req';
    if (category === 'dept_elective' || (!category && declared === 'DeptElective')) return 'elec';
    if (category === 'other_dept' || (!category && declared === 'OtherDept')) return 'other';
    return 'plain';
}
