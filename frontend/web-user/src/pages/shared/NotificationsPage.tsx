import React, { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Bell, BookOpen, CalendarClock, CheckCheck, CircleDollarSign, LifeBuoy, MessageSquare, ShieldCheck, Star } from 'lucide-react';
import { notificationsApi, type NotificationDto } from '../../api/phase3';
import { HUBS, useHubEvent } from '../../lib/realtime';
import { Empty, ErrorText, Loading } from '../../components/ui';

export const NOTIFICATIONS_KEY = ['notifications'] as const;

/**
 * Badge chuông + toast realtime. Dùng 1 lần ở App: lắng nghe sự kiện "notification" từ /hubs/notifications.
 */
export function useNotificationsLive(onToast: (n: NotificationDto) => void) {
  const qc = useQueryClient();
  const query = useQuery({ queryKey: NOTIFICATIONS_KEY, queryFn: () => notificationsApi.list(false, 50), refetchInterval: 60_000 });
  useHubEvent<NotificationDto>(HUBS.notifications, 'notification', (n) => {
    void qc.invalidateQueries({ queryKey: NOTIFICATIONS_KEY });
    onToast(n);
  });
  return query.data?.unread ?? 0;
}

const iconOf: Record<string, React.ReactNode> = {
  Schedule: <CalendarClock className="w-5 h-5" />,
  Payment: <CircleDollarSign className="w-5 h-5" />,
  Commission: <CircleDollarSign className="w-5 h-5" />,
  Chat: <MessageSquare className="w-5 h-5" />,
  Review: <Star className="w-5 h-5" />,
  Kyc: <ShieldCheck className="w-5 h-5" />,
  Ticket: <LifeBuoy className="w-5 h-5" />,
  Class: <BookOpen className="w-5 h-5" />,
};

const colorOf: Record<string, string> = {
  Schedule: 'bg-amber-100 text-amber-800',
  Payment: 'bg-emerald-100 text-emerald-800',
  Commission: 'bg-orange-100 text-orange-800',
  Chat: 'bg-blue-100 text-blue-800',
  Review: 'bg-yellow-100 text-yellow-800',
  Kyc: 'bg-violet-100 text-violet-800',
  Ticket: 'bg-rose-100 text-rose-800',
  Class: 'bg-sky-100 text-sky-800',
};

/** Trung tâm thông báo (UC11). Bấm thông báo → đánh dấu đã đọc + mở trang liên quan. */
export default function NotificationsPage({ onNavigate }: { onNavigate: (link: string) => void }) {
  const qc = useQueryClient();
  const [unreadOnly, setUnreadOnly] = useState(false);
  const query = useQuery({ queryKey: [...NOTIFICATIONS_KEY, unreadOnly], queryFn: () => notificationsApi.list(unreadOnly, 100) });
  const refresh = () => qc.invalidateQueries({ queryKey: NOTIFICATIONS_KEY });

  const readAll = useMutation({ mutationFn: notificationsApi.markAllRead, onSuccess: refresh });
  const open = async (n: NotificationDto) => {
    if (!n.isRead) {
      await notificationsApi.markRead(n.id);
      void refresh();
    }
    if (n.link) onNavigate(n.link);
  };

  const items = query.data?.items ?? [];
  return (
    <div className="space-y-6 max-w-2xl mx-auto text-left" id="notifications-page">
      <div className="flex flex-wrap gap-3 justify-between items-center border-b border-gray-100 pb-5">
        <div>
          <h2 className="font-display font-black text-xl text-gray-900 tracking-tight">Thông báo</h2>
          <p className="text-xs text-gray-500 mt-1">Lịch học, học phí, tin nhắn, đánh giá… cập nhật theo thời gian thực.</p>
        </div>
        <div className="flex gap-2">
          <button onClick={() => setUnreadOnly(!unreadOnly)} className={`text-xs font-bold px-3 py-2 rounded-xl border ${unreadOnly ? 'bg-blue-50 border-blue-200 text-[#0037b0]' : 'bg-white border-gray-200 text-gray-600'}`}>
            {unreadOnly ? 'Đang lọc: chưa đọc' : 'Chỉ chưa đọc'}
          </button>
          <button onClick={() => readAll.mutate()} disabled={readAll.isPending || (query.data?.unread ?? 0) === 0}
            className="text-xs text-[#0037b0] font-bold border border-blue-200 px-3 py-2 rounded-xl bg-white hover:bg-blue-50 disabled:opacity-50 inline-flex items-center gap-1" id="btn-read-all">
            <CheckCheck className="w-4 h-4" /> Đọc tất cả ({query.data?.unread ?? 0})
          </button>
        </div>
      </div>

      {query.isLoading && <Loading />}
      <ErrorText error={query.error} />
      {!query.isLoading && items.length === 0 && <Empty title="Không có thông báo" hint="Thông báo mới sẽ xuất hiện ở đây ngay khi có." />}

      {items.length > 0 && (
        <div className="bg-white rounded-2xl border border-gray-100 divide-y divide-gray-50 overflow-hidden shadow-sm">
          {items.map((n) => (
            <button key={n.id} onClick={() => void open(n)} className={`w-full text-left p-5 flex gap-4 transition-colors ${n.isRead ? 'hover:bg-gray-50/60' : 'bg-blue-50/40 hover:bg-blue-50'}`} data-testid="notification-item">
              <div className={`w-10 h-10 rounded-full flex items-center justify-center shrink-0 ${colorOf[n.type] ?? 'bg-gray-100 text-gray-700'}`}>
                {iconOf[n.type] ?? <Bell className="w-5 h-5" />}
              </div>
              <div className="flex-1 min-w-0">
                <div className="flex justify-between items-center gap-4">
                  <h4 className={`font-display text-sm ${n.isRead ? 'font-semibold text-gray-700' : 'font-bold text-gray-950'}`}>{n.title}</h4>
                  <span className="text-[10px] text-gray-400 font-semibold shrink-0">{new Date(n.createdAt).toLocaleString('vi-VN')}</span>
                </div>
                <p className="text-gray-500 mt-1 leading-relaxed text-xs">{n.content}</p>
              </div>
              {!n.isRead && <span className="w-2 h-2 rounded-full bg-[#0037b0] mt-2 shrink-0" />}
            </button>
          ))}
        </div>
      )}
    </div>
  );
}
