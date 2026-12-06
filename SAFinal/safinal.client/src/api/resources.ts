import { del, get, post, put } from './client';
import type {
    Applicability, ChatResponse, CreditTransferInput, CurriculumCourse, DepartmentMeta, Enrollment, EnrollmentCreate,
    EnrollmentUpdate, Me, Progress, ProfileInput, RegisterResult, ResendResult, RegisterInput, StudentNoPreview, AdmissionOptions,
    Common, CommonCourse, CommonCourseCreate, CommonItem, CommonItemInput, CommonStatus,
} from './types';

export const authApi = {
    me: () => get<Me>('/api/auth/me'),
    login: (email: string, password: string) => post<Me>('/api/auth/login', { email, password }),
    logout: () => post('/api/auth/logout'),
    register: (input: RegisterInput) => post<RegisterResult>('/api/auth/register', input),
    resend: (email: string) => post<ResendResult>('/api/auth/resend', { email }),
    studentNoPreview: (studentNo: string) =>
        get<StudentNoPreview>(`/api/auth/student-no-preview?studentNo=${encodeURIComponent(studentNo)}`),
    verify: (userId: string, token: string) => post<{ message: string }>('/api/auth/verify', { userId, token }),
};

export const accountApi = {
    summary: () => get<{ enrollmentCount: number; thresholdRecordCount: number }>('/api/account/summary'),
    remove: (password: string) => del<{ message: string }>('/api/account', { password, acknowledge: true }),
};

export const metaApi = {
    departments: () => get<DepartmentMeta[]>('/api/meta/departments'),
    admissionOptions: () => get<AdmissionOptions>('/api/meta/admission-options'),
    saveProfile: (p: ProfileInput) => put<Me>('/api/profile', p),
    applicability: () => get<Applicability>('/api/curriculum/applicability'),
    courses: () => curriculumApi.courses(),
};

export const curriculumApi = {
    /** 省略 department＝本系清單；指定其他系所＝外系科目表清單（沒有適用版本回空陣列） */
    courses: (department?: string) =>
        get<CurriculumCourse[]>(department ? `/api/curriculum/courses?department=${encodeURIComponent(department)}` : '/api/curriculum/courses'),
};

export const enrollmentApi = {
    list: () => get<Enrollment[]>('/api/enrollments'),
    create: (b: EnrollmentCreate) => post<Enrollment>('/api/enrollments', b),
    update: (id: number, b: EnrollmentUpdate) => put<Enrollment>(`/api/enrollments/${id}`, b),
    remove: (id: number) => del(`/api/enrollments/${id}`),
    setCreditTransfer: (id: number, b: CreditTransferInput) => put<Enrollment>(`/api/enrollments/${id}/credit-transfer`, b),
    clearCreditTransfer: (id: number) => del<Enrollment>(`/api/enrollments/${id}/credit-transfer`),
};

export const commonApi = {
    get: () => get<Common>('/api/common'),
    putItem: (key: string, b: CommonItemInput) => put<CommonItem>(`/api/common/items/${key}`, b),
    clearItem: (key: string) => del(`/api/common/items/${key}`),
    addCourse: (b: CommonCourseCreate) => post<CommonCourse>('/api/common/courses', b),
    updateCourse: (id: number, b: { status: CommonStatus; domain?: string }) => put<CommonCourse>(`/api/common/courses/${id}`, b),
    removeCourse: (id: number) => del(`/api/common/courses/${id}`),
};

export const progressApi = {
    get: () => get<Progress>('/api/progress'),
};

export const chatApi = {
    ask: (question: string) => post<ChatResponse>('/api/chat', { question }),
};
