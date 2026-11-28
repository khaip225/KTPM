import React, { useState } from 'react';
import { Navigate, Route, Routes, useNavigate, useParams } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import {
  INITIAL_CLASSES,
  INITIAL_TICKETS,
  initialPosts,
  initialClasses as consoleClassesInitial,
  initialCommissionPayments,
  initialReviews,
  initialModerationList,
  initialPastNotifications
} from './data/mockData';
import { ClassMatch, SupportTicket } from './types';
import { adminApi } from './api/services';
import { useAuth } from './auth/AuthContext';
import { ProtectedRoute } from './auth/ProtectedRoute';
import { avatarOf } from './lib/format';
import { KycTab, SubjectsTab, UsersTab } from './features/AdminTabs';

// Import Views
import LoginView from './components/LoginView';
import Sidebar from './components/Sidebar';
import DashboardView from './components/DashboardView';
import ReportsView from './components/ReportsView';
import ClassesView from './components/ClassesView';
import SupportTicketsView from './components/SupportTicketsView';
import SettingsView from './components/SettingsView';

import ClassManagement from './components/ClassManagement';
import ContentModeration from './components/ContentModeration';
import NotificationManagement from './components/NotificationManagement';
import PostManagement from './components/PostManagement';
import ReportsAndStats from './components/ReportsAndStats';
import RevenueManagement from './components/RevenueManagement';
import ReviewManagement from './components/ReviewManagement';

import { LogOut } from 'lucide-react';

/** Định tuyến cổng quản trị: /login và /:tab (chỉ ADMIN). */
export default function App() {
  const { status, profile } = useAuth();

  return (
    <Routes>
      <Route
        path="/login"
        element={status === 'authenticated' && profile?.role === 'ADMIN' ? <Navigate to="/dashboard" replace /> : <LoginView />}
      />
      <Route
        path="/:tab"
        element={
          <ProtectedRoute roles={['ADMIN']}>
            <AdminShell />
          </ProtectedRoute>
        }
      />
      <Route path="*" element={<Navigate to="/dashboard" replace />} />
    </Routes>
  );
}

/**
 * Khung quản trị (Sidebar + Header + nội dung tab).
 * Phase 1: Người dùng, Môn học, KYC dùng API thật; các tab còn lại vẫn dùng dữ liệu mẫu
 * và sẽ được nối API ở các phase sau (Matching, Classroom, Billing, Reviews, Moderation...).
 */
function AdminShell() {
  const { tab: currentTab = 'dashboard' } = useParams();
  const navigate = useNavigate();
  const { profile, logout } = useAuth();
  const [isSidebarCollapsed, setIsSidebarCollapsed] = useState(false);

  // Dữ liệu mẫu cho các tab chưa có backend
  const [classes, setClasses] = useState<ClassMatch[]>(INITIAL_CLASSES);
  const [tickets, setTickets] = useState<SupportTicket[]>(INITIAL_TICKETS);
  const [posts, setPosts] = useState(initialPosts);
  const [consoleClasses, setConsoleClasses] = useState(consoleClassesInitial);
  const [payments, setPayments] = useState(initialCommissionPayments);
  const [reviews, setReviews] = useState(initialReviews);
  const [moderationList, setModerationList] = useState(initialModerationList);
  const [notifications, setNotifications] = useState(initialPastNotifications);
  const [searchQuery] = useState('');

  // Tổng số người dùng thật cho Dashboard
  const usersTotal = useQuery({
    queryKey: ['admin', 'users', 'total'],
    queryFn: () => adminApi.users({ page: 1, pageSize: 1 }).then((r) => r.total),
  });

  // Cùng queryKey với KycTab → dùng chung cache, duyệt xong badge tự cập nhật
  const kycPending = useQuery({ queryKey: ['admin', 'kyc'], queryFn: () => adminApi.kycRequests('Pending') });

  const reviewPendingCount = reviews.filter(r => r.status === 'PENDING' || r.status === 'FLAGGED').length;
  const postPendingCount = posts.filter(p => p.approval === 'PENDING').length;
  const modPendingCount = moderationList.filter(m => m.status === 'PENDING').length;

  const adminInfo = {
    name: profile?.fullName ?? 'Quản trị viên',
    avatar: avatarOf(profile?.fullName ?? 'Admin', profile?.avatarUrl),
    role: profile?.email ?? 'Administrator',
  };

  const goTab = (tab: string) => navigate(`/${tab}`);
  const handleLogout = () => {
    void logout().then(() => navigate('/login', { replace: true }));
  };

  const renderTabContent = () => {
    switch (currentTab) {
      case 'dashboard':
        return <DashboardView classes={classes} usersCount={usersTotal.data ?? 0} onNavigateTab={goTab} />;
      case 'users':
        return <UsersTab />;
      case 'subjects':
        return <SubjectsTab />;
      case 'kyc':
        return <KycTab />;
      case 'classes':
        return (
          <ClassesView
            classes={classes}
            onDeleteClass={(id) => setClasses(prev => prev.filter(c => c.id !== id))}
            onUpdateStatus={(id, status) => setClasses(prev => prev.map(c => (c.id === id ? { ...c, status } : c)))}
          />
        );
      case 'reports':
        return <ReportsView />;
      case 'tickets':
        return (
          <SupportTicketsView
            tickets={tickets}
            onUpdateStatus={(id, status) => setTickets(prev => prev.map(t => (t.id === id ? { ...t, status } : t)))}
            onDeleteTicket={(id) => setTickets(prev => prev.filter(t => t.id !== id))}
          />
        );
      case 'settings':
        return <SettingsView />;
      case 'posts':
        return <PostManagement posts={posts} setPosts={setPosts} searchQuery={searchQuery} />;
      case 'console-classes':
        return <ClassManagement classes={consoleClasses} setClasses={setConsoleClasses} searchQuery={searchQuery} />;
      case 'revenue':
        return <RevenueManagement payments={payments} setPayments={setPayments} searchQuery={searchQuery} />;
      case 'reviews':
        return <ReviewManagement reviews={reviews} setReviews={setReviews} searchQuery={searchQuery} />;
      case 'moderation':
        return <ContentModeration moderationList={moderationList} setModerationList={setModerationList} searchQuery={searchQuery} />;
      case 'notifications':
        return <NotificationManagement notifications={notifications} setNotifications={setNotifications} />;
      case 'console-reports':
        return <ReportsAndStats />;
      default:
        return <Navigate to="/dashboard" replace />;
    }
  };

  const liveTabs = ['users', 'subjects', 'kyc'];

  return (
    <div id="mainApplicationShell" className="flex bg-[#f8fafc] font-sans min-h-screen">
      <Sidebar
        currentTab={currentTab}
        onChangeTab={goTab}
        onLogout={handleLogout}
        adminInfo={adminInfo}
        isCollapsed={isSidebarCollapsed}
        onToggleCollapse={() => setIsSidebarCollapsed(!isSidebarCollapsed)}
        reviewPendingCount={reviewPendingCount}
        postPendingCount={postPendingCount}
        modPendingCount={modPendingCount}
        kycPendingCount={kycPending.data?.length ?? 0}
      />

      <main className="flex-1 overflow-y-auto max-h-screen relative p-6 sm:p-8 lg:p-10 space-y-8">
        <header className="flex justify-between items-center bg-white p-4 rounded-2xl border border-slate-100 shadow-sm">
          <div className="flex items-center gap-2.5">
            <span className={`w-2.5 h-2.5 rounded-full ${liveTabs.includes(currentTab) ? 'bg-emerald-500' : 'bg-amber-400'}`} />
            <span className="text-xs font-bold text-slate-500 uppercase tracking-wider font-mono">
              {liveTabs.includes(currentTab) ? 'Dữ liệu thật · API' : 'Dữ liệu mẫu · chờ phase sau'}
            </span>
          </div>

          <div className="flex items-center gap-4 text-xs font-bold">
            <div className="text-right hidden md:block">
              <span className="text-slate-800 block text-xs">{adminInfo.name}</span>
              <span className="text-slate-400 text-[10px] block mt-0.5 font-mono">{adminInfo.role} • Da Nang Center</span>
            </div>
            <button
              onClick={handleLogout}
              className="px-3.5 py-1.5 bg-brand-primary-50 text-brand-primary-700 rounded-xl border border-brand-primary-100 cursor-pointer transition uppercase text-[10px] font-extrabold flex items-center gap-1.5"
            >
              <LogOut className="w-3.5 h-3.5" /> Đăng xuất
            </button>
          </div>
        </header>

        <section className="min-h-[70vh]">{renderTabContent()}</section>

        <footer className="text-center text-[10px] text-slate-400 font-semibold font-mono border-t border-slate-100 pt-6">
          TUTORMATCH CONTROL ROOM • ASP.NET CORE MODULAR MONOLITH + REACT
        </footer>
      </main>
    </div>
  );
}
