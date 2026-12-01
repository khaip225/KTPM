import { HubConnection, HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr';
import { useEffect, useRef } from 'react';
import { sessionStore } from '../api/http';

/**
 * Kết nối SignalR dùng chung (mỗi hub 1 kết nối cho cả ứng dụng).
 * Token JWT gửi qua query "access_token" — backend đọc ở JwtBearerEvents.OnMessageReceived.
 */
const connections = new Map<string, HubConnection>();

function getConnection(path: string): HubConnection {
  let conn = connections.get(path);
  if (!conn) {
    conn = new HubConnectionBuilder()
      .withUrl(path, { accessTokenFactory: () => sessionStore.get()?.accessToken ?? '' })
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build();
    connections.set(path, conn);
  }
  if (conn.state === HubConnectionState.Disconnected) {
    conn.start().catch(() => {
      /* API chưa chạy / mất mạng: tự kết nối lại ở lần dùng sau */
    });
  }
  return conn;
}

export function stopAllConnections() {
  connections.forEach((c) => void c.stop());
  connections.clear();
}

export function hubInvoke(path: string, method: string, ...args: unknown[]) {
  const conn = getConnection(path);
  if (conn.state === HubConnectionState.Connected) void conn.invoke(method, ...args).catch(() => undefined);
}

/** Đăng ký nhận sự kiện từ hub; tự huỷ khi component unmount. */
export function useHubEvent<T>(path: string, event: string, handler: (payload: T) => void, enabled = true) {
  const ref = useRef(handler);
  ref.current = handler;

  useEffect(() => {
    if (!enabled) return;
    const conn = getConnection(path);
    const listener = (payload: T) => ref.current(payload);
    conn.on(event, listener);
    return () => conn.off(event, listener);
  }, [path, event, enabled]);
}

export const HUBS = {
  notifications: '/hubs/notifications',
  chat: '/hubs/chat',
} as const;
