import React, { useState } from 'react';
import { Navigate, Route, Routes, useNavigate, useParams } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { adminApi, adminMatchingApi } from './api/services';
import { useAuth } from './auth/AuthContext';
import { ProtectedRoute } from './auth/ProtectedRoute';
import { avatarOf } from './lib/format';
import { ClassesConsoleTab, KycTab, PostsTab, SubjectsTab, UsersTab } from './features/AdminTabs';
import {
  AiInsightsTab, DashboardTab, LogsTab, ModerationTab, NotificationsTab, ReportsTab, RevenueTab, ReviewsTab, TicketsTab,
} from './features/Phase3Tabs';
import { moderationApi, reviewsAdminApi } from './api/phase3';

import LoginView from './components/LoginView';
import Sidebar from './components/Sidebar';
import SettingsView from './components/SettingsView';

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
 * Khung quản trị (Sidebar + Header + nội dung tab). Mọi tab nghiệp vụ dùng API thật;
 * riêng "Cài đặt hệ thống" là giao diện tĩnh (cấu hình nằm ở appsettings.json của API).
 */
function AdminShell() {
  const { tab: currentTab = 'dashboard' } = useParams();
  const navigate = useNavigate();
  const { profile, logout } = useAuth();
  const [isSidebarCollapsed, setIsSidebarCollapsed] = useState(false);

  const [searchQuery] = useState('');

  // Badge sidebar: số liệu thật (dùng chung cache với các tab tương ứng).
  const kycPending = useQuery({ queryKey: ['admin', 'kyc'], queryFn: () => adminApi.kycRequests('Pending') });
  const adminPosts = useQuery({ queryKey: ['admin', 'posts'], queryFn: () => adminMatchingApi.posts({ pageSize: 100 }) });
  const postPendingCount = adminPosts.data?.items.filter(p => p.status === 'PendingReview').length ?? 0;
  const modQueue = useQuery({ queryKey: ['admin', 'moderation', 'Pending', ''], queryFn: () => moderationApi.queue('Pending') });
  const reviewReports = useQuery({ queryKey: ['admin', 'reviews', 'reports'], queryFn: () => reviewsAdminApi.reports('Open') });
  const modPendingCount = modQueue.data?.length ?? 0;
  const reviewPendingCount = reviewReports.data?.length ?? 0;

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
        return <DashboardTab onNavigateTab={goTab} />;
      case 'users':
        return <UsersTab />;
      case 'subjects':
        return <SubjectsTab />;
      case 'kyc':
        return <KycTab />;
      case 'classes': // tab trùng cũ (dữ liệu mẫu) → chuyển sang quản lý lớp học thật
        return <Navigate to="/console-classes" replace />;
      case 'reports':
        return <AiInsightsTab />;
      case 'tickets':
        return <TicketsTab />;
      case 'settings':
        return <SettingsView />;
      case 'posts':
        return <PostsTab searchQuery={searchQuery} />;
      case 'console-classes':
        return <ClassesConsoleTab searchQuery={searchQuery} />;
      case 'revenue':
        return <RevenueTab />;
      case 'reviews':
        return <ReviewsTab />;
      case 'moderation':
        return <ModerationTab />;
      case 'notifications':
        return <NotificationsTab />;
      case 'console-reports':
        return <ReportsTab />;
      case 'logs':
        return <LogsTab />;
      default:
        return <Navigate to="/dashboard" replace />;
    }
  };

  const liveTabs = ['dashboard', 'users', 'subjects', 'kyc', 'posts', 'console-classes', 'reports', 'tickets', 'revenue', 'reviews', 'moderation', 'notifications', 'console-reports', 'logs'];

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
