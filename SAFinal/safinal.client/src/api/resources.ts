import { del, get, post, put } from './client';
import type {
    Applicability, ChatResponse, CurriculumCourse, DepartmentMeta, Enrollment, EnrollmentCreate,
    EnrollmentUpdate, Me, Progress, ProfileInput, RegisterResult, ResendResult,
    ThresholdRecord, ThresholdRecordInput, ThresholdRequirement,
} from './types';

export const authApi = {
    me: () => get<Me>('/api/auth/me'),
    login: (studentNo: string, password: string) => post<Me>('/api/auth/login', { studentNo, password }),
    logout: () => post('/api/auth/logout'),
    register: (studentNo: string, password: string) => post<RegisterResult>('/api/auth/register', { studentNo, password }),
    resend: (studentNo: string) => post<ResendResult>('/api/auth/resend', { studentNo }),
    verify: (userId: string, token: string) => post<{ message: string }>('/api/auth/verify', { userId, token }),
};

export const accountApi = {
    summary: () => get<{ enrollmentCount: number; thresholdRecordCount: number }>('/api/account/summary'),
    remove: (password: string) => del<{ message: string }>('/api/account', { password, acknowledge: true }),
};

export const metaApi = {
    departments: () => get<DepartmentMeta[]>('/api/meta/departments'),
    saveProfile: (p: ProfileInput) => put<Me>('/api/profile', p),
    applicability: () => get<Applicability>('/api/curriculum/applicability'),
    courses: () => get<CurriculumCourse[]>('/api/curriculum/courses'),
};

export const enrollmentApi = {
    list: () => get<Enrollment[]>('/api/enrollments'),
    create: (b: EnrollmentCreate) => post<Enrollment>('/api/enrollments', b),
    update: (id: number, b: EnrollmentUpdate) => put<Enrollment>(`/api/enrollments/${id}`, b),
    remove: (id: number) => del(`/api/enrollments/${id}`),
};

export const thresholdApi = {
    requirements: () => get<ThresholdRequirement[]>('/api/thresholds/requirements'),
    records: () => get<ThresholdRecord[]>('/api/threshold-records'),
    create: (b: ThresholdRecordInput) => post<ThresholdRecord>('/api/threshold-records', b),
    update: (id: number, b: ThresholdRecordInput) => put<ThresholdRecord>(`/api/threshold-records/${id}`, b),
    remove: (id: number) => del(`/api/threshold-records/${id}`),
};

export const progressApi = {
    get: () => get<Progress>('/api/progress'),
};

export const chatApi = {
    ask: (question: string) => post<ChatResponse>('/api/chat', { question }),
};
