import React, { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react';
import { sessionStore, setSessionExpiredHandler } from '../api/http';
import { authApi, meApi } from '../api/services';
import type { AuthResponse, MyProfile } from '../api/types';

type AuthStatus = 'loading' | 'authenticated' | 'anonymous';

interface AuthContextValue {
  status: AuthStatus;
  profile: MyProfile | null;
  /** Đăng nhập bằng email/SĐT + mật khẩu. Trả về hồ sơ sau khi đăng nhập. */
  login: (identifier: string, password: string) => Promise<MyProfile>;
  /** Xác thực OTP sau khi đăng ký → đăng nhập luôn. */
  verifyOtp: (email: string, code: string) => Promise<MyProfile>;
  logout: () => Promise<void>;
  /** Tải lại hồ sơ (sau khi cập nhật ở nơi khác). */
  reloadProfile: () => Promise<void>;
  setProfile: (profile: MyProfile) => void;
}

const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: React.ReactNode }) {
  const [status, setStatus] = useState<AuthStatus>(() => (sessionStore.get() ? 'loading' : 'anonymous'));
  const [profile, setProfileState] = useState<MyProfile | null>(null);

  const clearSession = useCallback(() => {
    sessionStore.clear();
    setProfileState(null);
    setStatus('anonymous');
  }, []);

  const startSession = useCallback(async (auth: AuthResponse) => {
    sessionStore.set({
      accessToken: auth.accessToken,
      refreshToken: auth.refreshToken,
      accessTokenExpiresAt: auth.accessTokenExpiresAt,
    });
    const me = await meApi.get();
    setProfileState(me);
    setStatus('authenticated');
    return me;
  }, []);

  // Khôi phục phiên khi tải lại trang.
  useEffect(() => {
    setSessionExpiredHandler(clearSession);
    if (!sessionStore.get()) return () => setSessionExpiredHandler(null);

    meApi
      .get()
      .then((me) => {
        setProfileState(me);
        setStatus('authenticated');
      })
      .catch(clearSession);

    return () => setSessionExpiredHandler(null);
  }, [clearSession]);

  const value = useMemo<AuthContextValue>(
    () => ({
      status,
      profile,
      login: async (identifier, password) => startSession(await authApi.login(identifier, password)),
      verifyOtp: async (email, code) => startSession(await authApi.verifyOtp(email, code)),
      logout: async () => {
        const refreshToken = sessionStore.get()?.refreshToken;
        if (refreshToken) await authApi.logout(refreshToken).catch(() => undefined);
        clearSession();
      },
      reloadProfile: async () => setProfileState(await meApi.get()),
      setProfile: setProfileState,
    }),
    [status, profile, startSession, clearSession],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth() {
  const context = useContext(AuthContext);
  if (!context) throw new Error('useAuth phải dùng bên trong <AuthProvider>');
  return context;
}
