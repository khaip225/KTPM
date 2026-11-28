import React, { useEffect, useState } from 'react';
import { Link, Navigate, useLocation, useNavigate } from 'react-router-dom';
import { ApiError } from '../../api/http';
import { authApi } from '../../api/services';
import { useAuth } from '../../auth/AuthContext';
import { AuthLayout, ErrorBanner, Field, inputClass, primaryButtonClass } from './AuthLayout';

interface OtpState {
  email: string;
  devOtp?: string | null;
  expiresAt?: string;
}

const RESEND_SECONDS = 60;

/** FR-AUTH-02: nhập mã OTP 6 số để kích hoạt tài khoản. */
export default function VerifyOtpPage() {
  const { verifyOtp } = useAuth();
  const navigate = useNavigate();
  const state = useLocation().state as OtpState | null;
  const [code, setCode] = useState('');
  const [devOtp, setDevOtp] = useState(state?.devOtp ?? null);
  const [error, setError] = useState<string>();
  const [info, setInfo] = useState<string>();
  const [submitting, setSubmitting] = useState(false);
  const [cooldown, setCooldown] = useState(RESEND_SECONDS);

  useEffect(() => {
    if (cooldown <= 0) return;
    const timer = setTimeout(() => setCooldown((s) => s - 1), 1000);
    return () => clearTimeout(timer);
  }, [cooldown]);

  if (!state?.email) return <Navigate to="/register" replace />;

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(undefined);
    setSubmitting(true);
    try {
      await verifyOtp(state.email, code.trim());
      navigate('/', { replace: true });
    } catch (err) {
      setError((err as ApiError).message);
    } finally {
      setSubmitting(false);
    }
  };

  const handleResend = async () => {
    setError(undefined);
    try {
      const otp = await authApi.resendOtp(state.email);
      setDevOtp(otp.devOtp ?? null);
      setInfo('Đã gửi mã OTP mới.');
      setCooldown(RESEND_SECONDS);
    } catch (err) {
      setError((err as ApiError).message);
    }
  };

  return (
    <AuthLayout title="Xác thực tài khoản" subtitle={`Nhập mã gồm 6 chữ số đã gửi tới ${state.email}.`}>
      <form onSubmit={handleSubmit} className="space-y-5">
        <ErrorBanner message={error} />
        {info && <p className="text-xs font-semibold text-emerald-700">{info}</p>}

        {devOtp && (
          <div className="p-3 rounded-xl bg-amber-50 border border-amber-100 text-xs text-amber-800">
            <b>Môi trường dev:</b> mã OTP là <span className="font-mono font-bold tracking-widest">{devOtp}</span> (cũng in trong log API).
          </div>
        )}

        <Field label="Mã OTP">
          <input
            className={`${inputClass} text-center font-mono text-xl tracking-[0.5em]`}
            value={code}
            onChange={(e) => setCode(e.target.value.replace(/\D/g, '').slice(0, 6))}
            inputMode="numeric"
            autoComplete="one-time-code"
            placeholder="••••••"
            required
          />
        </Field>

        <button type="submit" disabled={submitting || code.length !== 6} className={primaryButtonClass}>
          {submitting ? 'Đang xác thực...' : 'Xác thực'}
        </button>

        <div className="flex justify-between text-sm">
          <Link to="/login" className="text-slate-500 hover:underline">
            Quay lại đăng nhập
          </Link>
          <button
            type="button"
            onClick={handleResend}
            disabled={cooldown > 0}
            className="font-bold text-[#0037b0] disabled:text-slate-400"
          >
            {cooldown > 0 ? `Gửi lại mã (${cooldown}s)` : 'Gửi lại mã'}
          </button>
        </div>
      </form>
    </AuthLayout>
  );
}
