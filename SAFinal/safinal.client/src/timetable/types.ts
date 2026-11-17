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
