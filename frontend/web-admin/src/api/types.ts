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

// ============================== Phase 2: Matching ==============================
export type PostStatus = 'PendingReview' | 'Open' | 'Matched' | 'Expired' | 'Closed' | 'Cancelled';
export type ApplicationStatus = 'Pending' | 'Accepted' | 'Rejected' | 'Withdrawn';
export type ClassRequestStatus = 'Pending' | 'Accepted' | 'Rejected' | 'Cancelled';

export interface PersonDto {
  id: number;
  fullName: string;
  avatarUrl?: string | null;
}

export interface TutorCardDto {
  userId: number;
  fullName: string;
  avatarUrl?: string | null;
  gender?: Gender | null;
  bio?: string | null;
  address?: string | null;
  experienceYears: number;
  teachingFee: number;
  ratingAvg: number;
  totalReviews: number;
  responseRate: number;
  trustedBadge: boolean;
  isKycVerified: boolean;
  teachingMode: TeachingMode;
  educationLevel?: string | null;
  university?: string | null;
  major?: string | null;
  subjects: SubjectRef[];
  matchScore: number;
  distanceKm?: number | null;
  scoreBreakdown: Record<string, number>;
}

export interface PostDto {
  id: number;
  title: string;
  description: string;
  subjectId: number;
  subjectName: string;
  preferredFee?: number | null;
  scheduleNote?: string | null;
  gradeLevel?: string | null;
  address?: string | null;
  teachingMode: TeachingMode;
  wantsTrial: boolean;
  status: PostStatus;
  moderationNote?: string | null;
  expiresAt: string;
  createdAt: string;
  applicationCount: number;
  student: PersonDto;
  matchedTutor?: PersonDto | null;
  myApplicationStatus?: ApplicationStatus | null;
}

export interface ApplicantDto {
  id: number;
  tutorUserId: number;
  fullName: string;
  avatarUrl?: string | null;
  ratingAvg: number;
  totalReviews: number;
  trustedBadge: boolean;
  experienceYears: number;
  teachingFee: number;
  message?: string | null;
  proposedFee?: number | null;
  status: ApplicationStatus;
  appliedAt: string;
}

export interface PostDetailDto {
  post: PostDto;
  applications: ApplicantDto[];
}

export interface MyApplicationDto {
  applicationId: number;
  status: ApplicationStatus;
  proposedFee?: number | null;
  message?: string | null;
  appliedAt: string;
  post: PostDto;
}

export interface ClassRequestDto {
  id: number;
  student: PersonDto;
  tutor: PersonDto;
  subjectId: number;
  subjectName: string;
  message?: string | null;
  proposedSchedule?: string | null;
  teachingMode: TeachingMode;
  address?: string | null;
  proposedFee: number;
  isTrial: boolean;
  status: ClassRequestStatus;
  rejectReason?: string | null;
  createdAt: string;
  respondedAt?: string | null;
}

// ============================== Phase 2: Classroom ==============================
export type ClassStatus = 'Pending' | 'Trial' | 'Active' | 'Completed' | 'Cancelled';
export type SessionStatus = 'Upcoming' | 'Completed' | 'Cancelled';

export interface SessionDto {
  id: number;
  classId: number;
  startTime: string;
  endTime: string;
  status: SessionStatus;
  note?: string | null;
  isMakeup: boolean;
  makeupOfSessionId?: number | null;
  cancelReason?: string | null;
}

export interface ClassSummaryDto {
  id: number;
  subjectId: number;
  subjectName: string;
  tutor: PersonDto;
  student: PersonDto;
  tuitionFee: number;
  teachingMode: string;
  address?: string | null;
  status: ClassStatus;
  trialSessions: number;
  sourceType: 'Post' | 'Request';
  startDate: string;
  endDate?: string | null;
  createdAt: string;
  confirmedAt?: string | null;
  cancelReason?: string | null;
  totalSessions: number;
  completedSessions: number;
  nextSession?: SessionDto | null;
}

export interface ClassDetailDto {
  class: ClassSummaryDto;
  scheduleNote?: string | null;
  sessions: SessionDto[];
}

export interface ScheduleItemDto {
  sessionId: number;
  classId: number;
  subjectName: string;
  counterpart: PersonDto;
  teachingMode: string;
  address?: string | null;
  startTime: string;
  endTime: string;
  status: SessionStatus;
  isMakeup: boolean;
  classStatus: ClassStatus;
}

export interface SlotInput {
  start: string;
  end: string;
}

export interface WeeklyPattern {
  startDate: string;
  days: number[];
  startTime: string;
  durationMinutes: number;
  weeks: number;
  timeZoneOffsetMinutes: number;
}
