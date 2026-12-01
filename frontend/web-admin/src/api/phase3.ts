import { http } from './http';

/** API quản trị Phase 3–4: Analytics, Billing, Reviews, Moderation, Notification, Support. */

export interface Insight {
  category: string;
  severity: 'info' | 'success' | 'warning' | 'danger';
  title: string;
  detail: string;
}

export interface NamedValue {
  name: string;
  value: number;
}

export interface AdminDashboard {
  users: {
    totalUsers: number;
    tutors: number;
    students: number;
    admins: number;
    verifiedTutors: number;
    pendingKyc: number;
    newUsersByMonth: Record<string, number>;
    usersByDistrict: Record<string, number>;
  };
  matching: {
    totalPosts: number;
    openPosts: number;
    matchedPosts: number;
    pendingReviewPosts: number;
    totalRequests: number;
    acceptedRequests: number;
    postsByHourOfDay: Record<string, number>;
  };
  classroom: {
    totalClasses: number;
    byStatus: Record<string, number>;
    sessionsByHourOfDay: Record<string, number>;
    classesCreatedByMonth: Record<string, number>;
  };
  revenue: RevenueStats;
  reviews: { totalReviews: number; hiddenReviews: number; pendingReview: number; openReports: number; averageRating: number };
  openTickets: number;
  postsBySubject: NamedValue[];
  activeClassesBySubject: NamedValue[];
  supplyDemand: NamedValue[];
  insights: Insight[];
}

export interface RevenueStats {
  totalCommissionPaid: number;
  totalCommissionPending: number;
  totalCommissionOverdue: number;
  totalTuitionPaid: number;
  commissionPaidByMonth: Record<string, number>;
  tuitionPaidByMonth: Record<string, number>;
}

export interface LogDto {
  id: number;
  userId: number | null;
  userName: string | null;
  action: string;
  module: string;
  description: string | null;
  ipAddress: string | null;
  createdAt: string;
}

export interface ActivityItem {
  action: string;
  module: string;
  description: string | null;
  ipAddress: string | null;
  createdAt: string;
}

export const analyticsApi = {
  dashboard: () => http.get<AdminDashboard>('/admin/analytics/dashboard').then((r) => r.data),
  aiInsight: () => http.get<{ enabled: boolean; engine: string; text: string }>('/admin/analytics/ai-insight').then((r) => r.data),
  logs: (params: { userId?: number; module?: string; take?: number }) =>
    http.get<LogDto[]>('/admin/analytics/logs', { params }).then((r) => r.data),
  userActivity: (userId: number) => http.get<ActivityItem[]>(`/admin/analytics/users/${userId}/activity`).then((r) => r.data),
};

export interface CommissionDto {
  id: number;
  classId: number;
  tutorUserId: number;
  tutorName: string;
  studentName: string;
  baseAmount: number;
  rate: number;
  amount: number;
  dueDate: string;
  status: 'Pending' | 'Paid' | 'Overdue';
  paidAt: string | null;
  policyName: string;
  createdAt: string;
}

export const billingAdminApi = {
  commissions: (status?: string) => http.get<CommissionDto[]>('/admin/billing/commissions', { params: { status } }).then((r) => r.data),
  markPaid: (id: number) => http.post(`/admin/billing/commissions/${id}/mark-paid`),
  revenue: () => http.get<RevenueStats>('/admin/billing/revenue').then((r) => r.data),
};

export interface ReviewDto {
  id: number;
  tutorUserId: number;
  tutorName: string;
  studentUserId: number | null;
  studentName: string;
  classId: number;
  expertise: number;
  method: number;
  attitude: number;
  punctuality: number;
  rating: number;
  content: string | null;
  isAnonymous: boolean;
  status: 'Published' | 'PendingReview' | 'Hidden';
  sentimentScore: number | null;
  flagReason: string | null;
  tutorReply: string | null;
  openReports: number;
  createdAt: string;
}

export interface ReportDto {
  id: number;
  reviewId: number;
  reporterUserId: number;
  reporterName: string;
  reason: string;
  status: 'Open' | 'Resolved' | 'Dismissed';
  resolutionNote: string | null;
  createdAt: string;
}

export const reviewsAdminApi = {
  list: (status?: string, reported = false) => http.get<ReviewDto[]>('/admin/reviews', { params: { status, reported } }).then((r) => r.data),
  hide: (id: number, reason: string) => http.post(`/admin/reviews/${id}/hide`, { reason }),
  show: (id: number) => http.post(`/admin/reviews/${id}/show`),
  reports: (status?: string) => http.get<ReportDto[]>('/admin/reviews/reports', { params: { status } }).then((r) => r.data),
  dismiss: (id: number, reason: string) => http.post(`/admin/reviews/reports/${id}/dismiss`, { reason }),
};

export interface ModerationItemDto {
  id: number;
  targetType: 'Post' | 'Review' | 'Bio';
  targetId: number;
  authorUserId: number;
  authorName: string;
  content: string;
  reasons: string[];
  matches: string[];
  status: 'Pending' | 'Approved' | 'Rejected';
  note: string | null;
  createdAt: string;
  reviewedAt: string | null;
}

export const moderationApi = {
  queue: (status?: string, type?: string) => http.get<ModerationItemDto[]>('/admin/moderation', { params: { status, type } }).then((r) => r.data),
  approve: (id: number) => http.post(`/admin/moderation/${id}/approve`),
  reject: (id: number, note: string) => http.post(`/admin/moderation/${id}/reject`, { note }),
};

export interface CampaignDto {
  id: number;
  title: string;
  content: string;
  audience: string;
  classId: number | null;
  totalRecipients: number;
  readCount: number;
  createdAt: string;
}

export const notificationAdminApi = {
  campaigns: () => http.get<CampaignDto[]>('/admin/notifications/campaigns').then((r) => r.data),
  send: (title: string, content: string, audience: string) =>
    http.post<CampaignDto>('/admin/notifications/campaigns', { title, content, audience }).then((r) => r.data),
};

export interface TicketMessageDto {
  id: number;
  senderUserId: number;
  senderName: string;
  fromAdmin: boolean;
  content: string | null;
  attachmentUrl: string | null;
  attachmentName: string | null;
  createdAt: string;
}

export interface TicketDto {
  id: number;
  ownerUserId: number;
  ownerName: string;
  ownerRole: string;
  title: string;
  category: string;
  priority: 'Low' | 'Normal' | 'High' | 'Urgent';
  status: 'Open' | 'InProgress' | 'Resolved' | 'Closed';
  createdAt: string;
  lastActivityAt: string;
  messageCount: number;
  lastMessage: string | null;
  messages: TicketMessageDto[] | null;
}

export const supportAdminApi = {
  list: (status?: string, priority?: string) =>
    http.get<TicketDto[]>('/admin/support/tickets', { params: { status, priority } }).then((r) => r.data),
  get: (id: number) => http.get<TicketDto>(`/support/tickets/${id}`).then((r) => r.data),
  reply: (id: number, content: string) => {
    const form = new FormData();
    form.append('content', content);
    return http.post<TicketDto>(`/support/tickets/${id}/messages`, form).then((r) => r.data);
  },
  update: (id: number, body: { status?: string; priority?: string }) => http.patch(`/admin/support/tickets/${id}`, body),
};
