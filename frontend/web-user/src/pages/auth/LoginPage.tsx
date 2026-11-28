import React, { useState } from 'react';
import { Link, useLocation, useNavigate } from 'react-router-dom';
import { Eye, EyeOff } from 'lucide-react';
import { ApiError } from '../../api/http';
import { authApi } from '../../api/services';
import { useAuth } from '../../auth/AuthContext';
import { AuthLayout, ErrorBanner, Field, inputClass, primaryButtonClass } from './AuthLayout';

export default function LoginPage() {
  const { login } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const [identifier, setIdentifier] = useState('');
  const [password, setPassword] = useState('');
  const [showPassword, setShowPassword] = useState(false);
  const [error, setError] = useState<string>();
  const [submitting, setSubmitting] = useState(false);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(undefined);
    setSubmitting(true);
    try {
      const me = await login(identifier.trim(), password);
      if (me.role === 'ADMIN') {
        setError('Tài khoản quản trị vui lòng đăng nhập tại trang Admin (http://localhost:3000).');
        return;
      }
      const from = (location.state as { from?: string } | null)?.from;
      navigate(from && from !== '/login' ? from : '/', { replace: true });
    } catch (err) {
      const apiError = err as ApiError;
      if (apiError.code === 'Auth.NotVerified' && identifier.includes('@')) {
        // Đã đăng ký nhưng chưa nhập OTP → gửi lại mã và chuyển sang màn OTP.
        const otp = await authApi.resendOtp(identifier.trim()).catch(() => null);
        navigate('/verify-otp', { state: { email: identifier.trim(), devOtp: otp?.devOtp, expiresAt: otp?.expiresAt } });
        return;
      }
      setError(apiError.message);
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <AuthLayout title="Đăng nhập" subtitle="Chào mừng bạn quay lại Tutor Match.">
      <form onSubmit={handleSubmit} className="space-y-5">
        <ErrorBanner message={error} />

        <Field label="Email hoặc số điện thoại">
          <input
            className={inputClass}
            value={identifier}
            onChange={(e) => setIdentifier(e.target.value)}
            placeholder="ban@example.com hoặc 0905123456"
            autoComplete="username"
            required
          />
        </Field>

        <Field label="Mật khẩu">
          <div className="relative">
            <input
              className={`${inputClass} pr-11`}
              type={showPassword ? 'text' : 'password'}
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              autoComplete="current-password"
              required
            />
            <button
              type="button"
              onClick={() => setShowPassword((v) => !v)}
              className="absolute inset-y-0 right-3 flex items-center text-slate-400 hover:text-slate-600"
              aria-label={showPassword ? 'Ẩn mật khẩu' : 'Hiện mật khẩu'}
            >
              {showPassword ? <EyeOff className="w-4 h-4" /> : <Eye className="w-4 h-4" />}
            </button>
          </div>
        </Field>

        <button type="submit" disabled={submitting} className={primaryButtonClass}>
          {submitting ? 'Đang đăng nhập...' : 'Đăng nhập'}
        </button>

        <p className="text-center text-sm text-slate-500">
          Chưa có tài khoản?{' '}
          <Link to="/register" className="font-bold text-[#0037b0] hover:underline">
            Đăng ký ngay
          </Link>
        </p>

        {import.meta.env.DEV && (
          <div className="p-3 rounded-xl bg-amber-50 border border-amber-100 text-[11px] text-amber-800 space-y-0.5">
            <p className="font-bold">Tài khoản demo (môi trường dev):</p>
            <p>Học viên: student@tutormatch.vn / Student@123</p>
            <p>Gia sư: tutor@tutormatch.vn / Tutor@123</p>
          </div>
        )}
      </form>
    </AuthLayout>
  );
}
