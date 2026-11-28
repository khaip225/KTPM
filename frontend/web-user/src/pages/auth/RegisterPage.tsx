import React, { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { GraduationCap, Presentation } from 'lucide-react';
import { ApiError } from '../../api/http';
import { authApi } from '../../api/services';
import { AuthLayout, ErrorBanner, Field, inputClass, primaryButtonClass } from './AuthLayout';

type RegisterRole = 'STUDENT' | 'TUTOR';

const ROLE_OPTIONS: { value: RegisterRole; title: string; description: string; icon: React.ElementType }[] = [
  { value: 'STUDENT', title: 'Học viên / Phụ huynh', description: 'Tìm gia sư, đăng bài tìm lớp', icon: GraduationCap },
  { value: 'TUTOR', title: 'Gia sư', description: 'Nhận lớp, quản lý lịch dạy', icon: Presentation },
];

/** FR-AUTH-01: đăng ký bằng Email + SĐT, chọn vai trò. */
export default function RegisterPage() {
  const navigate = useNavigate();
  const [role, setRole] = useState<RegisterRole>('STUDENT');
  const [form, setForm] = useState({ fullName: '', email: '', phone: '', password: '', confirm: '' });
  const [fieldErrors, setFieldErrors] = useState<Record<string, string>>({});
  const [error, setError] = useState<string>();
  const [submitting, setSubmitting] = useState(false);

  const update = (key: keyof typeof form) => (e: React.ChangeEvent<HTMLInputElement>) =>
    setForm((f) => ({ ...f, [key]: e.target.value }));

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(undefined);
    setFieldErrors({});

    if (form.password !== form.confirm) {
      setFieldErrors({ confirm: 'Mật khẩu nhập lại không khớp.' });
      return;
    }

    setSubmitting(true);
    try {
      const otp = await authApi.register({
        fullName: form.fullName.trim(),
        email: form.email.trim(),
        phone: form.phone.trim(),
        password: form.password,
        role,
      });
      navigate('/verify-otp', { state: { email: otp.email, devOtp: otp.devOtp, expiresAt: otp.expiresAt } });
    } catch (err) {
      const apiError = err as ApiError;
      // Lỗi validate theo từng trường từ backend (FluentValidation): key = tên property (FullName, Email...).
      const mapped: Record<string, string> = {};
      for (const [key, messages] of Object.entries(apiError.fieldErrors)) {
        mapped[key.charAt(0).toLowerCase() + key.slice(1)] = messages[0];
      }
      setFieldErrors(mapped);
      setError(Object.keys(mapped).length ? undefined : apiError.message);
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <AuthLayout title="Tạo tài khoản" subtitle="Chỉ mất 1 phút — mã OTP sẽ được gửi để xác thực email.">
      <form onSubmit={handleSubmit} className="space-y-4">
        <ErrorBanner message={error} />

        <div className="grid grid-cols-2 gap-3" role="radiogroup" aria-label="Vai trò">
          {ROLE_OPTIONS.map(({ value, title, description, icon: Icon }) => (
            <button
              key={value}
              type="button"
              role="radio"
              aria-checked={role === value}
              onClick={() => setRole(value)}
              className={`text-left p-3.5 rounded-xl border transition ${
                role === value ? 'border-[#0037b0] bg-blue-50 ring-2 ring-blue-100' : 'border-slate-200 hover:bg-slate-50'
              }`}
            >
              <Icon className={`w-5 h-5 mb-2 ${role === value ? 'text-[#0037b0]' : 'text-slate-400'}`} />
              <p className="text-sm font-bold">{title}</p>
              <p className="text-[11px] text-slate-500">{description}</p>
            </button>
          ))}
        </div>

        <Field label="Họ và tên" error={fieldErrors.fullName}>
          <input className={inputClass} value={form.fullName} onChange={update('fullName')} required />
        </Field>
        <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
          <Field label="Email" error={fieldErrors.email}>
            <input className={inputClass} type="email" value={form.email} onChange={update('email')} autoComplete="email" required />
          </Field>
          <Field label="Số điện thoại" error={fieldErrors.phone}>
            <input className={inputClass} value={form.phone} onChange={update('phone')} placeholder="0905123456" required />
          </Field>
        </div>
        <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
          <Field label="Mật khẩu" error={fieldErrors.password}>
            <input
              className={inputClass}
              type="password"
              value={form.password}
              onChange={update('password')}
              autoComplete="new-password"
              required
            />
          </Field>
          <Field label="Nhập lại mật khẩu" error={fieldErrors.confirm}>
            <input
              className={inputClass}
              type="password"
              value={form.confirm}
              onChange={update('confirm')}
              autoComplete="new-password"
              required
            />
          </Field>
        </div>
        <p className="text-[11px] text-slate-400">Mật khẩu tối thiểu 8 ký tự, gồm cả chữ và số.</p>

        <button type="submit" disabled={submitting} className={primaryButtonClass}>
          {submitting ? 'Đang tạo tài khoản...' : 'Đăng ký'}
        </button>

        <p className="text-center text-sm text-slate-500">
          Đã có tài khoản?{' '}
          <Link to="/login" className="font-bold text-[#0037b0] hover:underline">
            Đăng nhập
          </Link>
        </p>
      </form>
    </AuthLayout>
  );
}
