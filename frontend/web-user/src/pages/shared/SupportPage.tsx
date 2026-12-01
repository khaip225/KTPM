import React, { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ArrowLeft, FileText, LifeBuoy, Paperclip, Plus, Send } from 'lucide-react';
import { supportApi, type TicketDto } from '../../api/phase3';
import { Badge, Empty, ErrorText, Loading, btnGhost, btnPrimary, inputCls } from '../../components/ui';

const CATEGORIES: { value: string; label: string }[] = [
  { value: 'Payment', label: 'Học phí / thanh toán' },
  { value: 'Class', label: 'Lớp học / lịch học' },
  { value: 'Report', label: 'Báo cáo vi phạm' },
  { value: 'Account', label: 'Tài khoản' },
  { value: 'Technical', label: 'Lỗi kỹ thuật' },
  { value: 'Other', label: 'Khác' },
];

export const TICKET_STATUS: Record<string, { text: string; cls: string }> = {
  Open: { text: 'Mới gửi', cls: 'bg-blue-50 text-blue-700' },
  InProgress: { text: 'Đang xử lý', cls: 'bg-amber-50 text-amber-700' },
  Resolved: { text: 'Đã giải quyết', cls: 'bg-emerald-50 text-emerald-700' },
  Closed: { text: 'Đã đóng', cls: 'bg-gray-100 text-gray-600' },
};

export const TICKET_PRIORITY: Record<string, { text: string; cls: string }> = {
  Low: { text: 'Thấp', cls: 'bg-gray-100 text-gray-600' },
  Normal: { text: 'Bình thường', cls: 'bg-sky-50 text-sky-700' },
  High: { text: 'Cao', cls: 'bg-orange-50 text-orange-700' },
  Urgent: { text: 'Khẩn cấp', cls: 'bg-red-50 text-red-700' },
};

/** "Hộp thư cứu cánh" — gửi yêu cầu hỗ trợ cho quản trị viên & theo dõi phản hồi (UC12). */
export default function SupportPage() {
  const [openId, setOpenId] = useState<number | null>(null);
  const [creating, setCreating] = useState(false);
  const query = useQuery({ queryKey: ['support', 'mine'], queryFn: supportApi.mine });

  if (openId) return <TicketThread id={openId} onBack={() => setOpenId(null)} />;

  return (
    <div className="max-w-3xl mx-auto space-y-6 text-left" id="support-page">
      <div className="flex justify-between items-center gap-3 border-b border-gray-100 pb-5">
        <div>
          <h2 className="font-display font-black text-xl text-gray-900 flex items-center gap-2"><LifeBuoy className="w-5 h-5 text-[#0037b0]" /> Hộp thư cứu cánh</h2>
          <p className="text-xs text-gray-500 mt-1">Gặp sự cố về lớp học, học phí hay tài khoản? Gửi yêu cầu — quản trị viên phản hồi trong 24h.</p>
        </div>
        <button className={btnPrimary} onClick={() => setCreating(!creating)} id="btn-new-ticket"><Plus className="w-4 h-4" /> Tạo yêu cầu</button>
      </div>

      {creating && <NewTicketForm onDone={() => setCreating(false)} />}

      {query.isLoading && <Loading />}
      <ErrorText error={query.error} />
      {!query.isLoading && (query.data ?? []).length === 0 && <Empty title="Chưa có yêu cầu hỗ trợ" hint="Các yêu cầu bạn gửi sẽ hiển thị ở đây." />}

      <div className="space-y-3">
        {(query.data ?? []).map((t) => (
          <button key={t.id} onClick={() => setOpenId(t.id)} className="w-full text-left bg-white border border-gray-100 rounded-2xl p-4 hover:shadow-md transition-all" data-testid="ticket-item">
            <div className="flex justify-between gap-3 items-start">
              <div className="min-w-0">
                <p className="text-[10px] font-bold text-gray-400">#{t.id} · {CATEGORIES.find((c) => c.value === t.category)?.label ?? t.category}</p>
                <h4 className="font-display font-bold text-sm text-gray-900 truncate">{t.title}</h4>
                <p className="text-xs text-gray-500 truncate mt-1">{t.lastMessage}</p>
              </div>
              <div className="flex flex-col items-end gap-1 shrink-0">
                <Badge {...TICKET_STATUS[t.status]} />
                <span className="text-[10px] text-gray-400">{new Date(t.lastActivityAt).toLocaleString('vi-VN')}</span>
              </div>
            </div>
          </button>
        ))}
      </div>
    </div>
  );
}

function NewTicketForm({ onDone }: { onDone: () => void }) {
  const qc = useQueryClient();
  const [title, setTitle] = useState('');
  const [category, setCategory] = useState('Class');
  const [content, setContent] = useState('');
  const [file, setFile] = useState<File | null>(null);
  const create = useMutation({
    mutationFn: () => supportApi.create(title, category, content, file),
    onSuccess: () => {
      void qc.invalidateQueries({ queryKey: ['support'] });
      onDone();
    },
  });

  return (
    <form className="bg-white border border-gray-100 rounded-2xl p-5 space-y-3 shadow-sm" onSubmit={(e) => { e.preventDefault(); create.mutate(); }} id="ticket-form">
      <div className="grid sm:grid-cols-3 gap-3">
        <input className={`${inputCls} sm:col-span-2`} placeholder="Tiêu đề ngắn gọn" value={title} onChange={(e) => setTitle(e.target.value)} required maxLength={255} name="title" />
        <select className={inputCls} value={category} onChange={(e) => setCategory(e.target.value)} name="category">
          {CATEGORIES.map((c) => <option key={c.value} value={c.value}>{c.label}</option>)}
        </select>
      </div>
      <textarea className={`${inputCls} min-h-28`} placeholder="Mô tả chi tiết vấn đề (thời gian, lớp học, số tiền…)" value={content} onChange={(e) => setContent(e.target.value)} required maxLength={4000} name="content" />
      <label className="flex items-center gap-2 text-xs text-gray-600 cursor-pointer">
        <Paperclip className="w-4 h-4" /> {file ? file.name : 'Đính kèm ảnh chụp màn hình / PDF (tuỳ chọn, ≤10MB)'}
        <input type="file" className="hidden" accept="image/png,image/jpeg,image/webp,application/pdf" onChange={(e) => setFile(e.target.files?.[0] ?? null)} />
      </label>
      <ErrorText error={create.error} />
      <div className="flex gap-2 justify-end">
        <button type="button" className={btnGhost} onClick={onDone}>Huỷ</button>
        <button type="submit" className={btnPrimary} disabled={create.isPending}>Gửi yêu cầu</button>
      </div>
    </form>
  );
}

function TicketThread({ id, onBack }: { id: number; onBack: () => void }) {
  const qc = useQueryClient();
  const [reply, setReply] = useState('');
  const [file, setFile] = useState<File | null>(null);
  const query = useQuery({ queryKey: ['support', 'ticket', id], queryFn: () => supportApi.get(id), refetchInterval: 15_000 });
  const t: TicketDto | undefined = query.data;

  const send = useMutation({
    mutationFn: () => supportApi.reply(id, reply, file),
    onSuccess: (data) => {
      qc.setQueryData(['support', 'ticket', id], data);
      void qc.invalidateQueries({ queryKey: ['support', 'mine'] });
      setReply('');
      setFile(null);
    },
  });
  const close = useMutation({
    mutationFn: () => supportApi.close(id),
    onSuccess: () => qc.invalidateQueries({ queryKey: ['support'] }),
  });

  return (
    <div className="max-w-3xl mx-auto space-y-4 text-left" id="ticket-thread">
      <button onClick={onBack} className="text-xs font-bold text-gray-500 inline-flex items-center gap-1 hover:text-[#0037b0]"><ArrowLeft className="w-4 h-4" /> Danh sách yêu cầu</button>
      {query.isLoading && <Loading />}
      {t && (
        <>
          <div className="bg-white rounded-2xl border border-gray-100 p-5 flex justify-between gap-3">
            <div>
              <p className="text-[10px] font-bold text-gray-400">#{t.id} · tạo {new Date(t.createdAt).toLocaleString('vi-VN')}</p>
              <h3 className="font-display font-bold text-gray-900">{t.title}</h3>
            </div>
            <div className="flex flex-col items-end gap-1">
              <Badge {...TICKET_STATUS[t.status]} />
              <Badge {...(TICKET_PRIORITY[t.priority] ?? TICKET_PRIORITY.Normal)} />
            </div>
          </div>

          <div className="space-y-3">
            {(t.messages ?? []).map((m) => (
              <div key={m.id} className={`flex ${m.fromAdmin ? 'justify-start' : 'justify-end'}`}>
                <div className={`max-w-[80%] rounded-2xl p-3.5 text-sm border ${m.fromAdmin ? 'bg-emerald-50 border-emerald-100' : 'bg-white border-gray-100'}`}>
                  <p className="text-[10px] font-bold text-gray-500 mb-1">{m.fromAdmin ? '🛡️ Quản trị viên' : m.senderName} · {new Date(m.createdAt).toLocaleString('vi-VN')}</p>
                  {m.content && <p className="whitespace-pre-wrap text-gray-800">{m.content}</p>}
                  {m.attachmentUrl && (
                    <a href={m.attachmentUrl} target="_blank" rel="noreferrer" className="mt-1 inline-flex items-center gap-1 text-xs text-[#0037b0] underline"><FileText className="w-3.5 h-3.5" /> {m.attachmentName}</a>
                  )}
                </div>
              </div>
            ))}
          </div>

          {t.status !== 'Closed' ? (
            <form className="bg-white border border-gray-100 rounded-2xl p-4 space-y-2" onSubmit={(e) => { e.preventDefault(); send.mutate(); }}>
              <textarea className={`${inputCls} min-h-20`} placeholder="Bổ sung thông tin / phản hồi…" value={reply} onChange={(e) => setReply(e.target.value)} maxLength={4000} />
              <div className="flex flex-wrap gap-2 justify-between items-center">
                <label className="flex items-center gap-1.5 text-xs text-gray-600 cursor-pointer">
                  <Paperclip className="w-4 h-4" /> {file ? file.name : 'Đính kèm'}
                  <input type="file" className="hidden" accept="image/png,image/jpeg,image/webp,application/pdf" onChange={(e) => setFile(e.target.files?.[0] ?? null)} />
                </label>
                <div className="flex gap-2">
                  <button type="button" className={btnGhost} onClick={() => close.mutate()} disabled={close.isPending}>Đóng yêu cầu</button>
                  <button type="submit" className={btnPrimary} disabled={send.isPending || (!reply.trim() && !file)}><Send className="w-4 h-4" /> Gửi</button>
                </div>
              </div>
              <ErrorText error={send.error ?? close.error} />
            </form>
          ) : (
            <p className="text-xs text-gray-500 text-center">Yêu cầu đã đóng. Nếu vẫn còn vấn đề, hãy tạo yêu cầu mới.</p>
          )}
        </>
      )}
    </div>
  );
}
