import axios, { AxiosError, type InternalAxiosRequestConfig } from 'axios';

/**
 * HTTP client dùng chung cho mọi lời gọi API.
 * - Tự gắn JWT vào header Authorization.
 * - Gặp 401 → tự gọi /auth/refresh (chỉ 1 lần cho nhiều request cùng lúc) rồi gửi lại request.
 * - Chuẩn hoá lỗi ProblemDetails của backend thành ApiError.
 */
export const API_BASE_URL: string = import.meta.env.VITE_API_BASE_URL ?? '/api/v1';

const SESSION_KEY = 'tutormatch.session';

export interface StoredSession {
  accessToken: string;
  refreshToken: string;
  accessTokenExpiresAt: string;
}

export const sessionStore = {
  get(): StoredSession | null {
    try {
      const raw = localStorage.getItem(SESSION_KEY);
      return raw ? (JSON.parse(raw) as StoredSession) : null;
    } catch {
      return null;
    }
  },
  set(session: StoredSession) {
    try {
      localStorage.setItem(SESSION_KEY, JSON.stringify(session));
    } catch {
      /* trình duyệt chặn storage: phiên chỉ tồn tại trong tab hiện tại */
    }
  },
  clear() {
    try {
      localStorage.removeItem(SESSION_KEY);
    } catch {
      /* ignore */
    }
  },
};

/** Lỗi API đã chuẩn hoá: `code` là mã nghiệp vụ backend (vd. "Auth.NotVerified"). */
export class ApiError extends Error {
  constructor(
    message: string,
    public readonly status: number,
    public readonly code?: string,
    public readonly fieldErrors: Record<string, string[]> = {},
  ) {
    super(message);
    this.name = 'ApiError';
  }
}

interface ProblemDetails {
  title?: string;
  detail?: string;
  code?: string;
  errors?: Record<string, string[]>;
}

export function toApiError(error: unknown): ApiError {
  if (error instanceof ApiError) return error;
  if (axios.isAxiosError(error)) {
    const status = error.response?.status ?? 0;
    const problem = (error.response?.data ?? {}) as ProblemDetails;
    const fieldErrors = problem.errors ?? {};
    const firstFieldError = Object.values(fieldErrors)[0]?.[0];
    const message =
      status === 0
        ? 'Không kết nối được máy chủ. Kiểm tra API (https://localhost:7001) đã chạy chưa.'
        : status === 429
          ? 'Bạn thao tác quá nhanh, vui lòng thử lại sau ít phút.'
          : firstFieldError ?? problem.detail ?? problem.title ?? `Lỗi ${status}`;
    return new ApiError(message, status, problem.code, fieldErrors);
  }
  return new ApiError(error instanceof Error ? error.message : 'Lỗi không xác định', 0);
}

export const http = axios.create({ baseURL: API_BASE_URL });

http.interceptors.request.use((config) => {
  const session = sessionStore.get();
  if (session?.accessToken) {
    config.headers.Authorization = `Bearer ${session.accessToken}`;
  }
  return config;
});

let refreshInFlight: Promise<StoredSession | null> | null = null;
let onSessionExpired: (() => void) | null = null;

/** AuthContext đăng ký hàm này để chuyển về trang đăng nhập khi phiên hết hạn hẳn. */
export function setSessionExpiredHandler(handler: (() => void) | null) {
  onSessionExpired = handler;
}

async function refreshSession(): Promise<StoredSession | null> {
  const current = sessionStore.get();
  if (!current?.refreshToken) return null;
  try {
    const { data } = await axios.post(`${API_BASE_URL}/auth/refresh`, { refreshToken: current.refreshToken });
    const next: StoredSession = {
      accessToken: data.accessToken,
      refreshToken: data.refreshToken,
      accessTokenExpiresAt: data.accessTokenExpiresAt,
    };
    sessionStore.set(next);
    return next;
  } catch {
    sessionStore.clear();
    return null;
  }
}

http.interceptors.response.use(
  (response) => response,
  async (error: AxiosError) => {
    const original = error.config as (InternalAxiosRequestConfig & { _retried?: boolean }) | undefined;
    const isAuthCall = original?.url?.startsWith('/auth/') ?? false;

    if (error.response?.status === 401 && original && !original._retried && !isAuthCall && sessionStore.get()) {
      original._retried = true;
      refreshInFlight ??= refreshSession().finally(() => {
        refreshInFlight = null;
      });
      const session = await refreshInFlight;
      if (session) {
        original.headers.Authorization = `Bearer ${session.accessToken}`;
        return http(original);
      }
      onSessionExpired?.();
    }

    throw toApiError(error);
  },
);
