import React from 'react';
import { Sparkles, ShieldCheck, MapPin, Star } from 'lucide-react';

/** Khung chung cho các trang Đăng nhập / Đăng ký / OTP. */
export function AuthLayout({ title, subtitle, children }: { title: string; subtitle: string; children: React.ReactNode }) {
  return (
    <div className="min-h-screen flex bg-slate-50 font-sans text-slate-900">
      <div className="w-full lg:w-1/2 flex flex-col justify-center px-6 py-10 sm:px-12 lg:px-20 bg-white">
        <div className="flex items-center gap-2.5 mb-10">
          <div className="w-10 h-10 rounded-xl bg-[#0037b0] text-white flex items-center justify-center shadow-lg shadow-blue-500/10">
            <Sparkles className="w-5 h-5" />
          </div>
          <div>
            <p className="font-display font-black text-base leading-none">Tutor Match</p>
            <p className="text-[9px] text-[#0037b0] font-bold tracking-widest uppercase mt-1">Academic Confidence</p>
          </div>
        </div>

        <div className="max-w-md w-full">
          <h1 className="font-display text-2xl sm:text-3xl font-extrabold tracking-tight">{title}</h1>
          <p className="text-sm text-slate-500 mt-2 mb-8">{subtitle}</p>
          {children}
        </div>
      </div>

      <div className="hidden lg:flex w-1/2 bg-gradient-to-br from-[#0037b0] to-[#1d4ed8] text-white p-16 flex-col justify-center gap-8">
        <h2 className="font-display text-4xl font-black leading-tight">
          Kết nối gia sư phù hợp
          <br />
          ngay tại Đà Nẵng
        </h2>
        <ul className="space-y-4 text-sm text-blue-100">
          <li className="flex items-center gap-3">
            <ShieldCheck className="w-5 h-5 text-white" /> Gia sư được xác thực danh tính (KYC) và gắn tích xanh
          </li>
          <li className="flex items-center gap-3">
            <MapPin className="w-5 h-5 text-white" /> Học tại nhà hoặc online — tìm theo khoảng cách
          </li>
          <li className="flex items-center gap-3">
            <Star className="w-5 h-5 text-white" /> Đánh giá minh bạch theo 4 tiêu chí
          </li>
        </ul>
      </div>
    </div>
  );
}

export function Field({
  label,
  error,
  children,
}: {
  label: string;
  error?: string;
  children: React.ReactNode;
}) {
  return (
    <label className="block space-y-1.5">
      <span className="block text-xs font-bold text-slate-700">{label}</span>
      {children}
      {error && <span className="block text-xs font-semibold text-red-600">{error}</span>}
    </label>
  );
}

export const inputClass =
  'w-full px-4 py-3 bg-slate-50 border border-slate-200 rounded-xl text-sm focus:outline-none focus:border-[#0037b0] focus:ring-4 focus:ring-blue-100 transition';

export const primaryButtonClass =
  'w-full py-3 rounded-xl bg-[#0037b0] hover:bg-blue-800 text-white font-bold text-sm shadow-md transition disabled:opacity-60 disabled:cursor-not-allowed';

export function ErrorBanner({ message }: { message?: string }) {
  if (!message) return null;
  return (
    <div role="alert" className="p-3 rounded-xl bg-red-50 border border-red-100 text-red-700 text-xs font-semibold">
      {message}
    </div>
  );
}
