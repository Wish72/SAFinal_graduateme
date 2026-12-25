export type CourseStatus = 'InProgress' | 'Passed' | 'Failed' | 'Unconfirmed';
export type DeclaredCategory = 'GeneralEd' | 'OtherDept' | 'PhysicalEd' | 'Military' | 'Other' | 'DeptElective';
export type CommonStatus = 'InProgress' | 'Passed' | 'Waived';
export type JudgeState = 'done' | 'not_done' | 'pending' | 'rule_missing';

export interface Me {
    studentNo: string;
    email: string;
    name: string | null;
    department: string | null;
    program: string | null;
    studyMode: string | null;
    track: string | null;
    admissionYear: number | null;
    /** 目前年級 1～7；舊帳號可能為 null */
    grade: number | null;
    deptFromStudentNo: string | null;
    transferred: boolean;
    /** 雙主修（FR-12）：沒有登記時為 null；可與輔系同時登記 */
    doubleMajor: DoubleMajorInput | null;
    /** 輔系（FR-12）：沒有登記時為 null */
    minor: MinorInput | null;
}

export interface DoubleMajorInput {
    department: string | null;
    year: number | null;
    /** 雙主修科目表年度 */
    curriculumYear: number | null;
}
export interface MinorInput {
    department: string | null;
    year: number | null;
}

export interface RegisterResult {
    studentNo: string;
    email: string;
    department: string | null;
    admissionYear: number;
    verificationRequired: boolean;
    devVerifyUrl?: string;
}
export interface RegisterInput {
    name: string;
    studentNo: string;
    department: string;
    program: string;
    admissionYear: number;
    grade: number;
    password: string;
}
export interface StudentNoPreview {
    studentNo: string;
    email: string;
    department: string;
    program: string;
    admissionYear: number;
}
export interface AdmissionOptions {
    currentYear: number;
    minYear: number;
    maxYear: number;
    minGrade: number;
    maxGrade: number;
}
export interface ResendResult {
    message: string;
    devVerifyUrl?: string;
}

export interface DepartmentMeta {
    department: string;
    nameEn?: string | null;
    college: string;
    programs: { program: string; studyModes: string[] }[];
    tracks: { year: number; names: string[] }[];
    /** 有輔系規則的申請學年度；空陣列＝不能被輔系加修 */
    minorYears: number[];
    acceptsDoubleMajor: boolean;
    /** 雙主修科目表年度的選項 */
    curriculumYears: number[];
}

export interface ProfileInput {
    name: string;
    department: string;
    program: string;
    studyMode?: string;
    track?: string;
    admissionYear: number;
    grade: number;
    /** 省略或 null＝沒有雙主修 */
    doubleMajor?: DoubleMajorInput | null;
    /** 省略或 null＝沒有輔系 */
    minor?: MinorInput | null;
}

export type ApplicabilityState = 'ok' | 'unsupported_year' | 'need_study_mode' | 'no_assignment';
export interface Applicability {
    state: ApplicabilityState;
    label: string;
    department: string | null;
    admissionYear: number | null;
    documentYear?: number | null;
    carriedOver: boolean;
    carriedOverFromYear?: number | null;
    versionLabel?: string | null;
    revisedOn?: string | null;
    completeness?: string | null;
    rulesConfirmed?: boolean | null;
    needTrack?: boolean | null;
    notes: string[];
}

export interface CurriculumCourse {
    courseId: number;
    name: string;
    nameEn?: string | null;
    credits: number;
    category: string | null;
    categoryName: string | null;
    domain: string | null;
    listedTerm: string | null;
    required: boolean;
    /** 外系清單：同一門課也在本系適用版本內（學院共構課，依本系類別採計） */
    inOwnVersion?: boolean;
    /** 外系清單：本系版本有同名同學分、但不是同一門的課（只用來提示） */
    sameNameInOwnDept?: boolean;
    /** 本系清單附加的加修科目：double_major（雙主修系必修）或 minor（輔系）；一般課程為 null */
    addOn?: 'double_major' | 'minor' | null;
    /** 加修科目的分組標題，例如「輔系：資訊工程學系」；domain 是其下小節（必修、選修群組、可替代科目） */
    addOnGroup?: string | null;
}

export interface Enrollment {
    id: number;
    courseId: number | null;
    courseName: string;
    courseNameEn?: string | null;
    credits: number;
    term: string;
    status: CourseStatus;
    declaredCategory: DeclaredCategory | null;
    category: string | null;
    categoryName: string | null;
    updatedAt: string;
    /** 改版前留下的非他系選修自填類別：不計入畢業學分，只能刪除 */
    legacyCategory?: boolean;
    /** 目前可登錄抵免結果：已通過、未分類的科目表課程紀錄 */
    canTransfer?: boolean;
    creditTransfer?: CreditTransfer | null;
    /** 自填課程：類別可在系選修與他系選修之間修改 */
    selfReported?: boolean;
}
export type CreditTransferOutcome = 'Course' | 'OtherDept' | 'NotGranted';
/** 學生自行登錄的抵免結果；applies=false 表示目前不套用 */
export interface CreditTransfer {
    outcome: CreditTransferOutcome;
    targetCourseId: number | null;
    targetCourseName: string | null;
    targetCourseNameEn?: string | null;
    targetCategoryName: string | null;
    applies: boolean;
}
export interface CreditTransferInput {
    outcome: CreditTransferOutcome;
    targetCourseId?: number;
}
export interface EnrollmentCreate {
    courseId?: number;
    custom?: { name: string; credits: number; category?: DeclaredCategory };
    term: string;
    status: CourseStatus;
}
export interface EnrollmentUpdate {
    term: string;
    status: CourseStatus;
    declaredCategory?: DeclaredCategory;
}

export interface CreditItem {
    enrollmentId: number;
    courseName: string;
    courseNameEn?: string | null;
    credits: number;
    term: string;
    reason?: string;
    note?: string | null;
}
export interface CreditSub {
    key: string;
    name: string;
    required: number;
    confirmed: number;
    state: JudgeState;
    note?: string | null;
}
export interface GeSubItem {
    key: 'holistic' | 'english' | 'core' | 'diverse';
    name: string;
    required: number;
    confirmed: number;
    inProgress: number;
    pending: number;
    state: JudgeState;
    notes: string[];
}
export interface CreditCategory {
    key: string;
    name: string;
    state: JudgeState;
    required: number | null;
    confirmed: number;
    missing: number | null;
    pending: number;
    inProgress: number;
    notes: string[];
    sub: CreditSub[];
    counted: CreditItem[];
    notCounted: CreditItem[];
    pendingItems: CreditItem[];
    subItems: GeSubItem[];
}
export interface TotalPart {
    key: 'graduation' | 'double_major' | 'minor';
    label: string;
    required: number;
}
export interface CreditTotal {
    required: number;
    confirmed: number;
    missing: number;
    pending: number;
    inProgress: number;
    /** 各加修（狀態 ok）要求與已確認學分的加總；圓圈顯示 required＋addOnRequired */
    addOnRequired: number;
    addOnConfirmed: number;
    /** 總學分組成（畢業、雙主修、輔系）；沒有加修時為空 */
    parts: TotalPart[];
}
export interface RequiredItem {
    code: string;
    courseName: string;
    courseNameEn?: string | null;
    credits: number;
    listedTerm: string | null;
    category: string;
    state: JudgeState;
    enrollmentId: number | null;
    term: string | null;
    viaSubstitute: unknown;
    note: string | null;
}
export interface ThresholdItem {
    name: string;
    current: number | null;
    target: number | null;
    unit: string | null;
    state: JudgeState;
    note: string | null;
}
export interface ThresholdProgress {
    key: 'physical_ed' | 'shengeng' | 'english_test';
    name: string;
    state: JudgeState;
    basis: string | null;
    detail: string | null;
    shortfall: number | null;
    unit: string | null;
    items: ThresholdItem[];
}
export interface RuleVersion {
    key: string;
    name: string;
    document: string;
    version: string | null;
    url: string | null;
    retrievedOn: string;
    applies: string | null;
}
export type AddOnState = 'ok' | 'unsupported_year' | 'no_rule';
export type AddOnCourseState = 'done' | 'in_progress' | 'pending' | 'todo';
export interface AddOnRequiredItem {
    code: string;
    courseName: string;
    courseNameEn?: string | null;
    credits: number;
    state: JudgeState;
    enrollmentId: number | null;
    term: string | null;
    viaSubstitute: { courseName: string; basis?: string | null } | null;
    note: string | null;
    substitutes: string[];
}
export interface AddOnGroup {
    name: string;
    kind: 'credits' | 'courses';
    required: number;
    confirmed: number;
    state: JudgeState;
    note: string | null;
    courses: { name: string; nameEn?: string | null; credits: number; state: AddOnCourseState }[];
}
export interface AddOnProgress {
    type: string;
    department: string;
    year: number;
    curriculumYear: number | null;
    state: AddOnState;
    label: string;
    applies: string | null;
    notes: string[];
    required: number | null;
    confirmed: number;
    missing: number | null;
    pending: number;
    inProgress: number;
    judge: JudgeState | null;
    groups: AddOnGroup[];
    requiredItems: AddOnRequiredItem[];
    incompleteRequired: AddOnRequiredItem[];
    availableYears: number[];
}
export interface Progress {
    applicability: Applicability;
    credits: null | {
        total: CreditTotal;
        categories: CreditCategory[];
        uncategorized: { notCounted: CreditItem[]; pendingItems: CreditItem[] };
    };
    required: RequiredItem[] | null;
    thresholds: ThresholdProgress[] | null;
    ruleVersion: RuleVersion | null;
    /** 加修進度，雙主修在前；沒有登記加修時為空陣列 */
    addOns: AddOnProgress[];
}

/* ---------- 全校共同（GET /api/common） ---------- */
export interface RuleSource {
    document: string;
    version: string | null;
    url: string | null;
    retrievedOn: string;
    applies: string | null;
    providedBy: string | null;
}
export interface GeDomain {
    name: string;
    nameEn: string | null;
    required: number | null;
    counted: number;
    total: number;
    inProgress: number;
    courseCount: number;
    done: boolean;
    note: string | null;
}
export interface GeWaiver {
    college: string;
    courseName: string;
    grantsCourseName: string;
    domain: string;
    credits: number;
    established: boolean;
}
export interface GeEnglishCourse {
    key: string;
    name: string;
    credits: number;
    status: CommonStatus | null;
}
export interface GeGroup {
    key: 'holistic' | 'english' | 'core' | 'diverse';
    name: string;
    required: number;
    confirmed: number;
    inProgress: number;
    pending: number;
    state: JudgeState;
    notes: string[];
    domains: GeDomain[];
    minDomains: number | null;
    domainCount: number | null;
    domainMinCourses: number | null;
    frameworkRequired: number | null;
    frameworkConfirmed: number | null;
    waiver: GeWaiver | null;
    courses: GeEnglishCourse[];
}
export interface CatalogEntry {
    key: string;
    group: 'core' | 'diverse';
    domain: string;
    domainEn: string | null;
    name: string;
    credits: number;
    selectable: boolean;
    excludedReason: string | null;
    recordId: number | null;
}
export interface CommonCourse {
    id: number;
    group: 'core' | 'diverse';
    domain: string | null;
    domainEn: string | null;
    catalogKey: string | null;
    name: string;
    credits: number;
    status: CommonStatus;
    needsDomain: boolean;
    updatedAt: string;
}
export interface CommonItem {
    key: string;
    status: CommonStatus | null;
    value: number | null;
    detail: Record<string, unknown> | null;
    updatedAt: string;
}
export interface ShengengForm {
    mode: 'hours' | 'score';
    itemKey: string;
    source: RuleSource;
    publicAffairsMin: number | null;
    serviceMin: number | null;
    artCap: number | null;
    humanitiesCap: number | null;
    artTotalMin: number | null;
    minScore: number | null;
    maxScore: number | null;
    minTimesEach: number | null;
    categories: { key: string; name: string }[];
}
export interface EnglishMethod {
    key: string;
    type: 'min_score' | 'flag' | 'peili' | 'review';
    name: string;
    min: number | null;
    unit: string | null;
    article: string;
    parts: { key: string; name: string; min: number; group: string }[];
    groups: { key: string; name: string; min: number }[];
}
export interface Common {
    ruleSet: { key: string; name: string; admissionYearFrom: number | null; admissionYearTo: number | null; source: RuleSource };
    student: { department: string; college: string | null; admissionYear: number };
    generalEd: { ruleSetKey: string; groups: GeGroup[]; required: number; confirmed: number; inProgress: number; pending: number; allDone: boolean };
    catalog: CatalogEntry[];
    courses: CommonCourse[];
    items: CommonItem[];
    physicalEd: { required: number; basis: string; semesters: { key: string; name: string }[] };
    shengeng: ShengengForm;
    englishTest: { source: RuleSource; methods: EnglishMethod[] };
    thresholds: ThresholdProgress[];
}
export interface CommonItemInput {
    status?: CommonStatus;
    value?: number;
    detail?: Record<string, unknown>;
}
export type CommonCourseCreate =
    | { catalogKey: string; status: CommonStatus }
    | { group: 'core' | 'diverse'; domain: string; name: string; credits: number; status: CommonStatus };
