export type CourseStatus = 'InProgress' | 'Passed' | 'Failed' | 'Unconfirmed';
export type DeclaredCategory = 'GeneralEd' | 'OtherDept' | 'PhysicalEd' | 'Military' | 'Other';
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
    /** 系統已建置、可解析到科目表版本（含沿用）的入學年度，由小到大 */
    admissionYears: number[];
}

export interface ProfileInput {
    name: string;
    department: string;
    program: string;
    studyMode?: string;
    track?: string;
    admissionYear: number;
    grade: number;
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
    custom?: { name: string; credits: number };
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
export interface CreditTotal {
    required: number;
    confirmed: number;
    missing: number;
    pending: number;
    inProgress: number;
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
}

export type ChatSourceType = 'regulation' | 'curriculum' | 'common';
export interface Citation {
    articleId: string;
    cite: string;
    excerpt: string;
    sourceType: ChatSourceType;
    sourceUrl?: string | null;
}
export type ChatFallbackReason = 'not_configured' | 'llm_error' | 'timeout' | 'citation_mismatch';
export interface ChatClarify {
    question: string;
    need: 'department' | 'admissionYear' | 'meaning';
    options: string[];
}
export interface ChatSource {
    name: string;
    date: string | null;
    type: ChatSourceType;
}
export interface ChatResponse {
    kind: 'answer' | 'not_found' | 'redirect' | 'clarify' | 'guide';
    answer: string;
    mode: 'llm' | 'extract';
    fallbackReason?: ChatFallbackReason | null;
    citations: Citation[];
    clarify?: ChatClarify | null;
    redirectTo?: string | null;
    disclaimer: string;
    sources: ChatSource[];
}
export type ChatStage = 'understanding' | 'searching' | 'answering';
export interface ChatHistoryItem {
    role: 'user' | 'assistant';
    text: string;
}
export interface ChatRequest {
    question: string;
    department?: string;
    admissionYear?: number;
    history?: ChatHistoryItem[];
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
