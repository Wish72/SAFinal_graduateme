/** 對應後端 GET /api/courses（資料來源/課表/fetch_courses.py 產生的格式） */

export interface Slot {
    /** 0=日、1=一 … 6=六 */
    day: number;
    /** 起訖節次，1=08:10 … 13=21:10 */
    start: number;
    end: number;
    startTime: string;
    endTime: string;
}

export interface Course {
    /** 開課序號，唯一 */
    id: string;
    /** 科目代號，同一門課的不同班會相同 */
    code: string;
    name: string;
    nameEn: string;
    teacher: string;
    credits: number;
    year: number;
    group: string;
    deptId: string;
    dept: string;
    /** 開課單位英文名稱（選課網站有提供時） */
    deptEn?: string | null;
    /** 系定必修／系定選修／校定必修／校定選修 */
    type: string;
    lang: string;
    note: string;
    enrolled: number | null;
    capacity: number | null;
    timeText: string;
    slots: Slot[];
}

export interface Department {
    id: string;
    name: string;
    nameEn?: string | null;
    college: string | null;
}

export interface Term {
    id: number;
    year: number;
    semester: string;
    name: string;
    begin: string;
    end: string;
}

export interface CourseCatalog {
    term: Term;
    source: string;
    fetchedAt: string;
    departments: Department[];
    courses: Course[];
}

/** 對應後端 GET /api/courses/general-ed（預選排課的通識領域對照與每學期上限） */
export type GeGroup = 'core' | 'diverse';
export interface GeDomainRef {
    group: GeGroup;
    domain: string;
}
export interface GeLimits {
    /** 核心每學期至多門數，兩個核心領域合計（113 學年度（含）以前 1 門、114 學年度（含）以後 2 門） */
    coreMaxCourses: number;
    diverseMaxCredits: number;
    basis: string;
    basisEn?: string | null;
    /** 通識中心開、但不屬核心或多元的課名（正規化課名開頭比對），例如榮譽學程「英文專修學習」 */
    nonCoreDiverse?: string[];
}
export interface GeRuleSet {
    key: string;
    name: string;
    nameEn?: string | null;
    admissionYearFrom: number | null;
    admissionYearTo: number | null;
    perTermLimits: GeLimits;
    domains: { group: GeGroup; name: string; nameEn?: string | null }[];
    courses: { name: string; group: GeGroup; domain: string }[];
}
export interface GeneralEdData {
    /** 領域查詢結果的學期；與開課資料 term.id 相同時才採用 sections */
    termId: number | null;
    source: string | null;
    fetchedAt: string | null;
    /** 開課序號 → 群組與領域（以學校課程查詢為準） */
    sections: Record<string, GeDomainRef>;
    ruleSets: GeRuleSet[];
}
