/**
 * @license
 * SPDX-License-Identifier: Apache-2.0
 */

import React, { useState, useEffect, useMemo, useDeferredValue, useCallback } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useAuth } from './auth/AuthContext';
import { catalogApi, classRequestsApi, meApi, postsApi, tutorsApi } from './api/services';
import { toTutor } from './lib/adapters';
import MyPostsPage from './pages/student/MyPostsPage';
import MyClassesPage from './pages/shared/MyClassesPage';
import TutorBoardPage from './pages/tutor/TutorBoardPage';
import type { BookingData } from './components/BookingModal';
import type { NewPostInput } from './components/CreatePostView';
import { avatarOf, roleLabel } from './lib/format';
import TutorProfilePage from './pages/tutor/TutorProfilePage';
import ChatPage from './pages/shared/ChatPage';
import NotificationsPage, { useNotificationsLive } from './pages/shared/NotificationsPage';
import SupportPage from './pages/shared/SupportPage';
import TuitionPage from './pages/shared/TuitionPage';
import StudentReviewsPage from './pages/student/StudentReviewsPage';
import TutorReviewsPage from './pages/tutor/TutorReviewsPage';
import TutorDashboardPage from './pages/tutor/TutorDashboardPage';
import { chatApi, type NotificationDto } from './api/phase3';
import { HUBS, useHubEvent } from './lib/realtime';
import AppShell from './components/layout/AppShell';
import StudentDashboardPage from './pages/student/StudentDashboardPage';
import { isViewAllowed, navGroupsFor, TRANSIENT_VIEWS, VIEW_PATHS, viewFromPath, viewTitle, type View } from './app/navigation';
import { Tutor, BookingRequest, UserPost, ChatThread, AppNotification, UserProfile, SupportTicket, Review } from './types';
import {
  INITIAL_TUTORS,
  INITIAL_POSTS,
  INITIAL_NOTIFICATIONS,
  INITIAL_CHATS,
  INITIAL_PROFILE,
  INITIAL_REVIEWS
} from './data';

// Import modular screens
import BookingModal from './components/BookingModal';
import CreatePostView from './components/CreatePostView';
import ProfileSettingsView from './components/ProfileSettingsView';
import ClassDetailsView from './components/ClassDetailsView';
import TrialConfirmationModal from './components/TrialConfirmationModal';

// Icons
import { Bell, Bookmark, Clock, Compass, Search, SlidersHorizontal, Sparkles, Star, X } from 'lucide-react';

export default function App() {
  // State
  const [tutors, setTutors] = useState<Tutor[]>(INITIAL_TUTORS);
  const [posts, setPosts] = useState<UserPost[]>(INITIAL_POSTS);
  const [chats, setChats] = useState<ChatThread[]>(INITIAL_CHATS);
  const [notifications, setNotifications] = useState<AppNotification[]>(INITIAL_NOTIFICATIONS);
  // Người dùng đăng nhập thật (ProtectedRoute đảm bảo đã có hồ sơ).
  const { profile: me, setProfile: setMe, logout } = useAuth();
  const isTutor = me?.role === 'TUTOR';
  const subjectsQuery = useQuery({ queryKey: ['catalog', 'subjects'], queryFn: () => catalogApi.subjects() });
  const subjectIdByName = useMemo(() => new Map((subjectsQuery.data ?? []).map(s => [s.name, s.id])), [subjectsQuery.data]);
  const queryClient = useQueryClient();

  // Adapter: hồ sơ từ API (MyProfile) → model UserProfile mà các component giao diện cũ đang dùng.
  const profile: UserProfile = useMemo(() => ({
    ...INITIAL_PROFILE,
    name: me?.fullName ?? '',
    email: me?.email ?? '',
    avatar: avatarOf(me?.fullName ?? '?', me?.avatarUrl),
    level: me?.student?.grade || 'Lớp 12',
    budget: me?.student?.budgetMax?.toString() ?? '',
    target: me?.student?.learningGoal ?? '',
    supportSubjects: me?.student?.subjects.map(s => s.name) ?? [],
    parentName: me?.student?.parentName ?? '',
    parentPhone: me?.student?.parentPhone ?? '',
  }), [me]);

  const handleSaveStudentProfile = async (updated: UserProfile) => {
    if (!me) return;
    const idByName = new Map((subjectsQuery.data ?? []).map(s => [s.name, s.id]));
    await meApi.updateProfile({
      fullName: updated.name,
      gender: me.gender,
      birthDate: me.birthDate,
      address: me.address,
      latitude: me.latitude,
      longitude: me.longitude,
      bio: me.bio,
    });
    setMe(await meApi.updateStudentProfile({
      grade: updated.level,
      parentName: updated.parentName || null,
      parentPhone: updated.parentPhone || null,
      learningGoal: updated.target || null,
      budgetMin: me.student?.budgetMin ?? null,
      budgetMax: updated.budget ? Number(updated.budget) : null,
      subjectIds: updated.supportSubjects.map(name => idByName.get(name)).filter((id): id is number => id !== undefined),
    }));
  };
  const [reviews, setReviews] = useState<Review[]>([]);
  const [selectedTutorForRatingId, setSelectedTutorForRatingId] = useState<string>('tutor-1');
  const [supportTickets, setSupportTickets] = useState<SupportTicket[]>([
    {
      id: 'ticket-1',
      category: 'Phần mềm & Kỹ thuật',
      title: 'Không thể truy cập link Google Meet của gia sư Thầy Hoàng',
      description: 'Lúc 18h30 ngày 15/10, đường truyền lỗi không thể tham gia lớp học thử Toán Cao cấp. Yêu cầu hỗ trợ dọn dẹp phòng chat.',
      files: ['screenshot_error.png'],
      status: 'resolved',
      createdAt: '15/10/2023'
    }
  ]);

  // Seeding initial simulated bookings
  const [bookings, setBookings] = useState<BookingRequest[]>([
    {
      id: 'bk-1',
      tutorId: 'tutor-12',
      tutorName: 'Lê Minh Anh',
      tutorAvatar: 'https://lh3.googleusercontent.com/aida-public/AB6AXuDmiml7YPfvw3jn8nygMT9GChsNEcelx3FUY6Mozb5bC2TR7tmuhZfRuZjrmi19OCP43w2T1l2jDMR7FoDHfRpXy6xJBMmbCAFajHDdZB-PSYG9tESPAdiDovUmziAeM7J-AHkLQcx7lImxcE3nAwnjyEO2iVWmodhvArOAq70b8vcDvrFiIRMEJUOI4Y-F6JvWS_C68O-ZRIAMqf1j-yypS4gDljOqlK8aM-zUXNSxfBWBEKhnvpkjWAcJ6KkAIhJ1Avo4ARv_5g',
      tutorPrice: 450000,
      date: '2026-06-25',
      startTime: '19:00',
      method: 'online',
      status: 'pending',
      createdAt: '18/06/2026'
    }
  ]);

  // Điều hướng: mỗi màn hình có URL riêng → mục sidebar sáng theo route, F5 và nút Back hoạt động đúng.
  const location = useLocation();
  const navigate = useNavigate();
  const routeView = viewFromPath(location.pathname);
  // Màn chi tiết cần dữ liệu trong bộ nhớ (vd. class-details) hiển thị "đè" lên route hiện tại.
  const [transient, setTransient] = useState<{ view: View; path: string } | null>(null);
  const activeView: View = transient && transient.path === location.pathname ? transient.view : (routeView ?? 'dashboard');
  const setActiveView = useCallback((view: View) => {
    if (TRANSIENT_VIEWS.has(view)) {
      setTransient({ view, path: location.pathname });
      return;
    }
    setTransient(null);
    const path = VIEW_PATHS[view] ?? '/';
    if (path !== location.pathname) navigate(path);
  }, [location.pathname, navigate]);

  useEffect(() => {
    // URL lạ hoặc màn hình không thuộc vai trò hiện tại → về Tổng quan.
    if (routeView === null || !isViewAllowed(routeView, isTutor)) navigate('/', { replace: true });
  }, [routeView, isTutor, navigate]);
  useEffect(() => {
    if (transient && transient.path !== location.pathname) setTransient(null);
  }, [location.pathname, transient]);
  // Đổi trang → cuộn lên đầu (gõ tìm kiếm chuyển home → search thì giữ nguyên vị trí).
  const pageKey = activeView === 'search' ? 'home' : activeView;
  useEffect(() => { window.scrollTo({ top: 0 }); }, [pageKey]);

  // Menu theo vai trò: gia sư và học viên có các mục RIÊNG (gia sư chỉ xem đánh giá của chính mình).
  const navGroups = useMemo(() => navGroupsFor(isTutor), [isTutor]);

  // Badge tin nhắn chưa đọc trên sidebar (dùng chung cache với trang Tin nhắn, cập nhật realtime).
  const chatRoomsQuery = useQuery({ queryKey: ['chat', 'rooms'], queryFn: chatApi.rooms, refetchInterval: 60_000 });
  useHubEvent(HUBS.chat, 'message', () => { void queryClient.invalidateQueries({ queryKey: ['chat', 'rooms'] }); });
  const chatUnread = (chatRoomsQuery.data ?? []).reduce((sum, r) => sum + r.unreadCount, 0);

  // Thông báo realtime: badge chuông + toast góc màn hình.
  const [toast, setToast] = useState<NotificationDto | null>(null);
  useEffect(() => {
    if (!toast) return;
    const t = window.setTimeout(() => setToast(null), 5000);
    return () => window.clearTimeout(t);
  }, [toast]);
  const unreadCount = useNotificationsLive(setToast);
  const openLink = (link: string) => {
    const map: Record<string, View> = {
      classes: 'classes', tuition: 'tuition', reviews: isTutor ? 'my-reviews' : 'ratings-explore', chats: 'chats',
      support: 'support', profile: 'profile', posts: isTutor ? 'tutor-board' : 'posts', 'tutor-board': 'tutor-board',
      notifications: 'notifications', home: isTutor ? 'dashboard' : 'home',
    };
    setActiveView(map[link] ?? 'notifications');
  };

  // Mở chat / xem đánh giá của một gia sư từ các màn khác.
  const [chatTargetUserId, setChatTargetUserId] = useState<number | null>(null);
  const [reviewTutorId, setReviewTutorId] = useState<number | null>(null);

  // Giao diện tối (lưu lựa chọn trên trình duyệt).
  const [dark, setDark] = useState<boolean>(() => {
    try { return localStorage.getItem('tutormatch.theme') === 'dark'; } catch { return false; }
  });
  useEffect(() => {
    document.documentElement.classList.toggle('dark', dark);
    try { localStorage.setItem('tutormatch.theme', dark ? 'dark' : 'light'); } catch { /* ignore */ }
  }, [dark]);

  // Load and cache ratings state gracefully
  useEffect(() => {
    const cachedTutors = localStorage.getItem('ac_tutors_list');
    const cachedReviews = localStorage.getItem('ac_reviews_list');

    if (cachedTutors) {
      setTutors(JSON.parse(cachedTutors));
    } else {
      localStorage.setItem('ac_tutors_list', JSON.stringify(INITIAL_TUTORS));
    }

    if (cachedReviews) {
      setReviews(JSON.parse(cachedReviews));
    } else {
      setReviews(INITIAL_REVIEWS);
      localStorage.setItem('ac_reviews_list', JSON.stringify(INITIAL_REVIEWS));
    }
  }, []);

  // Filters State
  const [searchQuery, setSearchQuery] = useState('');
  const [selectedSubject, setSelectedSubject] = useState('Tất cả');
  const [selectedGender, setSelectedGender] = useState<'Nam' | 'Nữ' | 'Tất cả'>('Tất cả');
  const [selectedFormat, setSelectedFormat] = useState<'Online' | 'Tại nhà' | 'Tất cả'>('Tất cả');
  const [priceLimit, setPriceLimit] = useState<number>(600000);
  const [showFiltersDrawer, setShowFiltersDrawer] = useState(false);

  // Focus detail selected cards
  const [selectedTutorDetail, setSelectedTutorDetail] = useState<Tutor | null>(null);
  const [bookingTutor, setBookingTutor] = useState<Tutor | null>(null);
  const [trialTutor, setTrialTutor] = useState<Tutor | null>(null);
  const [activeChatId, setActiveChatId] = useState<string | null>(null);
  const [selectedClassTutor, setSelectedClassTutor] = useState<Tutor | null>(null);

  // State bookmarked / saved tutors
  const [savedTutorIds, setSavedTutorIds] = useState<string[]>(['tutor-1', 'tutor-2']);

  // Subject quick filters list
  const SUBJECTS = ['Tất cả', 'Toán học', 'Vật lý', 'Hóa học', 'Tiếng Anh', 'Ngữ văn', 'Tin học'];

  // Handle actions
  const handleToggleBookmark = (id: string) => {
    if (savedTutorIds.includes(id)) {
      setSavedTutorIds(savedTutorIds.filter(t => t !== id));
    } else {
      setSavedTutorIds([...savedTutorIds, id]);
    }
  };

  /** FR-MATCH-03: học viên gửi yêu cầu đặt lịch / học thử tới gia sư (gia sư sẽ chấp nhận hoặc từ chối). */
  const handleBookingSubmit = async (data: BookingData) => {
    if (!bookingTutor?.userId) return;
    await classRequestsApi.create({
      tutorUserId: bookingTutor.userId,
      subjectId: data.subjectId,
      message: data.notes,
      proposedSchedule: `${new Date(data.date).toLocaleDateString('vi-VN')} lúc ${data.startTime}`,
      teachingMode: data.method === 'online' ? 'Online' : 'Offline',
      address: data.address,
      isTrial: data.isTrial,
    });
    void queryClient.invalidateQueries({ queryKey: ['class-requests'] });
  };

  /** FR-POST-01: đăng bài tìm gia sư (backend tự kiểm duyệt nội dung). Trả về trạng thái bài. */
  const handleCreatePost = async (newPost: NewPostInput): Promise<string> => {
    const subjectId = subjectIdByName.get(newPost.subject);
    if (!subjectId) throw new Error('Vui lòng chọn môn học.');
    const fee = Number(newPost.fee.replace(/\D/g, ''));
    const created = await postsApi.create({
      subjectId,
      title: newPost.title,
      description: newPost.description,
      preferredFee: fee > 0 ? fee : null,
      scheduleNote: newPost.schedule,
      address: newPost.address ?? null,
      latitude: newPost.address && newPost.address === me?.address ? me?.latitude : null,
      longitude: newPost.address && newPost.address === me?.address ? me?.longitude : null,
      teachingMode: newPost.format === 'Online' ? 'Online' : newPost.format === 'Tại nhà' ? 'Offline' : 'Both',
      wantsTrial: newPost.wantsTrial,
    });
    void queryClient.invalidateQueries({ queryKey: ['posts'] });
    return created.status;
  };

  const handleSupportSubmit = (newTicket: Omit<SupportTicket, 'id' | 'createdAt' | 'status'>) => {
    const ticketItem: SupportTicket = {
      id: 'ticket-' + Date.now(),
      ...newTicket,
      createdAt: new Date().toLocaleDateString('vi-VN'),
      status: 'pending'
    };
    setSupportTickets([ticketItem, ...supportTickets]);
  };

  const handleTrialConfirmation = (feedback?: string) => {
    if (!trialTutor) return;
    // Add real-time notification update
    const newNotif: AppNotification = {
      id: 'notif-' + Date.now(),
      title: 'Xác nhận phản hồi học thử',
      type: 'system',
      time: 'Vừa xong',
      text: feedback
        ? `Đã khép lại yêu cầu học cùng gia sư ${trialTutor.name}. Trân quý đóng góp ý kiến: "${feedback}".`
        : `Lớp học cùng gia sư ${trialTutor.name} đã được chính thức kích hoạt chuyển giao hành trình học tập.`,
      unread: true
    };
    setNotifications([newNotif, ...notifications]);
  };

  const handleUpdateThread = (updated: ChatThread) => {
    setChats(chats.map(c => (c.id === updated.id ? updated : c)));
  };

  const handleAddReview = (newReviewContent: Omit<Review, 'id' | 'ratingDate'>) => {
    const nextReview: Review = {
      ...newReviewContent,
      id: `rev-${Date.now()}`,
      ratingDate: new Date().toISOString()
    };

    const updatedReviews = [nextReview, ...reviews];
    setReviews(updatedReviews);
    localStorage.setItem('ac_reviews_list', JSON.stringify(updatedReviews));

    const updatedTutors = tutors.map(tutor => {
      if (tutor.id === nextReview.tutorId) {
        const tutorReviews = updatedReviews.filter(r => r.tutorId === tutor.id);
        const initialReviewsCount = tutor.reviewsCount || 0;
        const totalCount = initialReviewsCount + 1;
        const userReviewsSum = tutorReviews.reduce((sum, r) => sum + r.averageScore, 0);
        const initialSum = (tutor.rating || 0) * initialReviewsCount;
        const newAverage = totalCount > 0 ? (initialSum + userReviewsSum) / totalCount : 0;

        return {
          ...tutor,
          rating: Number(newAverage.toFixed(1)),
          reviewsCount: totalCount
        };
      }
      return tutor;
    });

    setTutors(updatedTutors);
    localStorage.setItem('ac_tutors_list', JSON.stringify(updatedTutors));
  };

  // Tìm gia sư: bộ lọc gửi lên API, backend lọc (Specification) + xếp hạng (Strategy) — FR-MATCH-01/02.
  const deferredSearch = useDeferredValue(searchQuery);
  const tutorsQuery = useQuery({
    queryKey: ['tutors', selectedSubject, selectedGender, selectedFormat, priceLimit, deferredSearch, me?.latitude, me?.longitude],
    enabled: !isTutor && subjectsQuery.isSuccess,
    queryFn: () => tutorsApi.search({
      subjectId: selectedSubject === 'Tất cả' ? undefined : subjectIdByName.get(selectedSubject),
      gender: selectedGender === 'Nam' ? 'Male' : selectedGender === 'Nữ' ? 'Female' : undefined,
      mode: selectedFormat === 'Online' ? 'Online' : selectedFormat === 'Tại nhà' ? 'Offline' : undefined,
      maxFee: priceLimit,
      keyword: deferredSearch.trim() || undefined,
      latitude: me?.latitude,
      longitude: me?.longitude,
      pageSize: 30,
    }),
  });
  const filteredTutors = useMemo(() => (tutorsQuery.data?.items ?? []).map(toTutor), [tutorsQuery.data]);

  return (
    <>
      <AppShell
        groups={navGroups}
        activeView={activeView}
        onNavigate={setActiveView}
        badges={{ chats: chatUnread }}
        topbar={{
          title: viewTitle(activeView, isTutor),
          dark,
          onToggleDark: () => setDark((d) => !d),
          unreadCount,
          notificationsActive: activeView === 'notifications',
          onOpenNotifications: () => setActiveView('notifications'),
          cta: isTutor
            ? { id: 'find-classes-fast-btn', label: 'Tìm lớp dạy', shortLabel: 'Tìm lớp', icon: <Compass className="w-4 h-4" />, onClick: () => setActiveView('tutor-board') }
            : { id: 'create-class-fast-btn', label: 'Đăng tin tìm gia sư', shortLabel: 'Đăng tin', onClick: () => setActiveView('create-post') },
          user: { name: profile.name, role: roleLabel[me?.role ?? 'STUDENT'], avatar: profile.avatar },
          onOpenProfile: () => setActiveView('profile'),
          onLogout: () => void logout(),
        }}
      >
      <div key={pageKey} className="tm-page-in">
        {/* VIEW: TỔNG QUAN (học viên) */}
        {activeView === 'dashboard' && !isTutor && <StudentDashboardPage onOpen={setActiveView} />}

        {/* VIEW: HOME DASHBOARD */}
        {(activeView === 'home' || activeView === 'search') && (
          <div className="space-y-8">
            {/* Premium Big Header Jumbotron banner */}
            <section className="bg-[#141b2b] text-[#edf0ff] rounded-2xl relative overflow-hidden px-6 pt-8 pb-16 md:px-10 md:pt-10 md:pb-20 flex flex-col md:flex-row items-center justify-between gap-6 shadow-lg border border-gray-800">
              {/* Subtle tech grid decor overlays */}
              <div className="absolute inset-0 bg-[radial-gradient(rgba(0,55,176,0.15)_2px,transparent_2px)] [background-size:24px_24px] opacity-40"></div>
              
              <div className="space-y-3.5 relative z-10 max-w-lg text-center md:text-left">
                <span className="inline-flex items-center gap-1.5 bg-[#1d4ed8] text-white text-[10px] font-bold px-3 py-1.5 rounded-full uppercase tracking-wider leading-snug text-left">
                  <Sparkles className="w-3.5 h-3.5 shrink-0 fill-[#cad3ff]" />
                  Chiến dịch giải cứu điểm kiểm tra sắp tới
                </span>
                <h2 className="font-display text-2xl md:text-3xl font-extrabold text-white leading-tight tracking-tight">
                  Tải nhanh trí tuệ, tự tin chinh phục kỳ thi!
                </h2>
                <p className="text-xs text-gray-300 leading-relaxed font-sans font-medium">
                  Nền tảng kết nối gia sư thông minh, hỗ trợ học thử miễn phí, đắm chìm học tập tương tác cùng thạc sĩ, tiến sĩ có chuyên môn dày dặn hàng đầu.
                </p>

                {/* Sub statistics counters */}
                <div className="flex items-center justify-center md:justify-start gap-4 pt-2 text-[10px] text-gray-400 font-bold">
                  <div className="space-y-0.5">
                    <p className="text-white font-display text-sm">2,500+</p>
                    <p>Gia sư hoạt động</p>
                  </div>
                  <div className="w-px h-6 bg-gray-800"></div>
                  <div className="space-y-0.5">
                    <p className="text-[#fd761a] font-display text-sm">&lt;15 Phút</p>
                    <p>Thời gian phản hồi</p>
                  </div>
                </div>
              </div>

              {/* Aesthetic Illustration mockup disk */}
              <div className="relative w-44 h-44 lg:w-52 lg:h-52 shrink-0 z-10 hidden sm:block animate-float">
                <div className="absolute inset-0 bg-blue-500/10 rounded-full blur-xl"></div>
                <img
                  src="https://lh3.googleusercontent.com/aida-public/AB6AXuBQZ2DTxE8EDLWEWf_lgWDC_Hi5DoSUfTgTCAORjluGddUcV7kYXkSYzLWCOpu89KQFfokd7_2A8t2hftiYwIUm5tMmzkA43jrGHdVFCpvX0KqgolVibbs1c3puY4We5pjrWlbuITt4TeqvUr2Ai77SDMWW3IgUjmUAb_CrIHe_HWnMfQMkl8VEDFuKgdel1ba_f_bVNJe3r0_V1lVIGrZQC4Sf2Z-pq_LLSEtNe_3ZOjZ97LOrMw8GpwOpUlCm64L3IR7V3dg2Xw"
                  alt="Student Academic confidence illustration"
                  className="w-full h-full object-cover rounded-2xl border-2 border-gray-700 shadow-xl"
                />
              </div>
            </section>

            {/* Sticky/Interactive search block layout inputs */}
            <section className="bg-white rounded-2xl border border-gray-100 p-4 md:p-6 shadow-lg shadow-slate-900/5 relative z-20 -mt-10 md:-mt-14 mx-2 sm:mx-4 lg:mx-8 space-y-4">
              <div className="flex flex-col sm:flex-row items-center gap-3">
                {/* Text input search */}
                <div className="relative flex-1 w-full flex items-center">
                  <Search className="absolute left-4 w-5 h-5 text-gray-400 pointer-events-none" />
                  <input
                    type="text"
                    value={searchQuery}
                    onChange={(e) => {
                      setSearchQuery(e.target.value);
                      setActiveView('search');
                    }}
                    placeholder="Tìm kiếm theo chủ đề, tên gia sư, thế mạnh (Ví dụ: IELTS, Toán học)..."
                    className="w-full pl-12 pr-4 py-3 bg-gray-50 border border-gray-200 rounded-xl text-sm focus:border-[#0037b0] focus:ring-4 focus:ring-blue-100 outline-none transition-all font-sans"
                    id="search-main-input"
                  />
                  {searchQuery && (
                    <button
                      onClick={() => setSearchQuery('')}
                      className="absolute right-4 text-xs font-bold text-gray-400 hover:text-gray-600"
                    >
                      Xóa
                    </button>
                  )}
                </div>

                {/* Filters drawer trigger btn */}
                <button
                  onClick={() => setShowFiltersDrawer(!showFiltersDrawer)}
                  className={`w-full sm:w-auto shrink-0 px-5 py-3 hover:bg-gray-100 rounded-xl border flex items-center justify-center gap-2 text-xs font-bold transition-all ${
                    showFiltersDrawer ? 'border-[#0037b0] bg-blue-50 text-[#0037b0]' : 'border-gray-200 text-gray-600'
                  }`}
                  id="filter-drawer-trigger-btn"
                >
                  <SlidersHorizontal className="w-4 h-4" />
                  Bộ lọc nâng cao
                </button>
              </div>

              {/* Subject Quick Chips rows panel */}
              <div className="flex flex-wrap gap-2 items-center">
                <span className="w-full sm:w-auto text-[11px] font-bold text-gray-400 uppercase tracking-widest mr-2">Bộ môn nhanh:</span>
                {SUBJECTS.map((sub) => {
                  const isActive = selectedSubject === sub;
                  return (
                    <button
                      key={sub}
                      onClick={() => {
                        setSelectedSubject(sub);
                        setActiveView('search');
                      }}
                      className={`px-3.5 py-2 md:py-1.5 rounded-xl text-xs font-bold transition-all relative ${
                        isActive
                          ? 'bg-[#0037b0] text-white shadow shadow-blue-500/20'
                          : 'bg-gray-50 text-gray-600 hover:bg-gray-100'
                      }`}
                    >
                      {sub}
                    </button>
                  );
                })}
              </div>

              {/* COMPONENT: ADVANCED FILTER PANEL POPUP */}
              {showFiltersDrawer && (
                <div className="pt-4 border-t border-gray-100 grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-5 tm-page-in text-left">
                  {/* Tutor gender pick */}
                  <div className="space-y-1.5">
                    <label className="block text-xs font-bold text-gray-500 uppercase tracking-wide">Giới tính gia sư</label>
                    <div className="grid grid-cols-3 gap-1 bg-gray-100 p-1 rounded-xl">
                      {(['Tất cả', 'Nam', 'Nữ'] as const).map((g) => (
                        <button
                          key={g}
                          onClick={() => setSelectedGender(g)}
                          className={`py-2 text-xs font-bold text-center rounded-lg transition-all ${
                            selectedGender === g ? 'bg-white text-[#0037b0] shadow-sm' : 'text-gray-500 hover:bg-white/30'
                          }`}
                        >
                          {g}
                        </button>
                      ))}
                    </div>
                  </div>

                  {/* Class formats */}
                  <div className="space-y-1.5">
                    <label className="block text-xs font-bold text-gray-500 uppercase tracking-wide">Hình thức học</label>
                    <div className="grid grid-cols-3 gap-1 bg-gray-100 p-1 rounded-xl">
                      {(['Tất cả', 'Online', 'Tại nhà'] as const).map((f) => (
                        <button
                          key={f}
                          onClick={() => setSelectedFormat(f)}
                          className={`py-2 text-xs font-bold text-center rounded-lg transition-all ${
                            selectedFormat === f ? 'bg-white text-[#0037b0] shadow-sm' : 'text-gray-500 hover:bg-white/30'
                          }`}
                        >
                          {f}
                        </button>
                      ))}
                    </div>
                  </div>

                  {/* Hourly rate/budget range filter */}
                  <div className="space-y-1.5 sm:col-span-2">
                    <div className="flex justify-between items-center text-xs font-bold text-gray-500 uppercase">
                      <span>Mức học phí tối đa / buổi</span>
                      <span className="text-[#0037b0] font-mono">{priceLimit.toLocaleString('vi-VN')} VNĐ</span>
                    </div>
                    <div className="pt-2">
                      <input
                        type="range"
                        min={150000}
                        max={600000}
                        step={50000}
                        value={priceLimit}
                        onChange={(e) => setPriceLimit(Number(e.target.value))}
                        className="w-full accent-[#0037b0] bg-gray-200 rounded-lg cursor-pointer h-2 touch-pan-y"
                      />
                    </div>
                  </div>
                </div>
              )}
            </section>

            {/* Grid of All Tutors listings search */}
            <section className="space-y-6">
              <div className="flex justify-between items-center">
                <h3 className="font-display font-extrabold text-lg text-gray-900">
                  {activeView === 'search' ? `🔍 Kết quả lọc (${filteredTutors.length} gia sư)` : '🌟 Gợi ý Gia sư hàng đầu'}
                </h3>
              </div>

              {filteredTutors.length === 0 ? (
                <div className="text-center py-16 bg-white border border-dashed rounded-2xl space-y-4">
                  <SlidersHorizontal className="w-12 h-12 text-gray-300 mx-auto" />
                  <div>
                    <h4 className="font-display font-bold text-gray-900 text-sm">Không tìm thấy gia sư phù hợp</h4>
                    <p className="text-xs text-gray-400 mt-1 max-w-sm mx-auto leading-relaxed">
                      Bạn có thể xóa từ khóa hoặc nới rộng tiêu chí bộ lọc (mức phí, giới tính, bộ môn) để có nhiều hồ sơ kết quả thích ứng hơn nhé!
                    </p>
                  </div>
                  <button
                    onClick={() => {
                      setSearchQuery('');
                      setSelectedSubject('Tất cả');
                      setSelectedGender('Tất cả');
                      setSelectedFormat('Tất cả');
                      setPriceLimit(600000);
                    }}
                    className="px-5 py-2 bg-[#0037b0] text-white font-bold text-xs rounded-xl shadow-md"
                  >
                    Reset Bộ lọc về mặc định
                  </button>
                </div>
              ) : (
                <div className="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-3 gap-4 md:gap-6" id="tutors-grid-lists">
                  {filteredTutors.map((t) => {
                    const isBookmarked = savedTutorIds.includes(t.id);
                    return (
                      <div
                        key={t.id}
                        className="bg-white border border-gray-100 rounded-2xl overflow-hidden shadow-sm hover:shadow-lg hover:border-blue-100/70 transition-all flex flex-col justify-between group relative"
                        id={`tutor-card-${t.id}`}
                      >
                        {/* Bookmark Heart / Badge */}
                        <button
                          type="button"
                          onClick={() => handleToggleBookmark(t.id)}
                          className="absolute top-4 right-4 z-10 p-2 rounded-full bg-white/90 backdrop-blur shadow-sm hover:bg-white text-rose-500 hover:scale-105 transition-all"
                        >
                          <Bookmark className={`w-4 h-4 ${isBookmarked ? 'fill-rose-500 text-rose-500' : 'text-gray-400'}`} />
                        </button>

                        <div className="p-5 space-y-4">
                          {/* Tutor main top header metadata row */}
                          <div className="flex gap-4 items-start cursor-pointer" onClick={() => setSelectedTutorDetail(t)}>
                            <div className="w-16 h-16 rounded-2xl overflow-hidden shrink-0 border border-gray-100 shadow-sm relative">
                              <img src={t.avatar} alt={t.name} className="w-full h-full object-cover transition-transform group-hover:scale-105 duration-300" />
                              {t.topTutor && (
                                <span className="absolute bottom-0 inset-x-0 bg-amber-500 text-white text-[8px] font-black uppercase text-center py-0.5">TOP</span>
                              )}
                            </div>
                            <div className="space-y-1 overflow-hidden">
                              <h4 className="font-display font-extrabold text-sm text-gray-900 group-hover:text-[#0037b0] transition-colors truncate">{t.name}</h4>
                              <p className="text-[10px] text-gray-450 text-[#0037b0] font-bold font-sans truncate">{t.subject}</p>
                              
                              {/* Rating stars display */}
                              <div className="flex items-center gap-1 text-xs">
                                {t.reviewsCount ? (
                                  <>
                                    <Star className="w-3.5 h-3.5 text-amber-500 fill-amber-500" />
                                    <span className="font-bold text-gray-900">{t.rating}</span>
                                    <span className="text-[10px] text-gray-400 font-medium">({t.reviewsCount} đánh giá)</span>
                                  </>
                                ) : (
                                  <span className="text-[10px] text-gray-400 font-medium">Chưa có đánh giá</span>
                                )}
                              </div>
                            </div>
                          </div>

                          {/* Quick metrics badges row */}
                          <div className="flex flex-wrap gap-1.5 text-[9px] font-bold">
                            <span className="bg-blue-50 text-[#0037b0] px-2.5 py-0.5 rounded-lg border border-blue-100/30">
                              {t.gender === 'Nam' ? 'Thầy' : 'Cô'} giáo
                            </span>
                            {t.experience && (
                              <span className="bg-emerald-50 text-[#004f35] px-2.5 py-0.5 rounded-lg border border-emerald-100/30">
                                {t.experience} K.Nghiệm
                              </span>
                            )}
                            {t.degree && (
                              <span className="bg-orange-50 text-[#9d4300] px-2.5 py-0.5 rounded-lg">
                                Học vị: {t.degree}
                              </span>
                            )}
                            {t.trusted && (
                              <span className="bg-[#e9edff] text-[#0037b0] px-2.5 py-0.5 rounded-lg">
                                Đã kiểm định
                              </span>
                            )}
                          </div>

                          {/* Short bio preview fallback description */}
                          {t.bio && (
                            <p className="text-xs text-gray-500 font-sans line-clamp-2 leading-relaxed">
                              {t.bio}
                            </p>
                          )}
                        </div>

                        {/* Footer card row display rates and booking triggers */}
                        <div className="border-t border-gray-150 bg-gray-50/50 p-4 flex items-center justify-between mt-auto">
                          <div>
                            <p className="text-[10px] text-gray-400 font-bold uppercase tracking-wide">Học phí đề xuất</p>
                            <p className="font-display font-extrabold text-[#0037b0] text-sm font-sans mt-0.5">
                              {t.price.toLocaleString('vi-VN')} VNĐ<span className="text-[11px] text-gray-400 font-bold">/h</span>
                            </p>
                          </div>

                          <div className="flex gap-2 shrink-0">
                            <button
                              onClick={() => setSelectedTutorDetail(t)}
                              className="px-3 py-2 text-xs font-bold text-[#0037b0] hover:bg-blue-50 rounded-lg transition-colors border border-blue-200/50"
                            >
                              Hồ sơ
                            </button>
                            <button
                              onClick={() => setBookingTutor(t)}
                              className="px-4 py-2 bg-[#0037b0] hover:bg-blue-800 text-white text-xs font-bold rounded-lg shadow-sm active:scale-95 transition-transform"
                            >
                              Học thử
                            </button>
                          </div>
                        </div>
                      </div>
                    );
                  })}
                </div>
              )}
            </section>
          </div>
        )}

        {/* VIEW: POSTS & REQUESTS VACANCIES BOARD */}
        {activeView === 'posts' && !isTutor && (
          <MyPostsPage onCreate={() => setActiveView('create-post')} onOpenClasses={() => setActiveView('classes')} />
        )}

        {/* VIEW: LỚP HỌC & LỊCH HỌC (Phase 2 — dữ liệu thật) */}
        {activeView === 'classes' && (
          <MyClassesPage
            onChat={(userId) => { setChatTargetUserId(userId); setActiveView('chats'); }}
            onReview={() => { setReviewTutorId(null); setActiveView('ratings-explore'); }}
          />
        )}

        {/* VIEW: CỔNG GIA SƯ — TÌM LỚP, ĐƠN ỨNG TUYỂN, YÊU CẦU ĐẶT LỊCH */}
        {activeView === 'tutor-board' && isTutor && (
          <TutorBoardPage onOpenProfile={() => setActiveView('profile')} onOpenClasses={() => setActiveView('classes')} />
        )}

        {/* VIEW: CREATE NEW POST */}
        {activeView === 'create-post' && (
          <CreatePostView
            onBack={() => setActiveView('posts')}
            onSubmit={handleCreatePost}
            subjectOptions={(subjectsQuery.data ?? []).map(s => s.name)}
            defaultAddress={me?.address ?? ''}
          />
        )}

        {/* VIEW: TIN NHẮN (realtime) */}
        {activeView === 'chats' && (
          <ChatPage openWithUserId={chatTargetUserId} onOpened={() => setChatTargetUserId(null)} />
        )}

        {/* VIEW: THÔNG BÁO */}
        {activeView === 'notifications' && <NotificationsPage onNavigate={openLink} />}

        {/* VIEW: TỔNG QUAN GIA SƯ */}
        {activeView === 'dashboard' && isTutor && <TutorDashboardPage onOpen={(v) => setActiveView(v as View)} />}

        {/* VIEW: HỌC PHÍ (& HOA HỒNG cho gia sư) */}
        {activeView === 'tuition' && <TuitionPage isTutor={isTutor} />}

        {/* VIEW: ĐÁNH GIÁ CỦA TÔI (gia sư) */}
        {activeView === 'my-reviews' && isTutor && <TutorReviewsPage />}

                {/* VIEW: USER PROFILE & SETTINGS PORTAL */}
        {activeView === 'profile' && (
          <div className="max-w-3xl mx-auto">
            {isTutor ? (
              <TutorProfilePage />
            ) : (
            <ProfileSettingsView
              profile={profile}
              onChangeProfile={handleSaveStudentProfile}
              subjectOptions={(subjectsQuery.data ?? []).map(s => s.name)}
              onUploadAvatar={async (file) => setMe(await meApi.uploadAvatar(file))}
              onLogout={() => void logout()}
              onNavigateToView={(viewName) => {
                if (viewName === 'home') setActiveView('home');
                if (viewName === 'search') setActiveView('search');
                if (viewName === 'support') setActiveView('support');
              }}
            />
            )}
          </div>
        )}

        {/* VIEW: ĐÁNH GIÁ GIA SƯ (học viên) */}
        {activeView.startsWith('ratings-') && !isTutor && (
          <StudentReviewsPage viewTutorId={reviewTutorId} onCloseTutor={() => setReviewTutorId(null)} />
        )}

                {/* VIEW: CLASS DETAILES VIEW FOR CALENDARS & FEES */}
        {activeView === 'class-details' && selectedClassTutor && (
          <div className="max-w-3xl mx-auto">
            <ClassDetailsView
              tutor={selectedClassTutor}
              reviews={reviews}
              onBack={() => setActiveView('home')}
              onOpenChat={() => {
                const thread = chats.find(c => c.tutorId === selectedClassTutor.id);
                if (thread) {
                  setActiveChatId(thread.id);
                  setActiveView('chats');
                } else {
                  setActiveView('chats');
                }
              }}
              onRateTutor={(tutorId) => {
                setSelectedTutorForRatingId(tutorId);
                setActiveView('ratings-rate');
                window.scrollTo({ top: 0, behavior: 'smooth' });
              }}
              onViewRatings={(tutorId) => {
                setSelectedTutorForRatingId(tutorId);
                setActiveView('ratings-details');
                window.scrollTo({ top: 0, behavior: 'smooth' });
              }}
            />
          </div>
        )}

        {/* VIEW: HỘP THƯ CỨU CÁNH (hỗ trợ) */}
        {activeView === 'support' && <SupportPage />}
      </div>
      </AppShell>

      {/* MODAL: GENERAL TUTOR DETAILS BIOGRAPHY BOTTOM DRAWER */}
      {selectedTutorDetail && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/45 backdrop-blur-sm p-4 overflow-y-auto">
          <div className="bg-white rounded-2xl w-full max-w-2xl shadow-2xl relative my-8 p-6 md:p-8 animate-in zoom-in-95 duration-200">
            <button
              onClick={() => setSelectedTutorDetail(null)}
              className="absolute top-4 right-4 p-2 rounded-full hover:bg-gray-100 text-gray-450 transition-colors"
            >
              <X className="w-5 h-5 text-gray-400" />
            </button>

            {/* Profile Header section */}
            <div className="flex flex-col sm:flex-row gap-5 items-center sm:items-start text-center sm:text-left border-b border-gray-100 pb-6">
              <div className="relative">
                <img
                  src={selectedTutorDetail.avatar}
                  alt={selectedTutorDetail.name}
                  className="w-24 h-24 rounded-2xl object-cover border-2 border-blue-50 shadow-md"
                />
                {selectedTutorDetail.topTutor && (
                  <span className="absolute -bottom-2 -right-2 bg-amber-500 text-white font-black text-[9px] px-2.5 py-0.5 rounded-full uppercase shadow">
                    TOP TUTOR
                  </span>
                )}
              </div>

              <div className="flex-1 space-y-1">
                <h3 className="font-display font-black text-xl text-gray-900">{selectedTutorDetail.name}</h3>
                <p className="text-xs font-bold text-[#0037b0] tracking-wide uppercase">{selectedTutorDetail.subject}</p>
                
                {/* School */}
                {selectedTutorDetail.university && (
                  <p className="text-xs text-gray-500 font-medium">🏫 Tốt nghiệp: {selectedTutorDetail.university}</p>
                )}

                {/* Stars */}
                <div className="flex items-center justify-center sm:justify-start gap-1 py-1">
                  {selectedTutorDetail.reviewsCount ? (
                    <>
                      <Star className="w-4 h-4 text-amber-500 fill-amber-500" />
                      <span className="font-bold text-sm text-gray-900">{selectedTutorDetail.rating}</span>
                      <span className="text-xs text-gray-400 font-medium">({selectedTutorDetail.reviewsCount} đánh giá đã xác thực)</span>
                    </>
                  ) : (
                    <span className="text-xs text-gray-400 font-medium">Chưa có đánh giá</span>
                  )}
                </div>
              </div>

              {/* Price display right */}
              <div className="sm:text-right border-t sm:border-t-0 border-gray-100 pt-4 sm:pt-0 w-full sm:w-auto">
                <p className="text-[10px] text-gray-400 font-bold uppercase tracking-widest">Học phí đề xuất</p>
                <p className="font-display font-black text-2xl text-[#0037b0] font-sans mt-1">
                  {selectedTutorDetail.price.toLocaleString('vi-VN')}đ<span className="text-xs text-gray-450 font-bold">/buổi</span>
                </p>
              </div>
            </div>

            {/* Biography details body content */}
            <div className="py-6 space-y-5 max-h-[350px] overflow-y-auto no-scrollbar text-left text-xs text-gray-600 leading-relaxed font-sans">
              <div className="space-y-1.5">
                <h4 className="font-display font-bold text-sm text-gray-900">Giới thiệu bản thân</h4>
                <p className="text-xs text-gray-650 tracking-wide font-sans text-gray-600 leading-relaxed font-medium">
                  {selectedTutorDetail.bio || 'Chưa cung cấp bài trần thuật tiểu sử chi tiết.'}
                </p>
              </div>

              {/* Parameters metrics blocks */}
              <div className="grid grid-cols-2 sm:grid-cols-4 gap-4 pt-2">
                <div className="bg-gray-50 p-3 rounded-xl border border-gray-100 text-center space-y-1">
                  <span className="text-[10px] text-gray-400 font-bold uppercase">Kinh nghiệm</span>
                  <p className="font-bold text-gray-900 text-sm">{selectedTutorDetail.experience || '—'}</p>
                </div>
                <div className="bg-gray-50 p-3 rounded-xl border border-gray-100 text-center space-y-1">
                  <span className="text-[10px] text-gray-400 font-bold uppercase">Mức phản hồi</span>
                  <p className="font-bold text-emerald-800 text-sm">{selectedTutorDetail.responseRate || '—'}</p>
                </div>
                <div className="bg-gray-50 p-3 rounded-xl border border-gray-100 text-center space-y-1">
                  <span className="text-[10px] text-gray-400 font-bold uppercase">Hình thức</span>
                  <p className="font-bold text-gray-900 text-sm">{selectedTutorDetail.format.join(' & ')}</p>
                </div>
                <div className="bg-gray-50 p-3 rounded-xl border border-gray-100 text-center space-y-1">
                  <span className="text-[10px] text-gray-400 font-bold uppercase">Học thử</span>
                  <p className="font-bold text-[#0037b0] text-sm">Học thử 1 buổi</p>
                </div>
              </div>

              {/* Schedule availability note */}
              {selectedTutorDetail.schedule && (
                <div className="bg-blue-50/50 p-3.5 rounded-xl border border-blue-100 flex items-center gap-3">
                  <Clock className="w-5 h-5 text-blue-600 shrink-0" />
                  <div>
                    <span className="text-[10px] text-[#0037b0] font-bold block uppercase tracking-wider">Khung thời gian trống gần nhất</span>
                    <p className="font-bold text-gray-800 text-xs mt-0.5">{selectedTutorDetail.schedule}</p>
                  </div>
                </div>
              )}
            </div>

            {/* Bottom Actions of Modal */}
            <div className="border-t border-gray-100 pt-5 flex flex-col sm:flex-row gap-2">
              <button
                type="button"
                onClick={() => {
                  if (selectedTutorDetail.userId) setChatTargetUserId(selectedTutorDetail.userId);
                  setSelectedTutorDetail(null);
                  setActiveView('chats');
                }}
                className="flex-1 py-3 border border-gray-200 hover:bg-gray-50 rounded-xl text-gray-600 font-bold text-xs cursor-pointer"
              >
                Nhắn tin trao đổi trước
              </button>
              <button
                type="button"
                onClick={() => {
                  setReviewTutorId(selectedTutorDetail.userId ?? null);
                  setSelectedTutorDetail(null);
                  setActiveView('ratings-explore');
                  window.scrollTo({ top: 0, behavior: 'smooth' });
                }}
                className="flex-1 py-3 border border-[#0037b0] text-[#0037b0] hover:bg-blue-50/50 rounded-xl font-bold text-xs cursor-pointer"
              >
                Xem đánh giá ({selectedTutorDetail.reviewsCount || 0})
              </button>
              <button
                type="button"
                onClick={() => {
                  setBookingTutor(selectedTutorDetail);
                  setSelectedTutorDetail(null);
                }}
                className="flex-1 py-3 bg-[#0037b0] text-white hover:bg-blue-800 font-bold text-xs rounded-xl shadow-md cursor-pointer"
              >
                Đăng ký học thử ngay
              </button>
            </div>
          </div>
        </div>
      )}

      {/* TOAST: thông báo realtime */}
      {toast && (
        <button
          onClick={() => { if (toast.link) openLink(toast.link); setToast(null); }}
          className="fixed bottom-5 right-5 z-[60] max-w-sm text-left bg-white border border-blue-100 shadow-2xl rounded-2xl p-4 flex gap-3 animate-in slide-in-from-bottom duration-200"
          id="realtime-toast"
        >
          <Bell className="w-5 h-5 text-[#0037b0] shrink-0 mt-0.5" />
          <span>
            <span className="block text-sm font-bold text-gray-900">{toast.title}</span>
            <span className="block text-xs text-gray-500 mt-0.5">{toast.content}</span>
          </span>
        </button>
      )}

      {/* MODAL: TRIAL BOOKING FORM SLOT POPUP */}
      {bookingTutor && (
        <BookingModal
          tutor={bookingTutor}
          onClose={() => setBookingTutor(null)}
          onSubmit={handleBookingSubmit}
        />
      )}

      {/* MODAL: TRIAL STUDENT FEEDBACK REVIEW FLOW OVERRIDES */}
      {trialTutor && (
        <TrialConfirmationModal
          tutor={trialTutor}
          onClose={() => setTrialTutor(null)}
          onConfirm={(feedback) => {
            handleTrialConfirmation(feedback);
            setTrialTutor(null);
          }}
        />
      )}
    </>
  );
}
