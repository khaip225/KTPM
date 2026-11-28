import { http } from './http';
import type {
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
