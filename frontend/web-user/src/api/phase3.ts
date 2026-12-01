import { http } from './http';

/**
 * API Phase 3–4: Thông báo, Chat, Học phí/Hoa hồng, Đánh giá, Hỗ trợ, Dashboard gia sư.
 * Mỗi nhóm hàm tương ứng 1 module backend; kiểu dữ liệu khớp DTO trả về (camelCase).
 */

// ============================ Notification ============================
export interface NotificationDto {
  id: number;
  title: string;
  content: string;
  type: string;
  link: string | null;
  isRead: boolean;
  createdAt: string;
}

export interface MyNotifications {
  items: NotificationDto[];
  total: number;
  unread: number;
  page: number;
  pageSize: number;
}

export const notificationsApi = {
  list: (unreadOnly = false, pageSize = 50) =>
    http.get<MyNotifications>('/me/notifications', { params: { unreadOnly, pageSize } }).then((r) => r.data),
  markRead: (id: number) => http.post(`/me/notifications/${id}/read`),
  markAllRead: () => http.post('/me/notifications/read-all'),
  sendClassNotice: (classId: number, title: string, content: string) =>
    http.post(`/classes/${classId}/notices`, { title, content }).then((r) => r.data),
};

// ============================ Chat ============================
export interface ChatRoomDto {
  id: number;
  otherUserId: number;
  otherName: string;
  otherAvatarUrl: string | null;
  otherRole: string;
  otherOnline: boolean;
  otherLastReadAt: string | null;
  lastMessagePreview: string | null;
  lastMessageAt: string | null;
  unreadCount: number;
  contactSharingAllowed: boolean;
}

export interface ChatMessageDto {
  id: number;
  roomId: number;
  senderUserId: number;
  content: string | null;
  attachmentUrl: string | null;
  attachmentName: string | null;
  attachmentType: string | null;
  isMasked: boolean;
  createdAt: string;
}

export const chatApi = {
  rooms: () => http.get<ChatRoomDto[]>('/chat/rooms').then((r) => r.data),
  open: (userId: number) => http.post<ChatRoomDto>('/chat/rooms', { userId }).then((r) => r.data),
  messages: (roomId: number, beforeId?: number) =>
    http.get<ChatMessageDto[]>(`/chat/rooms/${roomId}/messages`, { params: { beforeId, take: 50 } }).then((r) => r.data),
  send: (roomId: number, content: string) =>
    http.post<ChatMessageDto>(`/chat/rooms/${roomId}/messages`, { content }).then((r) => r.data),
  sendFile: (roomId: number, file: File, content?: string) => {
    const form = new FormData();
    form.append('file', file);
    if (content) form.append('content', content);
    return http.post<ChatMessageDto>(`/chat/rooms/${roomId}/attachments`, form).then((r) => r.data);
  },
  markRead: (roomId: number) => http.post(`/chat/rooms/${roomId}/read`),
};

// ============================ Billing ============================
export interface ClassBillingDto {
  classId: number;
  tutorUserId: number;
  tutorName: string;
  studentUserId: number;
  studentName: string;
  subjectName: string;
  feePerSession: number;
  billingDay: number | null;
  isActive: boolean;
}

export type PaymentStatus = 'Pending' | 'StudentConfirmed' | 'Paid' | 'Overdue';

export interface PaymentDto {
  id: number;
  classId: number;
  period: string;
  sessions: number;
  amount: number;
  dueDate: string;
  status: PaymentStatus;
  studentConfirmedAt: string | null;
  paidAt: string | null;
  note: string | null;
  tutorName: string;
  studentName: string;
  subjectName: string;
}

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

export interface TutorIncomeStats {
  incomeThisMonth: number;
  unpaidTuition: number;
  commissionDue: number;
  incomeByMonth: Record<string, number>;
}

export interface MyBillingDto {
  classes: ClassBillingDto[];
  payments: PaymentDto[];
  commissions: CommissionDto[];
  income: TutorIncomeStats | null;
}

export const billingApi = {
  mine: () => http.get<MyBillingDto>('/billing/me').then((r) => r.data),
  setBillingDay: (classId: number, day: number) => http.put(`/billing/classes/${classId}/billing-day`, { day }),
  createPayment: (classId: number, sessions: number | null, note: string | null) =>
    http.post<PaymentDto>(`/billing/classes/${classId}/payments`, { sessions, note }).then((r) => r.data),
  confirm: (paymentId: number) => http.post(`/billing/payments/${paymentId}/confirm`),
};

// ============================ Reviews ============================
export interface ReviewDto {
  id: number;
  tutorUserId: number;
  tutorName: string;
  studentUserId: number | null;
  studentName: string;
  studentAvatarUrl: string | null;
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
  tutorRepliedAt: string | null;
  openReports: number;
  createdAt: string;
}

export interface ReviewSummary {
  average: number;
  total: number;
  expertise: number;
  method: number;
  attitude: number;
  punctuality: number;
  distribution: Record<string, number>;
}

export interface TutorReviews {
  summary: ReviewSummary;
  items: ReviewDto[];
}

export interface EligibleClassDto {
  classId: number;
  tutorUserId: number;
  tutorName: string;
  tutorAvatarUrl: string | null;
  subjectName: string;
  classStatus: string;
}

export interface WriteReviewInput {
  classId: number;
  expertise: number;
  method: number;
  attitude: number;
  punctuality: number;
  content: string | null;
  isAnonymous: boolean;
}

export const reviewsApi = {
  ofTutor: (tutorId: number) => http.get<TutorReviews>(`/tutors/${tutorId}/reviews`).then((r) => r.data),
  aboutMe: () => http.get<TutorReviews>('/reviews/about-me').then((r) => r.data),
  mine: () => http.get<ReviewDto[]>('/reviews/mine').then((r) => r.data),
  eligible: () => http.get<EligibleClassDto[]>('/reviews/eligible').then((r) => r.data),
  write: (body: WriteReviewInput) => http.post<ReviewDto>('/reviews', body).then((r) => r.data),
  reply: (reviewId: number, reply: string) => http.post(`/reviews/${reviewId}/reply`, { reply }),
  report: (reviewId: number, reason: string) => http.post(`/reviews/${reviewId}/report`, { reason }),
};

// ============================ Support ============================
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
  priority: string;
  status: 'Open' | 'InProgress' | 'Resolved' | 'Closed';
  createdAt: string;
  lastActivityAt: string;
  messageCount: number;
  lastMessage: string | null;
  messages: TicketMessageDto[] | null;
}

export const supportApi = {
  mine: () => http.get<TicketDto[]>('/support/tickets').then((r) => r.data),
  get: (id: number) => http.get<TicketDto>(`/support/tickets/${id}`).then((r) => r.data),
  create: (title: string, category: string, content: string, file?: File | null) => {
    const form = new FormData();
    form.append('title', title);
    form.append('category', category);
    form.append('content', content);
    if (file) form.append('file', file);
    return http.post<TicketDto>('/support/tickets', form).then((r) => r.data);
  },
  reply: (id: number, content: string, file?: File | null) => {
    const form = new FormData();
    form.append('content', content);
    if (file) form.append('file', file);
    return http.post<TicketDto>(`/support/tickets/${id}/messages`, form).then((r) => r.data);
  },
  close: (id: number) => http.post(`/support/tickets/${id}/close`),
};

// ============================ Tutor dashboard ============================
export interface Insight {
  category: string;
  severity: 'info' | 'success' | 'warning' | 'danger';
  title: string;
  detail: string;
}

export interface TutorDashboardDto {
  teaching: {
    activeStudents: number;
    activeClasses: number;
    totalClasses: number;
    teachingHoursByMonth: Record<string, number>;
    completedSessions: number;
    cancelledSessions: number;
    sessionsByHourOfDay: Record<string, number>;
  };
  income: TutorIncomeStats;
  ratingAvg: number;
  totalReviews: number;
  isKycVerified: boolean;
  todaySessions: { name: string; value: number }[];
  suggestions: Insight[];
}

export const dashboardApi = {
  tutor: () => http.get<TutorDashboardDto>('/tutor/dashboard').then((r) => r.data),
};
