export type CourseStatus = 'InProgress' | 'Passed' | 'Failed' | 'Unconfirmed';
export type DeclaredCategory = 'GeneralEd' | 'OtherDept' | 'PhysicalEd' | 'Military' | 'Other';
export type ThresholdKind = 'Hours' | 'Count' | 'Score' | 'Flag';
export type ThresholdRecordStatus = 'Completed' | 'InProgress' | 'Unconfirmed';
export type JudgeState = 'done' | 'not_done' | 'pending' | 'rule_missing';

export interface Me {
    studentNo: string;
    name: string | null;
    department: string | null;
    program: string | null;
    studyMode: string | null;
    track: string | null;
    admissionYear: number | null;
    deptFromStudentNo: string | null;
    transferred: boolean;
}

export interface RegisterResult {
    studentNo: string;
    email: string;
    department: string | null;
    admissionYear: number;
    devVerifyUrl?: string;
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
}

export interface ProfileInput {
    name?: string;
    department: string;
    program: string;
    studyMode?: string;
    track?: string;
    admissionYear: number;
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
}
export interface EnrollmentCreate {
    courseId?: number;
    custom?: { name: string; credits: number; category: DeclaredCategory };
    term: string;
    status: CourseStatus;
}
export interface EnrollmentUpdate {
    term: string;
    status: CourseStatus;
    declaredCategory?: DeclaredCategory;
}

export interface ThresholdRequirement {
    id: number;
    key: string;
    name: string;
    kind: ThresholdKind;
    targetValue: number | null;
    unit: string | null;
    criterion: string | null;
    sourceBasis: string | null;
    ruleConfirmed: boolean;
    pendingReason: string | null;
}
export interface ThresholdRecord {
    id: number;
    thresholdRequirementId: number;
    requirementName: string;
    kind: ThresholdKind;
    unit: string | null;
    value: number | null;
    status: ThresholdRecordStatus;
    occurredOn: string;
    note: string | null;
    updatedAt: string;
}
export interface ThresholdRecordInput {
    thresholdRequirementId: number;
    value?: number | null;
    status: ThresholdRecordStatus;
    occurredOn: string;
    note?: string;
}

export interface CreditItem {
    enrollmentId: number;
    courseName: string;
    courseNameEn?: string | null;
    credits: number;
    term: string;
    reason?: string;
}
export interface CreditSub {
    key: string;
    name: string;
    required: number;
    confirmed: number;
    state: JudgeState;
    note?: string | null;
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
export interface ThresholdProgress {
    requirementId: number;
    name: string;
    state: JudgeState;
    basis: string | null;
    detail: string | null;
    shortfall: number | null;
    unit: string | null;
    recordCount: number;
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
}

export interface Citation {
    articleId: string;
    cite: string;
    excerpt: string;
}
export interface ChatResponse {
    kind: 'answer' | 'not_found' | 'redirect';
    answer: string;
    mode: 'llm' | 'extract';
    citations: Citation[];
    redirectTo?: string | null;
    disclaimer: string;
    regulations: { name: string; amended: string }[];
}
