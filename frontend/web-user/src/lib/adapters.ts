import type { TutorCardDto } from '../api/types';
import type { Tutor } from '../types';
import { avatarOf } from './format';

/**
 * Adapter pattern phía FE: DTO gia sư từ API (đã xếp hạng) → model `Tutor` mà các thẻ gia sư,
 * modal chi tiết và form đặt lịch có sẵn đang dùng. Nhờ vậy giữ nguyên giao diện cũ.
 */
export function toTutor(t: TutorCardDto): Tutor {
  const format: Tutor['format'] =
    t.teachingMode === 'Online' ? ['Online'] : t.teachingMode === 'Offline' ? ['Tại nhà'] : ['Tại nhà', 'Online'];

  return {
    id: String(t.userId),
    userId: t.userId,
    name: t.fullName,
    avatar: avatarOf(t.fullName, t.avatarUrl),
    subject: t.subjects.map((s) => s.name).join(', '),
    subjectOptions: t.subjects,
    rating: Number(t.ratingAvg.toFixed(1)),
    reviewsCount: t.totalReviews,
    price: t.teachingFee,
    experience: `${t.experienceYears} năm kinh nghiệm`,
    degree: t.educationLevel ?? undefined,
    university: t.university ?? undefined,
    department: t.major ?? undefined,
    distance:
      t.distanceKm != null ? `${t.distanceKm.toLocaleString('vi-VN')} km` : t.teachingMode === 'Online' ? 'Online' : t.address ?? '—',
    trusted: t.trustedBadge,
    topTutor: t.ratingAvg >= 4.8 && t.totalReviews >= 20,
    fastResponse: t.responseRate >= 95,
    gender: t.gender === 'Male' ? 'Nam' : t.gender === 'Female' ? 'Nữ' : 'Tất cả',
    format,
    bio: t.bio ?? undefined,
    responseRate: t.responseRate > 0 ? `${t.responseRate}%` : 'Mới',
    matchScore: t.matchScore,
    teachingMode: t.teachingMode,
  };
}

export const teachingModeLabel: Record<string, string> = {
  Online: 'Online',
  Offline: 'Tại nhà',
  Both: 'Tại nhà & Online',
};

export const classStatusLabel: Record<string, { text: string; cls: string }> = {
  Pending: { text: 'Chờ xác nhận', cls: 'bg-amber-50 text-amber-800 border-amber-200' },
  Trial: { text: 'Đang học thử', cls: 'bg-violet-50 text-violet-800 border-violet-200' },
  Active: { text: 'Đang học', cls: 'bg-emerald-50 text-emerald-800 border-emerald-200' },
  Completed: { text: 'Đã kết thúc', cls: 'bg-slate-100 text-slate-600 border-slate-200' },
  Cancelled: { text: 'Đã huỷ', cls: 'bg-red-50 text-red-700 border-red-200' },
};

export const postStatusLabel: Record<string, { text: string; cls: string }> = {
  PendingReview: { text: 'Chờ duyệt nội dung', cls: 'bg-amber-100 text-amber-800' },
  Open: { text: 'Đang tìm gia sư', cls: 'bg-emerald-100 text-emerald-800' },
  Matched: { text: 'Đã chọn gia sư', cls: 'bg-blue-100 text-blue-800' },
  Expired: { text: 'Hết hạn', cls: 'bg-gray-100 text-gray-600' },
  Closed: { text: 'Đã đóng', cls: 'bg-gray-100 text-gray-600' },
  Cancelled: { text: 'Đã huỷ', cls: 'bg-gray-100 text-gray-600' },
};

export const applicationStatusLabel: Record<string, { text: string; cls: string }> = {
  Pending: { text: 'Chờ học viên chọn', cls: 'bg-amber-50 text-amber-800' },
  Accepted: { text: 'Được chọn', cls: 'bg-emerald-50 text-emerald-800' },
  Rejected: { text: 'Không được chọn', cls: 'bg-gray-100 text-gray-600' },
  Withdrawn: { text: 'Đã rút', cls: 'bg-gray-100 text-gray-600' },
};

/** "yyyy-MM-ddTHH:mm" (input datetime-local, giờ địa phương) → ISO có múi giờ để backend hiểu đúng. */
export function localInputToIso(value: string): string {
  return new Date(value).toISOString();
}

export function formatTimeRange(startIso: string, endIso: string): string {
  const start = new Date(startIso);
  const end = new Date(endIso);
  const day = start.toLocaleDateString('vi-VN', { weekday: 'short', day: '2-digit', month: '2-digit' });
  const time = (d: Date) => d.toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' });
  return `${day} · ${time(start)}–${time(end)}`;
}
