/** DTO khớp với backend ASP.NET Core (JSON camelCase). */

export type Role = 'ADMIN' | 'TUTOR' | 'STUDENT';
export type AccountStatus = 'Pending' | 'Active' | 'Disabled' | 'Banned';
export type KycStatus = 'None' | 'Pending' | 'Approved' | 'Rejected';
export type KycDocumentType = 'IdCard' | 'StudentCard' | 'Degree' | 'Certificate';
export type TeachingMode = 'Online' | 'Offline' | 'Both';
export type Gender = 'Male' | 'Female' | 'Other';

export interface AccountDto {
  id: number;
  email: string;
  phone: string;
  role: Role;
  status: AccountStatus;
  emailVerified: boolean;
}

export interface AuthResponse {
  accessToken: string;
  accessTokenExpiresAt: string;
  refreshToken: string;
  refreshTokenExpiresAt: string;
  account: AccountDto;
}

export interface OtpIssuedResponse {
  accountId: number;
  email: string;
  channel: string;
  expiresAt: string;
  /** Chỉ có khi backend chạy Development với Otp:ExposeInResponse = true. */
  devOtp?: string | null;
}

export interface SubjectRef {
  id: number;
  name: string;
}

export interface KycDocumentDto {
  id: number;
  documentType: KycDocumentType;
  fileUrl: string;
  fileName: string;
  status: 'Pending' | 'Approved' | 'Rejected';
  adminNote?: string | null;
  createdAt: string;
}

export interface TutorProfileDto {
  experienceYears: number;
  teachingFee: number;
  educationLevel?: string | null;
  university?: string | null;
  major?: string | null;
  teachingMode: TeachingMode;
  ratingAvg: number;
  totalReviews: number;
  trustedBadge: boolean;
  isKycVerified: boolean;
  kycStatus: KycStatus;
  kycRejectReason?: string | null;
  subjects: SubjectRef[];
  kycDocuments: KycDocumentDto[];
}

export interface StudentProfileDto {
  grade: string;
  parentName?: string | null;
  parentPhone?: string | null;
  learningGoal?: string | null;
  budgetMin?: number | null;
  budgetMax?: number | null;
  subjects: SubjectRef[];
}

export interface MyProfile {
  id: number;
  email: string;
  phone: string;
  role: Role;
  accountStatus: AccountStatus;
  fullName: string;
  gender?: Gender | null;
  birthDate?: string | null;
  avatarUrl?: string | null;
  address?: string | null;
  latitude?: number | null;
  longitude?: number | null;
  bio?: string | null;
  createdAt: string;
  tutor?: TutorProfileDto | null;
  student?: StudentProfileDto | null;
  adminNote?: string | null;
  lastLoginAt?: string | null;
  emailVerified?: boolean | null;
}

export interface CategoryDto {
  id: number;
  name: string;
  description?: string | null;
  iconName: string;
  status: 'Active' | 'Disabled';
  subjectCount: number;
}

export interface SubjectDto {
  id: number;
  categoryId: number;
  categoryName: string;
  name: string;
  code: string;
  description?: string | null;
  status: 'Active' | 'Disabled';
  tutorCount: number;
}

export interface GradeLevelDto {
  id: number;
  name: string;
  sortOrder: number;
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  total: number;
  totalPages: number;
}

export interface AdminUserListItem {
  id: number;
  fullName: string;
  email: string;
  phone: string;
  role: Role;
  status: AccountStatus;
  avatarUrl?: string | null;
  gender?: Gender | null;
  address?: string | null;
  createdAt: string;
  grade?: string | null;
  parentName?: string | null;
  isKycVerified?: boolean | null;
}

export interface KycRequestDto {
  tutorUserId: number;
  fullName: string;
  avatarUrl?: string | null;
  email: string;
  phone: string;
  university?: string | null;
  major?: string | null;
  status: KycStatus;
  submittedAt?: string | null;
  rejectReason?: string | null;
  documents: KycDocumentDto[];
}

export interface CreatedAccountResponse {
  account: AccountDto;
  temporaryPassword: string;
}
