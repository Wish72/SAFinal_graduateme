import { ApiError, del, get, post, put } from './client';
import { lang, t } from '../i18n';
import type {
    Applicability, ChatRequest, ChatResponse, ChatStage, CreditTransferInput, CurriculumCourse, DepartmentMeta, Enrollment, EnrollmentCreate,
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

/** SSE 事件解析：事件以空白行分隔，每個事件有 event 與單行 data（JSON） */
function parseSse(block: string): { event: string; data: unknown } | null {
    let event = 'message';
    const data: string[] = [];
    for (const line of block.split(/\r?\n/)) {
        if (line.startsWith('event:')) event = line.slice(6).trim();
        else if (line.startsWith('data:')) data.push(line.slice(5).trimStart());
    }
    if (data.length === 0) return null;
    try {
        return { event, data: JSON.parse(data.join('\n')) };
    } catch {
        return null;
    }
}

export const chatApi = {
    /** POST /api/chat：先看 response.ok（400／429 為 JSON 錯誤），再讀 text/event-stream */
    async ask(req: ChatRequest, onStage: (s: ChatStage) => void, signal?: AbortSignal): Promise<ChatResponse> {
        let res: Response;
        try {
            res = await fetch('/api/chat', {
                method: 'POST',
                credentials: 'include',
                signal,
                headers: { Accept: 'text/event-stream', 'Accept-Language': lang, 'Content-Type': 'application/json' },
                body: JSON.stringify(req),
            });
        } catch {
            throw new ApiError(0, t('api.offline'));
        }
        if (!res.ok) {
            let d: { message?: string; code?: string; errors?: Record<string, string> } = {};
            try {
                d = await res.json();
            } catch {
                /* 不是 JSON 就用預設訊息 */
            }
            throw new ApiError(res.status, d.message || (res.status === 429 ? t('api.429') : res.status >= 500 ? t('api.500') : t('api.failed')), d.code, d.errors);
        }
        if (!res.body) throw new ApiError(0, t('chat.sendFailed'));

        const reader = res.body.getReader();
        const decoder = new TextDecoder();
        let buf = '';
        let result: ChatResponse | null = null;
        const handle = (block: string) => {
            const ev = parseSse(block);
            if (!ev) return;
            if (ev.event === 'stage') onStage((ev.data as { stage: ChatStage }).stage);
            else if (ev.event === 'result') result = ev.data as ChatResponse;
            else if (ev.event === 'error') {
                const d = ev.data as { status?: number; message?: string };
                throw new ApiError(d.status ?? 500, d.message || t('api.500'));
            }
        };
        try {
            for (;;) {
                const { value, done } = await reader.read();
                buf += decoder.decode(value, { stream: !done });
                const parts = buf.split(/\r?\n\r?\n/);
                buf = parts.pop() ?? '';
                parts.forEach(handle);
                if (done) break;
            }
            if (buf.trim()) handle(buf);
        } catch (e) {
            if (e instanceof ApiError || (e instanceof DOMException && e.name === 'AbortError')) throw e;
            throw new ApiError(0, t('api.offline'));
        }
        if (!result) throw new ApiError(0, t('chat.sendFailed'));
        return result;
    },
};
