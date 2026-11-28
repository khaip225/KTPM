import React from 'react';
import { Navigate, useLocation } from 'react-router-dom';
import type { Role } from '../api/types';
import { useAuth } from './AuthContext';

/** Chỉ cho vào khi đã đăng nhập (và đúng vai trò nếu có chỉ định). */
export function ProtectedRoute({ children, roles }: { children: React.ReactNode; roles?: Role[] }) {
  const { status, profile, logout } = useAuth();
  const location = useLocation();

  if (status === 'loading') {
    return (
      <div className="min-h-screen flex items-center justify-center text-sm font-semibold text-slate-500">
        Đang tải phiên đăng nhập...
      </div>
    );
  }

  if (status === 'anonymous' || !profile) {
    return <Navigate to="/login" replace state={{ from: location.pathname }} />;
  }

  if (roles && !roles.includes(profile.role)) {
    return (
      <div className="min-h-screen flex flex-col items-center justify-center gap-4 text-sm text-slate-600 p-6 text-center">
        <p className="font-bold">Tài khoản {profile.email} không có quyền truy cập trang này.</p>
        <button onClick={() => void logout()} className="px-4 py-2 rounded-xl bg-slate-900 text-white font-bold">
          Đăng xuất
        </button>
      </div>
    );
  }

  return <>{children}</>;
}
