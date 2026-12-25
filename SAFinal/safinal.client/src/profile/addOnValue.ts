/** 一個加修項目（雙主修或輔系）在表單中的狀態。on＝選了「有」。 */
export interface AddOnValue {
    on: boolean;
    dept: string;
    year: number | null;
    /** 雙主修科目表年度；輔系不使用 */
    curYear: number | null;
}

export const emptyAddOn: AddOnValue = { on: false, dept: '', year: null, curYear: null };
