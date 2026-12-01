import type {
  AccountStatus,
  AdminUserListItem,
  CategoryDto,
  ClassSummaryDto,
  PostDto,
  KycRequestDto,
  MyProfile,
  Role,
  SubjectDto,
} from '../api/types';
import { avatarOf, formatDate, formatDateTime } from '../lib/format';
import type { Category, KycRequest, Subject, TutorClass, TutorPost, User } from '../types';

/**
 * Adapter pattern phía FE: chuyển DTO của API → model mà các component giao diện có sẵn đang dùng,
 * nhờ vậy giữ nguyên toàn bộ UI cũ mà không phải viết lại.
 */

const ROLE_TO_UI: Record<Role, User['role']> = { ADMIN: 'Admin', TUTOR: 'Tutor', STUDENT: 'Student' };
const UI_TO_ROLE: Record<User['role'], Role> = { Admin: 'ADMIN', Tutor: 'TUTOR', Student: 'STUDENT' };

const STATUS_TO_UI: Record<AccountStatus, User['status']> = {
  Active: 'Active',
  Pending: 'Pending',
  Disabled: 'Suspended',
  Banned: 'Suspended',
};

export const toApiRole = (role: User['role']): Role => UI_TO_ROLE[role];

/** UI chỉ có nút khoá/mở khoá → Suspended = Disabled. */
export const toApiStatus = (status: User['status']): AccountStatus => (status === 'Active' ? 'Active' : 'Disabled');

const GENDER_LABEL: Record<string, string> = { Male: 'Nam', Female: 'Nữ', Other: 'Khác' };

export function listItemToUser(u: AdminUserListItem): User {
  return {
    id: String(u.id),
    name: u.fullName,
    email: u.email,
    phone: u.phone,
    role: ROLE_TO_UI[u.role],
    status: STATUS_TO_UI[u.status],
    avatarUrl: avatarOf(u.fullName, u.avatarUrl),
    createdAt: formatDate(u.createdAt),
    parent: u.parentName ?? undefined,
    gradeLevel: u.grade || undefined,
    details: {
      personalInfo: {
        gender: u.gender ? GENDER_LABEL[u.gender] : 'Chưa cập nhật',
        dob: '—',
        address: u.address ?? 'Chưa cập nhật',
      },
    },
  };
}

export function detailToUser(p: MyProfile): User {
  const subjects = p.tutor?.subjects ?? p.student?.subjects ?? [];
  return {
    id: String(p.id),
    name: p.fullName,
    email: p.email,
    phone: p.phone,
    role: ROLE_TO_UI[p.role],
    status: STATUS_TO_UI[p.accountStatus],
    avatarUrl: avatarOf(p.fullName, p.avatarUrl),
    createdAt: formatDate(p.createdAt),
    parent: p.student?.parentName ?? undefined,
    gradeLevel: p.student?.grade || undefined,
    details: {
      accountInfo: {
        username: p.email.split('@')[0],
        registrationDate: formatDate(p.createdAt),
        lastLogin: p.lastLoginAt ? formatDateTime(p.lastLoginAt) : 'Chưa đăng nhập',
        secureLevel: p.emailVerified ? 'Đã xác thực email (OTP)' : 'Chưa xác thực email',
      },
      personalInfo: {
        gender: p.gender ? GENDER_LABEL[p.gender] : 'Chưa cập nhật',
        dob: formatDate(p.birthDate),
        address: p.address ?? 'Chưa cập nhật',
        education: [p.tutor?.educationLevel, p.tutor?.university].filter(Boolean).join(' — ') || undefined,
        specialization: p.tutor?.major ?? undefined,
        skills: subjects.map((s) => s.name),
        bio: p.bio ?? undefined,
      },
      // Nhật ký hoạt động (system_logs) thuộc module Analytics — bổ sung ở phase sau.
      activityHistory: [],
      adminNotes: p.adminNote ?? '',
    },
  };
}

export function toUiCategory(c: CategoryDto): Category {
  return { id: String(c.id), name: c.name, iconName: c.iconName, count: c.subjectCount };
}

export function toUiSubject(s: SubjectDto): Subject {
  return {
    id: String(s.id),
    name: s.name,
    categoryId: String(s.categoryId),
    code: s.code,
    tutorsCount: s.tutorCount,
    classesCount: 0, // Số lớp thuộc module Classroom (Phase 2)
    status: s.status === 'Active' ? 'Active' : 'Inactive',
    description: s.description ?? '',
  };
}

/** PostDto (Matching) → TutorPost của màn Quản lý bài đăng. */
export function toUiPost(p: PostDto): TutorPost {
  const status: TutorPost['status'] =
    p.status === 'Matched' ? 'MATCHED' : p.status === 'Expired' ? 'EXPIRED' : p.status === 'Closed' || p.status === 'Cancelled' ? 'CANCELLED' : 'OPEN';
  const approval: TutorPost['approval'] =
    p.status === 'PendingReview' ? 'PENDING' : p.status === 'Closed' && p.moderationNote ? 'REJECTED' : 'APPROVED';
  return {
    id: String(p.id),
    title: p.title,
    studentName: p.student.fullName,
    studentAvatar: avatarOf(p.student.fullName, p.student.avatarUrl),
    subject: p.subjectName,
    fee: p.preferredFee ? `${p.preferredFee.toLocaleString('vi-VN')}đ/buổi` : 'Thoả thuận',
    date: formatDate(p.createdAt),
    status,
    approval,
  };
}

/** ClassSummaryDto (Classroom) → TutorClass của màn Quản lý lớp học. */
export function toUiClass(c: ClassSummaryDto): TutorClass {
  return {
    id: String(c.id),
    tutorName: c.tutor.fullName,
    studentName: c.student.fullName,
    subject: c.subjectName,
    fee: `${c.tuitionFee.toLocaleString('vi-VN')}đ/buổi`,
    startDate: formatDate(c.startDate),
    status: c.status.toUpperCase() as TutorClass['status'],
  };
}

export function toUiKycRequest(k: KycRequestDto): KycRequest {
  const fileOf = (...types: string[]) => k.documents.find((d) => types.includes(d.documentType))?.fileUrl ?? '';
  return {
    id: String(k.tutorUserId),
    tutorName: k.fullName,
    tutorAvatar: avatarOf(k.fullName, k.avatarUrl),
    email: k.email,
    phone: k.phone,
    major: k.major ?? 'Chưa cập nhật',
    university: k.university ?? 'Chưa cập nhật',
    submittedAt: formatDateTime(k.submittedAt),
    status: k.status === 'Approved' ? 'Approved' : k.status === 'Rejected' ? 'Rejected' : 'Pending',
    rejectReason: k.rejectReason ?? undefined,
    documents: {
      idCardFront: fileOf('IdCard'),
      studentCard: fileOf('StudentCard'),
      degreeCert: fileOf('Degree', 'Certificate'),
    },
  };
}
