import React, { useEffect, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CalendarDays, CalendarPlus, CheckCircle2, GraduationCap, MapPin, Megaphone, MessageSquare, RotateCcw, Sparkles, Star, XCircle } from 'lucide-react';
import { notificationsApi } from '../../api/phase3';
import { classesApi } from '../../api/services';
import type { ClassDetailDto, ClassSummaryDto, SessionDto } from '../../api/types';
import { useAuth } from '../../auth/AuthContext';
import { classStatusLabel, formatTimeRange, localInputToIso, teachingModeLabel } from '../../lib/adapters';
import { avatarOf, formatDate, formatVnd } from '../../lib/format';
import { Badge, btnDanger, btnGhost, btnPrimary, Empty, ErrorText, inputCls, Loading } from '../../components/ui';

const WEEKDAYS = [
  { value: 1, label: 'T2' }, { value: 2, label: 'T3' }, { value: 3, label: 'T4' }, { value: 4, label: 'T5' },
  { value: 5, label: 'T6' }, { value: 6, label: 'T7' }, { value: 0, label: 'CN' },
];

/** UC06 + FR-TRIAL + FR-SCHEDULE: lớp học & lịch học cho cả gia sư và học viên. */
export interface ClassActions {
  onChat?: (userId: number) => void;
  onReview?: () => void;
}

export default function MyClassesPage({ onChat, onReview }: ClassActions = {}) {
  const { profile } = useAuth();
  const isTutor = profile?.role === 'TUTOR';
  const [tab, setTab] = useState<'classes' | 'schedule'>('classes');
  const [selectedId, setSelectedId] = useState<number | null>(null);
  const classesQuery = useQuery({ queryKey: ['classes', 'mine'], queryFn: classesApi.mine });

  useEffect(() => {
    if (selectedId == null && classesQuery.data && classesQuery.data.length > 0) setSelectedId(classesQuery.data[0].id);
  }, [classesQuery.data, selectedId]);

  return (
    <div className="space-y-6 animate-in fade-in duration-200 text-left">
      <div className="flex flex-col sm:flex-row justify-between gap-4 border-b border-gray-100 pb-5">
        <div>
          <h2 className="font-display font-black text-xl text-gray-900 tracking-tight">Lớp học của tôi</h2>
          <p className="text-xs text-gray-500 mt-1">
            {isTutor ? 'Xếp lịch dạy, dời lịch, tạo buổi học bù cho các lớp của bạn.' : 'Theo dõi lớp học thử, xác nhận học chính thức và xem lịch học.'}
          </p>
        </div>
        <div className="flex bg-gray-100 rounded-xl p-1 self-start" role="tablist">
          {(['classes', 'schedule'] as const).map((t) => (
            <button
              key={t}
              role="tab"
              aria-selected={tab === t}
              onClick={() => setTab(t)}
              className={`px-4 py-1.5 rounded-lg text-xs font-bold ${tab === t ? 'bg-white shadow text-[#0037b0]' : 'text-gray-500'}`}
            >
              {t === 'classes' ? 'Danh sách lớp' : 'Lịch học'}
            </button>
          ))}
        </div>
      </div>

      {tab === 'schedule' ? (
        <ScheduleList />
      ) : classesQuery.isLoading ? (
        <Loading />
      ) : classesQuery.error ? (
        <ErrorText error={classesQuery.error} />
      ) : classesQuery.data!.length === 0 ? (
        <Empty
          title="Chưa có lớp học nào"
          hint={isTutor ? 'Ứng tuyển vào bài đăng hoặc chấp nhận yêu cầu đặt lịch để bắt đầu dạy.' : 'Đăng bài tìm gia sư hoặc đặt lịch trực tiếp với một gia sư.'}
        />
      ) : (
        <div className="grid gap-6 lg:grid-cols-[minmax(0,1fr)_minmax(0,1.6fr)]">
          <div className="space-y-3">
            {classesQuery.data!.map((c) => (
              <ClassCard key={c.id} c={c} isTutor={isTutor} selected={c.id === selectedId} onSelect={() => setSelectedId(c.id)} />
            ))}
          </div>
          {selectedId != null && <ClassDetail classId={selectedId} isTutor={isTutor} onChat={onChat} onReview={onReview} />}
        </div>
      )}
    </div>
  );
}

function ClassCard({ c, isTutor, selected, onSelect }: { c: ClassSummaryDto; isTutor: boolean; selected: boolean; onSelect: () => void }) {
  const counterpart = isTutor ? c.student : c.tutor;
  return (
    <button
      onClick={onSelect}
      data-class-id={c.id}
      className={`w-full text-left bg-white border rounded-2xl p-4 flex gap-3 transition ${selected ? 'border-[#0037b0] ring-2 ring-blue-100' : 'border-gray-100 hover:border-gray-200'}`}
    >
      <img src={avatarOf(counterpart.fullName, counterpart.avatarUrl)} alt="" className="w-11 h-11 rounded-full object-cover" />
      <div className="flex-1 min-w-0 space-y-1">
        <div className="flex items-center justify-between gap-2">
          <p className="font-bold text-sm text-gray-900 truncate">{c.subjectName}</p>
          <Badge {...classStatusLabel[c.status]} />
        </div>
        <p className="text-[11px] text-gray-500 truncate">{isTutor ? 'Học viên' : 'Gia sư'}: {counterpart.fullName}</p>
        <p className="text-[11px] text-gray-500">
          {c.nextSession ? `Buổi tới: ${formatTimeRange(c.nextSession.startTime, c.nextSession.endTime)}` : 'Chưa có lịch sắp tới'}
        </p>
      </div>
    </button>
  );
}

function ClassDetail({ classId, isTutor, onChat, onReview }: { classId: number; isTutor: boolean } & ClassActions) {
  const queryClient = useQueryClient();
  const detailQuery = useQuery({ queryKey: ['classes', classId], queryFn: () => classesApi.detail(classId) });
  const [error, setError] = useState<unknown>(null);

  const apply = useMutation({
    mutationFn: (action: () => Promise<ClassDetailDto>) => action(),
    onSuccess: (data) => {
      setError(null);
      queryClient.setQueryData(['classes', classId], data);
      void queryClient.invalidateQueries({ queryKey: ['classes', 'mine'] });
      void queryClient.invalidateQueries({ queryKey: ['schedule'] });
    },
    onError: setError,
  });

  if (detailQuery.isLoading) return <Loading />;
  if (detailQuery.error) return <ErrorText error={detailQuery.error} />;
  const { class: c, sessions, scheduleNote } = detailQuery.data!;
  const canSchedule = ['Pending', 'Trial', 'Active'].includes(c.status);
  const counterpart = isTutor ? c.student : c.tutor;

  const askReason = (title: string) => {
    const reason = prompt(title);
    return reason && reason.trim() ? reason.trim() : null;
  };

  return (
    <section className="bg-white border border-gray-100 rounded-2xl p-6 shadow-sm space-y-6" aria-label="Chi tiết lớp học">
      <div className="flex flex-col sm:flex-row sm:items-start justify-between gap-4">
        <div className="space-y-1">
          <p className="text-[11px] font-bold text-gray-400 uppercase tracking-wider">Lớp #{c.id} · {c.sourceType === 'Post' ? 'từ bài đăng' : 'đặt lịch trực tiếp'}</p>
          <h3 className="font-display font-black text-lg text-gray-900 flex items-center gap-2">
            <GraduationCap className="w-5 h-5 text-[#0037b0]" /> {c.subjectName}
          </h3>
          <p className="text-xs text-gray-500">
            {isTutor ? 'Học viên' : 'Gia sư'}: <strong>{counterpart.fullName}</strong> · {formatVnd(c.tuitionFee)}/buổi · {teachingModeLabel[c.teachingMode] ?? c.teachingMode}
          </p>
          {c.address && <p className="text-xs text-gray-500 flex items-center gap-1"><MapPin className="w-3.5 h-3.5" /> {c.address}</p>}
          {scheduleNote && <p className="text-xs text-gray-500">Lịch mong muốn: {scheduleNote}</p>}
          <p className="text-[11px] text-gray-400">Bắt đầu {formatDate(c.startDate)} · {c.completedSessions}/{c.totalSessions} buổi đã dạy</p>
        </div>
        <Badge {...classStatusLabel[c.status]} />
      </div>

      {c.status === 'Trial' && (
        <div className="p-4 rounded-xl bg-violet-50 border border-violet-100 text-sm text-violet-900 space-y-3">
          <p className="flex gap-2"><Sparkles className="w-4 h-4 shrink-0 mt-0.5" />
            Lớp đang <strong>học thử</strong> (tối đa {c.trialSessions} buổi).
            {isTutor ? ' Sau buổi học thử, học viên sẽ quyết định học chính thức.' : ' Sau buổi học thử, hãy xác nhận học chính thức hoặc dừng lại.'}
          </p>
        </div>
      )}
      {c.status === 'Pending' && !isTutor && (
        <p className="p-3 rounded-xl bg-amber-50 border border-amber-100 text-xs text-amber-900">Gia sư đã nhận lớp. Hãy xác nhận để bắt đầu học chính thức.</p>
      )}
      {c.cancelReason && <p className="text-xs text-red-700">Lý do huỷ: {c.cancelReason}</p>}

      <div className="flex flex-wrap gap-2">
        {onChat && (
          <button className={btnGhost} onClick={() => onChat(counterpart.id)} data-testid="btn-class-chat">
            <MessageSquare className="w-4 h-4" /> Nhắn tin
          </button>
        )}
        {isTutor && canSchedule && (
          <button
            className={btnGhost}
            data-testid="btn-class-notice"
            onClick={() => {
              const content = prompt('Nội dung thông báo gửi học viên của lớp (VD: nghỉ học, đổi phòng, tài liệu…):');
              if (content && content.trim())
                notificationsApi.sendClassNotice(c.id, `Thông báo lớp ${c.subjectName}`, content.trim())
                  .then(() => alert('Đã gửi thông báo cho học viên.'))
                  .catch((e: Error) => alert(e.message));
            }}
          >
            <Megaphone className="w-4 h-4" /> Gửi thông báo lớp
          </button>
        )}
        {!isTutor && onReview && (c.status === 'Active' || c.status === 'Completed') && (
          <button className={btnGhost} onClick={onReview}>
            <Star className="w-4 h-4" /> Đánh giá gia sư
          </button>
        )}
        {!isTutor && (c.status === 'Trial' || c.status === 'Pending') && (
          <button
            className={btnPrimary}
            disabled={apply.isPending}
            onClick={() => confirm('Xác nhận học chính thức với gia sư này?') && apply.mutate(() => classesApi.confirm(c.id))}
          >
            <CheckCircle2 className="w-4 h-4" /> Xác nhận học chính thức
          </button>
        )}
        {!isTutor && c.status === 'Trial' && (
          <button
            className={btnGhost}
            disabled={apply.isPending}
            onClick={() => {
              const reason = askReason('Vì sao bạn không tiếp tục sau học thử? (để gia sư cải thiện)');
              if (reason) apply.mutate(() => classesApi.declineTrial(c.id, reason));
            }}
          >
            Không tiếp tục sau học thử
          </button>
        )}
        {isTutor && c.status === 'Active' && (
          <button
            className={btnGhost}
            disabled={apply.isPending}
            onClick={() => confirm('Kết thúc lớp học?') && apply.mutate(() => classesApi.complete(c.id))}
          >
            Kết thúc lớp
          </button>
        )}
        {canSchedule && (
          <button
            className={btnDanger}
            disabled={apply.isPending}
            onClick={() => {
              const reason = askReason('Nhập lý do huỷ lớp:');
              if (reason) apply.mutate(() => classesApi.cancel(c.id, reason));
            }}
          >
            <XCircle className="w-4 h-4" /> Huỷ lớp
          </button>
        )}
      </div>
      <ErrorText error={error} />

      {isTutor && canSchedule && <AddSessionsForm onSubmit={(body) => apply.mutate(() => classesApi.addSessions(c.id, body))} busy={apply.isPending} />}

      <div className="space-y-2">
        <h4 className="text-sm font-bold text-gray-800 flex items-center gap-1.5"><CalendarDays className="w-4 h-4" /> Buổi học ({sessions.length})</h4>
        {sessions.length === 0 && <p className="text-xs text-gray-400">{isTutor ? 'Chưa có buổi học — dùng form phía trên để xếp lịch.' : 'Gia sư chưa xếp lịch.'}</p>}
        <ul className="divide-y divide-gray-50 border border-gray-100 rounded-xl">
          {sessions.map((s) => (
            <SessionRow
              key={s.id}
              s={s}
              isTutor={isTutor}
              hasMakeup={sessions.some((x) => x.makeupOfSessionId === s.id && x.status !== 'Cancelled')}
              busy={apply.isPending}
              onCancel={() => {
                const reason = askReason('Lý do nghỉ buổi học này:');
                if (reason) apply.mutate(() => classesApi.cancelSession(c.id, s.id, reason));
              }}
              onComplete={() => apply.mutate(() => classesApi.completeSession(c.id, s.id))}
              onMakeup={(slot) => apply.mutate(() => classesApi.makeup(c.id, s.id, slot))}
              onReschedule={(slot) => apply.mutate(() => classesApi.reschedule(c.id, s.id, slot))}
            />
          ))}
        </ul>
      </div>
    </section>
  );
}

function SessionRow({ s, isTutor, hasMakeup, busy, onCancel, onComplete, onMakeup, onReschedule }: {
  s: SessionDto; isTutor: boolean; hasMakeup: boolean; busy: boolean;
  onCancel: () => void; onComplete: () => void;
  onMakeup: (slot: { start: string; end: string }) => void; onReschedule: (slot: { start: string; end: string }) => void;
}) {
  const [picker, setPicker] = useState<'makeup' | 'reschedule' | null>(null);
  const started = new Date(s.startTime) <= new Date();
  const statusText = s.status === 'Completed' ? 'Đã dạy' : s.status === 'Cancelled' ? 'Đã nghỉ' : started ? 'Đang/đã diễn ra' : 'Sắp tới';
  const statusCls = s.status === 'Completed' ? 'text-emerald-700' : s.status === 'Cancelled' ? 'text-red-600' : 'text-[#0037b0]';

  return (
    <li className="p-3 space-y-2" data-session-id={s.id}>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div className="text-xs">
          <p className="font-bold text-gray-800">{formatTimeRange(s.startTime, s.endTime)} {s.isMakeup && <span className="text-violet-700">· Học bù</span>}</p>
          <p className={`${statusCls} font-semibold`}>{statusText}{s.cancelReason ? ` — ${s.cancelReason}` : ''}{s.note ? ` · ${s.note}` : ''}</p>
        </div>
        <div className="flex gap-2">
          {s.status === 'Upcoming' && !started && (
            <button className="text-[11px] font-bold text-red-600 hover:underline" disabled={busy} onClick={onCancel}>Báo nghỉ</button>
          )}
          {isTutor && s.status === 'Upcoming' && !started && (
            <button className="text-[11px] font-bold text-gray-600 hover:underline" disabled={busy} onClick={() => setPicker('reschedule')}>Dời lịch</button>
          )}
          {isTutor && s.status === 'Upcoming' && started && (
            <button className="text-[11px] font-bold text-emerald-700 hover:underline" disabled={busy} onClick={onComplete}>Đánh dấu đã dạy</button>
          )}
          {isTutor && s.status === 'Cancelled' && !hasMakeup && (
            <button className="text-[11px] font-bold text-violet-700 hover:underline inline-flex items-center gap-1" disabled={busy} onClick={() => setPicker('makeup')}>
              <RotateCcw className="w-3 h-3" /> Tạo buổi bù
            </button>
          )}
        </div>
      </div>
      {picker && (
        <SlotPicker
          label={picker === 'makeup' ? 'Giờ học bù' : 'Giờ mới'}
          onCancel={() => setPicker(null)}
          onSubmit={(slot) => {
            (picker === 'makeup' ? onMakeup : onReschedule)(slot);
            setPicker(null);
          }}
        />
      )}
    </li>
  );
}

function SlotPicker({ label, onSubmit, onCancel }: { label: string; onSubmit: (slot: { start: string; end: string }) => void; onCancel?: () => void }) {
  const [start, setStart] = useState('');
  const [minutes, setMinutes] = useState(90);
  return (
    <div className="flex flex-wrap items-end gap-2">
      <label className="text-[11px] font-semibold text-gray-500 space-y-1">
        <span className="block">{label}</span>
        <input type="datetime-local" className={inputCls} value={start} onChange={(e) => setStart(e.target.value)} />
      </label>
      <label className="text-[11px] font-semibold text-gray-500 space-y-1">
        <span className="block">Thời lượng (phút)</span>
        <input type="number" min={30} max={240} step={15} className={`${inputCls} w-28`} value={minutes} onChange={(e) => setMinutes(Number(e.target.value))} />
      </label>
      <button
        className={btnPrimary}
        disabled={!start}
        onClick={() => {
          const startIso = localInputToIso(start);
          onSubmit({ start: startIso, end: new Date(new Date(startIso).getTime() + minutes * 60_000).toISOString() });
        }}
      >
        Lưu
      </button>
      {onCancel && <button className={btnGhost} onClick={onCancel}>Huỷ</button>}
    </div>
  );
}

/** FR-SCHEDULE-01: gia sư thêm 1 buổi hoặc lịch lặp hằng tuần (backend dùng ScheduleFactory sinh các buổi). */
function AddSessionsForm({ onSubmit, busy }: {
  onSubmit: (body: Parameters<typeof classesApi.addSessions>[1]) => void; busy: boolean;
}) {
  const [mode, setMode] = useState<'single' | 'weekly'>('single');
  const [days, setDays] = useState<number[]>([2, 4]);
  const [startDate, setStartDate] = useState(new Date(Date.now() + 86_400_000).toISOString().slice(0, 10));
  const [startTime, setStartTime] = useState('19:00');
  const [duration, setDuration] = useState(90);
  const [weeks, setWeeks] = useState(4);

  return (
    <div className="p-4 rounded-xl border border-blue-100 bg-blue-50/40 space-y-3">
      <div className="flex items-center justify-between gap-2">
        <h4 className="text-sm font-bold text-gray-800 flex items-center gap-1.5"><CalendarPlus className="w-4 h-4" /> Xếp lịch học</h4>
        <div className="flex bg-white rounded-lg p-0.5 border border-gray-100 text-[11px] font-bold">
          <button className={`px-3 py-1 rounded-md ${mode === 'single' ? 'bg-[#0037b0] text-white' : 'text-gray-500'}`} onClick={() => setMode('single')}>Một buổi</button>
          <button className={`px-3 py-1 rounded-md ${mode === 'weekly' ? 'bg-[#0037b0] text-white' : 'text-gray-500'}`} onClick={() => setMode('weekly')}>Lặp hằng tuần</button>
        </div>
      </div>

      {mode === 'single' ? (
        <SlotPicker label="Thời gian bắt đầu" onSubmit={(slot) => onSubmit({ slots: [slot] })} />
      ) : (
        <div className="space-y-3">
          <div className="flex flex-wrap gap-1.5" role="group" aria-label="Ngày trong tuần">
            {WEEKDAYS.map((d) => {
              const active = days.includes(d.value);
              return (
                <button
                  key={d.value}
                  aria-pressed={active}
                  onClick={() => setDays((xs) => (active ? xs.filter((x) => x !== d.value) : [...xs, d.value]))}
                  className={`w-10 py-1.5 rounded-lg text-xs font-bold border ${active ? 'bg-[#0037b0] text-white border-[#0037b0]' : 'bg-white text-gray-600 border-gray-200'}`}
                >
                  {d.label}
                </button>
              );
            })}
          </div>
          <div className="grid grid-cols-2 sm:grid-cols-4 gap-2">
            <label className="text-[11px] font-semibold text-gray-500 space-y-1"><span className="block">Từ ngày</span>
              <input type="date" className={inputCls} value={startDate} onChange={(e) => setStartDate(e.target.value)} /></label>
            <label className="text-[11px] font-semibold text-gray-500 space-y-1"><span className="block">Giờ bắt đầu</span>
              <input type="time" className={inputCls} value={startTime} onChange={(e) => setStartTime(e.target.value)} /></label>
            <label className="text-[11px] font-semibold text-gray-500 space-y-1"><span className="block">Thời lượng (phút)</span>
              <input type="number" min={30} max={240} step={15} className={inputCls} value={duration} onChange={(e) => setDuration(Number(e.target.value))} /></label>
            <label className="text-[11px] font-semibold text-gray-500 space-y-1"><span className="block">Số tuần</span>
              <input type="number" min={1} max={26} className={inputCls} value={weeks} onChange={(e) => setWeeks(Number(e.target.value))} /></label>
          </div>
          <button
            className={btnPrimary}
            disabled={busy || days.length === 0}
            onClick={() => onSubmit({
              weekly: {
                startDate, days, startTime, durationMinutes: duration, weeks,
                // getTimezoneOffset trả về phút lệch UTC theo chiều ngược (VN = -420)
                timeZoneOffsetMinutes: -new Date().getTimezoneOffset(),
              },
            })}
          >
            Tạo {days.length * weeks} buổi học
          </button>
        </div>
      )}
    </div>
  );
}

/** FR-SCHEDULE-04: lịch học tổng hợp 6 tuần, đồng bộ cho cả gia sư và học viên. */
function ScheduleList() {
  const scheduleQuery = useQuery({ queryKey: ['schedule'], queryFn: () => classesApi.schedule() });
  if (scheduleQuery.isLoading) return <Loading />;
  if (scheduleQuery.error) return <ErrorText error={scheduleQuery.error} />;

  const items = scheduleQuery.data!;
  if (items.length === 0) return <Empty title="Chưa có buổi học nào trong 6 tuần tới" />;

  const groups = new Map<string, typeof items>();
  for (const item of items) {
    const key = new Date(item.startTime).toLocaleDateString('vi-VN', { weekday: 'long', day: '2-digit', month: '2-digit', year: 'numeric' });
    groups.set(key, [...(groups.get(key) ?? []), item]);
  }

  return (
    <div className="space-y-4">
      {[...groups.entries()].map(([day, list]) => (
        <div key={day} className="bg-white border border-gray-100 rounded-2xl p-4">
          <p className="text-xs font-bold text-gray-500 uppercase tracking-wider mb-2">{day}</p>
          <ul className="space-y-2">
            {list.map((s) => (
              <li key={s.sessionId} className={`flex items-center gap-3 text-sm ${s.status === 'Cancelled' ? 'opacity-50 line-through' : ''}`}>
                <span className="font-mono text-xs text-[#0037b0] w-24 shrink-0">
                  {new Date(s.startTime).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' })}–
                  {new Date(s.endTime).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' })}
                </span>
                <span className="font-bold text-gray-800">{s.subjectName}</span>
                <span className="text-xs text-gray-500">với {s.counterpart.fullName}</span>
                {s.isMakeup && <span className="text-[10px] font-bold text-violet-700">HỌC BÙ</span>}
              </li>
            ))}
          </ul>
        </div>
      ))}
    </div>
  );
}
