import { http } from './http';
import type {
  ClassDetailDto,
  ClassRequestDto,
  ClassSummaryDto,
  MyApplicationDto,
  PostDetailDto,
  PostDto,
  ScheduleItemDto,
  SlotInput,
  TutorCardDto,
  WeeklyPattern,
  AccountStatus,
  AdminUserListItem,
  AuthResponse,
  CategoryDto,
  CreatedAccountResponse,
  GradeLevelDto,
  KycDocumentDto,
  KycDocumentType,
  KycRequestDto,
  MyProfile,
  OtpIssuedResponse,
  PagedResult,
  Role,
  SubjectDto,
  TeachingMode,
} from './types';

/** Mỗi nhóm hàm tương ứng 1 module backend (Identity, Profiles, Catalog). */

export const authApi = {
  register: (body: { fullName: string; email: string; phone: string; password: string; role: Exclude<Role, 'ADMIN'> }) =>
    http.post<OtpIssuedResponse>('/auth/register', body).then((r) => r.data),
  verifyOtp: (email: string, code: string) =>
    http.post<AuthResponse>('/auth/verify-otp', { email, code }).then((r) => r.data),
  resendOtp: (email: string) => http.post<OtpIssuedResponse>('/auth/resend-otp', { email }).then((r) => r.data),
  login: (identifier: string, password: string) =>
    http.post<AuthResponse>('/auth/login', { identifier, password }).then((r) => r.data),
  logout: (refreshToken: string) => http.post('/auth/logout', { refreshToken }),
  changePassword: (currentPassword: string, newPassword: string) =>
    http.post('/auth/change-password', { currentPassword, newPassword }),
};

export const meApi = {
  get: () => http.get<MyProfile>('/me').then((r) => r.data),
  updateProfile: (body: {
    fullName: string;
    gender?: string | null;
    birthDate?: string | null;
    address?: string | null;
    latitude?: number | null;
    longitude?: number | null;
    bio?: string | null;
  }) => http.put<MyProfile>('/me/profile', body).then((r) => r.data),
  uploadAvatar: (file: File) => {
    const form = new FormData();
    form.append('file', file);
    return http.post<MyProfile>('/me/avatar', form).then((r) => r.data);
  },
  updateTutorProfile: (body: {
    experienceYears: number;
    teachingFee: number;
    educationLevel?: string | null;
    university?: string | null;
    major?: string | null;
    teachingMode: TeachingMode;
    subjectIds: number[];
  }) => http.put<MyProfile>('/me/tutor-profile', body).then((r) => r.data),
  updateStudentProfile: (body: {
    grade?: string | null;
    parentName?: string | null;
    parentPhone?: string | null;
    learningGoal?: string | null;
    budgetMin?: number | null;
    budgetMax?: number | null;
    subjectIds: number[];
  }) => http.put<MyProfile>('/me/student-profile', body).then((r) => r.data),
  uploadKycDocument: (documentType: KycDocumentType, file: File) => {
    const form = new FormData();
    form.append('documentType', documentType);
    form.append('file', file);
    return http.post<KycDocumentDto>('/me/kyc-documents', form).then((r) => r.data);
  },
  deleteKycDocument: (id: number) => http.delete(`/me/kyc-documents/${id}`),
};

export const catalogApi = {
  categories: () => http.get<CategoryDto[]>('/catalog/categories').then((r) => r.data),
  subjects: (categoryId?: number) =>
    http.get<SubjectDto[]>('/catalog/subjects', { params: { categoryId } }).then((r) => r.data),
  gradeLevels: () => http.get<GradeLevelDto[]>('/catalog/grade-levels').then((r) => r.data),
};

export const adminApi = {
  users: (params: { role?: Role; status?: AccountStatus; search?: string; page?: number; pageSize?: number }) =>
    http.get<PagedResult<AdminUserListItem>>('/admin/users', { params }).then((r) => r.data),
  userDetail: (id: number) => http.get<MyProfile>(`/admin/users/${id}`).then((r) => r.data),
  updateNote: (id: number, note: string) => http.put(`/admin/users/${id}/note`, { note }),
  createAccount: (body: { fullName: string; email: string; phone: string; role: Role }) =>
    http.post<CreatedAccountResponse>('/admin/accounts', body).then((r) => r.data),
  changeStatus: (id: number, status: AccountStatus) => http.put(`/admin/accounts/${id}/status`, { status }),
  deleteAccount: (id: number) => http.delete(`/admin/accounts/${id}`),

  kycRequests: (status?: string) =>
    http.get<KycRequestDto[]>('/admin/kyc', { params: { status } }).then((r) => r.data),
  approveKyc: (tutorUserId: number) => http.post(`/admin/kyc/${tutorUserId}/approve`),
  rejectKyc: (tutorUserId: number, reason: string) => http.post(`/admin/kyc/${tutorUserId}/reject`, { reason }),

  categories: () => http.get<CategoryDto[]>('/admin/catalog/categories').then((r) => r.data),
  createCategory: (body: { name: string; description?: string; iconName?: string }) =>
    http.post<CategoryDto>('/admin/catalog/categories', body).then((r) => r.data),
  deleteCategory: (id: number) => http.delete(`/admin/catalog/categories/${id}`),
  subjects: (categoryId?: number) =>
    http.get<SubjectDto[]>('/admin/catalog/subjects', { params: { categoryId } }).then((r) => r.data),
  createSubject: (body: { categoryId: number; name: string; code: string; description?: string }) =>
    http.post<SubjectDto>('/admin/catalog/subjects', body).then((r) => r.data),
  deleteSubject: (id: number) => http.delete(`/admin/catalog/subjects/${id}`),
};

// ============================== Phase 2 ==============================

export interface TutorSearchParams {
  subjectId?: number;
  minFee?: number;
  maxFee?: number;
  minRating?: number;
  minExperience?: number;
  mode?: TeachingMode;
  gender?: 'Male' | 'Female';
  keyword?: string;
  latitude?: number | null;
  longitude?: number | null;
  maxDistanceKm?: number;
  budget?: number;
  sort?: 'best' | 'rating' | 'price_asc' | 'price_desc' | 'distance' | 'experience';
  page?: number;
  pageSize?: number;
}

/** Module Matching: tìm gia sư (lọc + xếp hạng), bài đăng, ứng tuyển, đặt lịch trực tiếp. */
export const tutorsApi = {
  search: (params: TutorSearchParams) =>
    http.get<PagedResult<TutorCardDto>>('/tutors', { params }).then((r) => r.data),
  get: (id: number) => http.get<TutorCardDto>(`/tutors/${id}`).then((r) => r.data),
};

export interface CreatePostBody {
  subjectId: number;
  title: string;
  description: string;
  preferredFee?: number | null;
  scheduleNote?: string | null;
  gradeLevel?: string | null;
  address?: string | null;
  latitude?: number | null;
  longitude?: number | null;
  teachingMode: TeachingMode;
  wantsTrial: boolean;
}

export const postsApi = {
  create: (body: CreatePostBody) => http.post<PostDto>('/posts', body).then((r) => r.data),
  mine: () => http.get<PostDto[]>('/posts/mine').then((r) => r.data),
  browse: (params: { subjectId?: number; mode?: string; minFee?: number; search?: string; page?: number; pageSize?: number }) =>
    http.get<PagedResult<PostDto>>('/posts', { params }).then((r) => r.data),
  detail: (id: number) => http.get<PostDetailDto>(`/posts/${id}`).then((r) => r.data),
  close: (id: number) => http.post(`/posts/${id}/close`),
  recommended: (id: number, top = 5) =>
    http.get<TutorCardDto[]>(`/posts/${id}/recommended-tutors`, { params: { top } }).then((r) => r.data),
  apply: (id: number, body: { message?: string; proposedFee?: number | null }) =>
    http.post<PostDetailDto>(`/posts/${id}/applications`, body).then((r) => r.data),
  withdraw: (id: number) => http.delete(`/posts/${id}/applications/mine`),
  accept: (id: number, applicationId: number) =>
    http.post<PostDetailDto>(`/posts/${id}/applications/${applicationId}/accept`).then((r) => r.data),
  reject: (id: number, applicationId: number) => http.post(`/posts/${id}/applications/${applicationId}/reject`),
  myApplications: () => http.get<MyApplicationDto[]>('/me/applications').then((r) => r.data),
};

export const classRequestsApi = {
  create: (body: {
    tutorUserId: number;
    subjectId: number;
    message?: string;
    proposedSchedule?: string;
    teachingMode: TeachingMode;
    address?: string;
    proposedFee?: number | null;
    isTrial: boolean;
  }) => http.post<ClassRequestDto>('/class-requests', body).then((r) => r.data),
  mine: () => http.get<ClassRequestDto[]>('/class-requests/mine').then((r) => r.data),
  accept: (id: number) => http.post<ClassRequestDto>(`/class-requests/${id}/accept`).then((r) => r.data),
  reject: (id: number, reason?: string) =>
    http.post<ClassRequestDto>(`/class-requests/${id}/reject`, { reason }).then((r) => r.data),
  cancel: (id: number) => http.post(`/class-requests/${id}/cancel`),
};

/** Module Classroom: lớp học, học thử, lịch học. */
export const classesApi = {
  mine: () => http.get<ClassSummaryDto[]>('/classes/mine').then((r) => r.data),
  detail: (id: number) => http.get<ClassDetailDto>(`/classes/${id}`).then((r) => r.data),
  confirm: (id: number) => http.post<ClassDetailDto>(`/classes/${id}/confirm`).then((r) => r.data),
  declineTrial: (id: number, reason?: string) =>
    http.post<ClassDetailDto>(`/classes/${id}/decline-trial`, { reason }).then((r) => r.data),
  cancel: (id: number, reason: string) => http.post<ClassDetailDto>(`/classes/${id}/cancel`, { reason }).then((r) => r.data),
  complete: (id: number) => http.post<ClassDetailDto>(`/classes/${id}/complete`).then((r) => r.data),
  addSessions: (id: number, body: { slots?: SlotInput[]; weekly?: WeeklyPattern; note?: string }) =>
    http.post<ClassDetailDto>(`/classes/${id}/sessions`, body).then((r) => r.data),
  reschedule: (id: number, sessionId: number, slot: SlotInput) =>
    http.put<ClassDetailDto>(`/classes/${id}/sessions/${sessionId}`, slot).then((r) => r.data),
  cancelSession: (id: number, sessionId: number, reason: string) =>
    http.post<ClassDetailDto>(`/classes/${id}/sessions/${sessionId}/cancel`, { reason }).then((r) => r.data),
  makeup: (id: number, sessionId: number, slot: SlotInput) =>
    http.post<ClassDetailDto>(`/classes/${id}/sessions/${sessionId}/makeup`, slot).then((r) => r.data),
  completeSession: (id: number, sessionId: number) =>
    http.post<ClassDetailDto>(`/classes/${id}/sessions/${sessionId}/complete`).then((r) => r.data),
  schedule: (from?: string, to?: string) =>
    http.get<ScheduleItemDto[]>('/me/schedule', { params: { from, to } }).then((r) => r.data),
};

/** Admin: bài đăng & lớp học. */
export const adminMatchingApi = {
  posts: (params: { status?: string; search?: string; page?: number; pageSize?: number }) =>
    http.get<PagedResult<PostDto>>('/admin/posts', { params }).then((r) => r.data),
  approvePost: (id: number) => http.post(`/admin/posts/${id}/approve`),
  rejectPost: (id: number, reason: string) => http.post(`/admin/posts/${id}/reject`, { reason }),
  classes: (params: { status?: string; page?: number; pageSize?: number }) =>
    http.get<PagedResult<ClassSummaryDto>>('/admin/classes', { params }).then((r) => r.data),
};
