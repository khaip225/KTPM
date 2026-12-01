import React, { useEffect, useMemo, useRef, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CheckCheck, FileText, Info, MessageSquare, Paperclip, Send, ShieldAlert } from 'lucide-react';
import { chatApi, type ChatMessageDto, type ChatRoomDto } from '../../api/phase3';
import { useAuth } from '../../auth/AuthContext';
import { avatarOf, roleLabel } from '../../lib/format';
import { HUBS, hubInvoke, useHubEvent } from '../../lib/realtime';
import { Empty, ErrorText, Loading } from '../../components/ui';

/** Nhắn tin 1-1 realtime (UC10, FR-CHAT). `openWithUserId`: mở ngay cuộc trò chuyện với người này. */
export default function ChatPage({ openWithUserId, onOpened }: { openWithUserId?: number | null; onOpened?: () => void }) {
  const { profile } = useAuth();
  const me = profile?.id ?? 0;
  const qc = useQueryClient();
  const [activeRoomId, setActiveRoomId] = useState<number | null>(null);

  const roomsQuery = useQuery({ queryKey: ['chat', 'rooms'], queryFn: chatApi.rooms });
  const rooms = roomsQuery.data ?? [];
  const activeRoom = rooms.find((r) => r.id === activeRoomId) ?? null;

  // Mở phòng với một người (từ hồ sơ gia sư / lớp học).
  useEffect(() => {
    if (!openWithUserId) return;
    chatApi.open(openWithUserId).then((room) => {
      qc.setQueryData<ChatRoomDto[]>(['chat', 'rooms'], (old = []) => [room, ...old.filter((r) => r.id !== room.id)]);
      setActiveRoomId(room.id);
      onOpened?.();
    }).catch(() => onOpened?.());
  }, [openWithUserId, qc, onOpened]);

  useEffect(() => {
    if (activeRoomId == null && rooms.length > 0 && !openWithUserId) setActiveRoomId(rooms[0].id);
  }, [rooms, activeRoomId, openWithUserId]);

  // Realtime: tin mới → cập nhật danh sách phòng + khung chat; trạng thái online/đã xem.
  useHubEvent<ChatMessageDto>(HUBS.chat, 'message', (m) => {
    qc.setQueryData<ChatMessageDto[]>(['chat', 'messages', m.roomId], (old) => (old && !old.some((x) => x.id === m.id) ? [...old, m] : old));
    void qc.invalidateQueries({ queryKey: ['chat', 'rooms'] });
  });
  useHubEvent<{ userId: number; online: boolean }>(HUBS.chat, 'presence', (p) => {
    qc.setQueryData<ChatRoomDto[]>(['chat', 'rooms'], (old) => old?.map((r) => (r.otherUserId === p.userId ? { ...r, otherOnline: p.online } : r)));
  });
  useHubEvent<{ roomId: number; at: string }>(HUBS.chat, 'read', (e) => {
    qc.setQueryData<ChatRoomDto[]>(['chat', 'rooms'], (old) => old?.map((r) => (r.id === e.roomId ? { ...r, otherLastReadAt: e.at } : r)));
  });

  return (
    <div className="grid grid-cols-1 lg:grid-cols-3 bg-white rounded-2xl border border-gray-100 overflow-hidden shadow-lg min-h-[600px] text-left" id="chat-page">
      <aside className="lg:col-span-1 border-r border-gray-100 flex flex-col">
        <header className="p-4 border-b border-gray-100 bg-gray-50/50">
          <h3 className="font-display font-bold text-gray-900 text-sm">Tin nhắn</h3>
          <p className="text-[10px] text-gray-400 font-medium">SĐT/email chỉ hiển thị khi hai bên đã có lớp chính thức</p>
        </header>
        {roomsQuery.isLoading && <Loading />}
        <ErrorText error={roomsQuery.error} />
        {!roomsQuery.isLoading && rooms.length === 0 && (
          <div className="p-6 text-xs text-gray-500">Chưa có cuộc trò chuyện. Mở hồ sơ gia sư hoặc lớp học và bấm "Nhắn tin".</div>
        )}
        <div className="flex-1 overflow-y-auto divide-y divide-gray-50">
          {rooms.map((r) => (
            <button
              key={r.id}
              onClick={() => setActiveRoomId(r.id)}
              className={`w-full text-left p-4 flex items-center gap-3 transition-all ${activeRoomId === r.id ? 'bg-blue-50/70 border-l-4 border-blue-600' : 'hover:bg-gray-50'}`}
              data-testid="chat-room"
            >
              <div className="relative shrink-0">
                <img src={avatarOf(r.otherName, r.otherAvatarUrl)} alt={r.otherName} className="w-11 h-11 rounded-full object-cover border" />
                <span className={`absolute bottom-0 right-0 w-3 h-3 border-2 border-white rounded-full ${r.otherOnline ? 'bg-emerald-500' : 'bg-gray-300'}`} />
              </div>
              <div className="flex-1 min-w-0">
                <div className="flex justify-between items-baseline gap-2">
                  <h4 className="font-display font-extrabold text-xs text-gray-950 truncate">{r.otherName}</h4>
                  <span className="text-[9px] text-gray-400 shrink-0">{r.lastMessageAt ? new Date(r.lastMessageAt).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' }) : ''}</span>
                </div>
                <p className="text-xs text-gray-500 truncate mt-1">{r.lastMessagePreview ?? 'Bắt đầu trò chuyện'}</p>
                <div className="flex justify-between items-center mt-1.5">
                  <span className="text-[9px] font-bold bg-[#edf0ff] text-[#0037b0] px-2 py-0.5 rounded-lg uppercase">{roleLabel[r.otherRole] ?? r.otherRole}</span>
                  {r.unreadCount > 0 && (
                    <span className="bg-red-500 text-white rounded-full text-[9px] font-black min-w-4.5 h-4.5 px-1 flex items-center justify-center" data-testid="chat-unread">{r.unreadCount}</span>
                  )}
                </div>
              </div>
            </button>
          ))}
        </div>
      </aside>

      <section className="lg:col-span-2 bg-slate-50 flex flex-col min-h-[600px]">
        {activeRoom ? (
          <Conversation key={activeRoom.id} room={activeRoom} me={me} />
        ) : (
          <div className="flex-1 flex flex-col items-center justify-center p-12 text-center gap-3">
            <MessageSquare className="w-10 h-10 text-[#0037b0]" />
            <p className="text-xs text-gray-500 max-w-sm">Chọn một cuộc trò chuyện để nhắn tin, gửi ảnh bài tập hoặc tài liệu PDF.</p>
          </div>
        )}
      </section>
    </div>
  );
}

function Conversation({ room, me }: { room: ChatRoomDto; me: number }) {
  const qc = useQueryClient();
  const [text, setText] = useState('');
  const [typing, setTyping] = useState(false);
  const fileRef = useRef<HTMLInputElement>(null);
  const bottomRef = useRef<HTMLDivElement>(null);
  const lastTypingSent = useRef(0);

  const messagesQuery = useQuery({ queryKey: ['chat', 'messages', room.id], queryFn: () => chatApi.messages(room.id) });
  const messages = messagesQuery.data ?? [];

  const markRead = () => chatApi.markRead(room.id).then(() => {
    qc.setQueryData<ChatRoomDto[]>(['chat', 'rooms'], (old) => old?.map((r) => (r.id === room.id ? { ...r, unreadCount: 0 } : r)));
  });

  useEffect(() => {
    void markRead();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [room.id, messages.length]);

  useEffect(() => {
    bottomRef.current?.scrollIntoView({ behavior: 'smooth' });
  }, [messages.length]);

  useHubEvent<{ userId: string }>(HUBS.chat, 'typing', (e) => {
    if (Number(e.userId) !== room.otherUserId) return;
    setTyping(true);
    window.setTimeout(() => setTyping(false), 2500);
  });

  const append = (m: ChatMessageDto) =>
    qc.setQueryData<ChatMessageDto[]>(['chat', 'messages', room.id], (old = []) => (old.some((x) => x.id === m.id) ? old : [...old, m]));

  const send = useMutation({
    mutationFn: () => chatApi.send(room.id, text.trim()),
    onSuccess: (m) => {
      append(m);
      setText('');
      void qc.invalidateQueries({ queryKey: ['chat', 'rooms'] });
    },
  });
  const sendFile = useMutation({
    mutationFn: (file: File) => chatApi.sendFile(room.id, file),
    onSuccess: (m) => append(m),
  });

  // "Đã xem": tin cuối của mình được gửi trước thời điểm đối phương đọc.
  const lastMine = useMemo(() => [...messages].reverse().find((m) => m.senderUserId === me), [messages, me]);
  const seen = lastMine && room.otherLastReadAt && new Date(room.otherLastReadAt) >= new Date(lastMine.createdAt);

  return (
    <>
      <header className="p-4 bg-white border-b border-gray-100 flex items-center gap-3">
        <img src={avatarOf(room.otherName, room.otherAvatarUrl)} alt={room.otherName} className="w-10 h-10 rounded-full object-cover border" />
        <div className="flex-1">
          <h3 className="font-display font-bold text-sm text-gray-900">{room.otherName}</h3>
          <p className={`text-[10px] font-semibold ${room.otherOnline ? 'text-emerald-600' : 'text-gray-400'}`} data-testid="chat-presence">
            {typing ? 'Đang soạn tin…' : room.otherOnline ? '● Đang hoạt động' : 'Ngoại tuyến'}
          </p>
        </div>
      </header>

      {!room.contactSharingAllowed && (
        <div className="mx-4 mt-3 p-2.5 rounded-xl bg-amber-50 border border-amber-200 text-[11px] text-amber-800 flex gap-2 items-start">
          <ShieldAlert className="w-4 h-4 shrink-0" />
          Theo quy định BR-01, số điện thoại / email / link mạng xã hội sẽ bị che (***) cho đến khi hai bên có lớp học chính thức.
        </div>
      )}

      <div className="flex-1 overflow-y-auto p-4 space-y-3 max-h-[460px]" data-testid="chat-messages">
        {messagesQuery.isLoading && <Loading />}
        {messages.map((m) => {
          const mine = m.senderUserId === me;
          const isImage = m.attachmentType?.startsWith('image/');
          return (
            <div key={m.id} className={`flex ${mine ? 'justify-end' : 'justify-start'}`}>
              <div className={`max-w-[75%] rounded-2xl px-3.5 py-2 text-sm shadow-sm ${mine ? 'bg-[#0037b0] text-white rounded-br-sm' : 'bg-white text-gray-800 border border-gray-100 rounded-bl-sm'}`}>
                {m.attachmentUrl && (isImage ? (
                  <a href={m.attachmentUrl} target="_blank" rel="noreferrer"><img src={m.attachmentUrl} alt={m.attachmentName ?? 'ảnh'} className="rounded-lg max-h-56 mb-1" /></a>
                ) : (
                  <a href={m.attachmentUrl} target="_blank" rel="noreferrer" className={`flex items-center gap-1.5 underline text-xs mb-1 ${mine ? 'text-blue-100' : 'text-[#0037b0]'}`}>
                    <FileText className="w-4 h-4" /> {m.attachmentName}
                  </a>
                ))}
                {m.content && <p className="whitespace-pre-wrap break-words">{m.content}</p>}
                <div className={`text-[9px] mt-1 flex items-center gap-1 ${mine ? 'text-blue-200 justify-end' : 'text-gray-400'}`}>
                  {m.isMasked && <span title="Đã che thông tin liên hệ (BR-01)" className="inline-flex items-center gap-0.5"><Info className="w-3 h-3" />đã che</span>}
                  {new Date(m.createdAt).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' })}
                </div>
              </div>
            </div>
          );
        })}
        {seen && <p className="text-[10px] text-right text-gray-400 flex items-center justify-end gap-1" data-testid="chat-seen"><CheckCheck className="w-3.5 h-3.5 text-[#0037b0]" /> Đã xem</p>}
        <div ref={bottomRef} />
      </div>

      <ErrorText error={send.error ?? sendFile.error} />
      <form
        className="p-3 bg-white border-t border-gray-100 flex items-center gap-2"
        onSubmit={(e) => {
          e.preventDefault();
          if (text.trim()) send.mutate();
        }}
      >
        <input ref={fileRef} type="file" accept="image/png,image/jpeg,image/webp,application/pdf" className="hidden"
          onChange={(e) => {
            const f = e.target.files?.[0];
            if (f) sendFile.mutate(f);
            e.target.value = '';
          }} />
        <button type="button" onClick={() => fileRef.current?.click()} className="p-2.5 rounded-xl hover:bg-gray-100 text-gray-500" title="Gửi ảnh / PDF" disabled={sendFile.isPending}>
          <Paperclip className="w-5 h-5" />
        </button>
        <input
          value={text}
          onChange={(e) => {
            setText(e.target.value);
            if (Date.now() - lastTypingSent.current > 2000) {
              lastTypingSent.current = Date.now();
              hubInvoke(HUBS.chat, 'Typing', room.otherUserId);
            }
          }}
          placeholder="Nhập tin nhắn…"
          className="flex-1 px-3 py-2.5 bg-gray-50 border border-gray-200 rounded-xl text-sm outline-none focus:border-[#0037b0]"
          maxLength={2000}
          data-testid="chat-input"
        />
        <button type="submit" disabled={send.isPending || !text.trim()} className="p-2.5 rounded-xl bg-[#0037b0] text-white disabled:opacity-50" data-testid="chat-send">
          <Send className="w-5 h-5" />
        </button>
      </form>
    </>
  );
}

