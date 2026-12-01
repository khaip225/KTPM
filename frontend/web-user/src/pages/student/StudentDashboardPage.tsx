import React, { useMemo } from 'react';
import { useQuery } from '@tanstack/react-query';
import { ArrowRight, BookOpen, CalendarClock, CircleDollarSign, Clock, FileText, GraduationCap, LifeBuoy, MapPin, Send, Video } from 'lucide-react';
import { billingApi } from '../../api/phase3';
import { classesApi, classRequestsApi } from '../../api/services';
import { useAuth } from '../../auth/AuthContext';
import { classStatusLabel, formatTimeRange, teachingModeLabel } from '../../lib/adapters';
import { avatarOf, formatDate, formatVnd } from '../../lib/format';
import { Badge, ErrorText, Loading } from '../../components/ui';
import { Stat } from '../shared/TuitionPage';
import type { View } from '../../app/navigation';

const DAY = 24 * 60 * 60 * 1000;

function Card({ title, icon, action, children }: { title: string; icon: React.ReactNode; action?: React.ReactNode; children: React.ReactNode }) {
  return (
    <section className="bg-white rounded-2xl border border-gray-100 shadow-sm p-5 min-w-0">
      <div className="flex items-center justify-between gap-3 mb-4">
        <h3 className="font-display font-bold text-sm text-gray-900 flex items-center gap-2">{icon}{title}</h3>
        {action}
      </div>
      {children}
    </section>
  );
}

function LinkBtn({ onClick, children }: { onClick: () => void; children: React.ReactNode }) {
  return (
    <button type="button" onClick={onClick} className="text-xs font-bold text-[#0037b0] hover:underline inline-flex items-center gap-1 shrink-0">
      {children} <ArrowRight className="w-3.5 h-3.5" />
    </button>
  );
}

/** Trang Tổng quan của học viên: lịch học sắp tới, lớp đang học, học phí cần đóng, yêu cầu đang chờ (dữ liệu thật từ API). */
export default function StudentDashboardPage({ onOpen }: { onOpen: (view: View) => void }) {
  const { profile } = useAuth();
  // Mốc thời gian cố định trong suốt vòng đời trang để queryKey ổn định.
  const range = useMemo(() => {
    const from = new Date();
    return { from: from.toISOString(), to: new Date(from.getTime() + 14 * DAY).toISOString() };
  }, []);

  const classesQuery = useQuery({ queryKey: ['classes', 'mine'], queryFn: classesApi.mine });
  const scheduleQuery = useQuery({ queryKey: ['schedule', 'upcoming', range.from], queryFn: () => classesApi.schedule(range.from, range.to) });
  const billingQuery = useQuery({ queryKey: ['billing', 'mine'], queryFn: billingApi.mine });
  const requestsQuery = useQuery({ queryKey: ['class-requests', 'mine'], queryFn: classRequestsApi.mine });

  if (classesQuery.isLoading) return <Loading />;
  if (classesQuery.error) return <ErrorText error={classesQuery.error} />;

  const classes = classesQuery.data ?? [];
  const runningClasses = classes.filter((c) => c.status === 'Active' || c.status === 'Trial');
  const upcoming = (scheduleQuery.data ?? [])
    .filter((s) => s.status === 'Upcoming')
    .sort((a, b) => a.startTime.localeCompare(b.startTime));
  const duePayments = (billingQuery.data?.payments ?? []).filter((p) => p.status === 'Pending' || p.status === 'Overdue');
  const dueAmount = duePayments.reduce((sum, p) => sum + p.amount, 0);
  const pendingRequests = (requestsQuery.data ?? []).filter((r) => r.status === 'Pending');
  const firstName = (profile?.fullName ?? '').trim().split(/\s+/).pop() ?? '';

  return (
    <div className="space-y-6 text-left tm-page-in" id="student-dashboard">
      <div className="flex flex-col sm:flex-row sm:items-end justify-between gap-4">
        <div className="min-w-0">
          <h2 className="font-display font-black text-xl md:text-2xl text-gray-900">Xin chào, {firstName || 'bạn'} 👋</h2>
          <p className="text-sm text-gray-500 mt-1">Đây là tình hình học tập của bạn trong 14 ngày tới.</p>
        </div>
        <button type="button" onClick={() => onOpen('home')} className="self-start sm:self-auto h-10 px-4 rounded-xl border border-gray-200 bg-white hover:bg-gray-50 text-gray-700 text-xs font-bold inline-flex items-center gap-2 shrink-0">
          <GraduationCap className="w-4 h-4" /> Tìm gia sư phù hợp
        </button>
      </div>

      <div className="grid grid-cols-2 xl:grid-cols-4 gap-3 md:gap-4">
        <Stat icon={<BookOpen className="w-5 h-5" />} label="Lớp đang học" value={String(runningClasses.length)} tone="blue" />
        <Stat icon={<CalendarClock className="w-5 h-5" />} label="Buổi học sắp tới" value={String(upcoming.length)} tone="violet" />
        <Stat icon={<CircleDollarSign className="w-5 h-5" />} label="Học phí cần đóng" value={formatVnd(dueAmount)} tone={dueAmount > 0 ? 'amber' : 'emerald'} />
        <Stat icon={<Send className="w-5 h-5" />} label="Yêu cầu đang chờ" value={String(pendingRequests.length)} tone="emerald" />
      </div>

      <div className="grid lg:grid-cols-5 gap-4 md:gap-6">
        <div className="lg:col-span-3 min-w-0">
          <Card title="Lịch học sắp tới" icon={<CalendarClock className="w-4 h-4 text-[#0037b0]" />} action={<LinkBtn onClick={() => onOpen('classes')}>Xem lịch</LinkBtn>}>
            {scheduleQuery.isLoading ? <Loading /> : upcoming.length === 0 ? (
              <p className="text-sm text-gray-400 py-6 text-center">Chưa có buổi học nào trong 14 ngày tới.</p>
            ) : (
              <ul className="space-y-2.5" data-testid="upcoming-sessions">
                {upcoming.slice(0, 5).map((s) => (
                  <li key={s.sessionId}>
                    <button type="button" onClick={() => onOpen('classes')} className="w-full text-left flex items-center gap-3 p-3 rounded-xl bg-gray-50 hover:bg-blue-50 transition-colors">
                      <span className="w-10 h-10 rounded-xl bg-white border border-gray-100 flex items-center justify-center text-[#0037b0] shrink-0">
                        {s.teachingMode === 'Online' ? <Video className="w-4 h-4" /> : <MapPin className="w-4 h-4" />}
                      </span>
                      <span className="min-w-0 flex-1">
                        <span className="block text-sm font-bold text-gray-900 truncate">{s.subjectName} · {s.counterpart.fullName}</span>
                        <span className="block text-xs text-gray-500 mt-0.5 truncate">
                          <Clock className="w-3 h-3 inline -mt-0.5 mr-1" />{formatTimeRange(s.startTime, s.endTime)}
                          {s.isMakeup && <span className="ml-1.5 text-amber-700 font-semibold">(học bù)</span>}
                        </span>
                      </span>
                    </button>
                  </li>
                ))}
              </ul>
            )}
          </Card>
        </div>

        <div className="lg:col-span-2 min-w-0">
          <Card title="Học phí cần thanh toán" icon={<CircleDollarSign className="w-4 h-4 text-amber-600" />} action={<LinkBtn onClick={() => onOpen('tuition')}>Chi tiết</LinkBtn>}>
            {billingQuery.isLoading ? <Loading /> : duePayments.length === 0 ? (
              <p className="text-sm text-gray-400 py-6 text-center">Bạn không có khoản học phí nào cần đóng. 🎉</p>
            ) : (
              <ul className="space-y-2.5">
                {duePayments.slice(0, 4).map((p) => (
                  <li key={p.id} className="flex items-center justify-between gap-3 p-3 rounded-xl border border-gray-100">
                    <span className="min-w-0">
                      <span className="block text-sm font-bold text-gray-900 truncate">{p.subjectName} · {p.period}</span>
                      <span className={`block text-xs mt-0.5 ${p.status === 'Overdue' ? 'text-red-600 font-semibold' : 'text-gray-500'}`}>
                        {p.status === 'Overdue' ? 'Quá hạn' : 'Hạn'} {formatDate(p.dueDate)}
                      </span>
                    </span>
                    <span className="text-sm font-black text-gray-900 shrink-0">{formatVnd(p.amount)}</span>
                  </li>
                ))}
              </ul>
            )}
          </Card>
        </div>
      </div>

      <div className="grid lg:grid-cols-5 gap-4 md:gap-6">
        <div className="lg:col-span-3 min-w-0">
          <Card title="Lớp học của tôi" icon={<BookOpen className="w-4 h-4 text-[#0037b0]" />} action={<LinkBtn onClick={() => onOpen('classes')}>Tất cả lớp</LinkBtn>}>
            {classes.length === 0 ? (
              <div className="text-center py-6 space-y-3">
                <p className="text-sm text-gray-400">Bạn chưa có lớp học nào.</p>
                <button type="button" onClick={() => onOpen('home')} className="text-xs font-bold text-[#0037b0] hover:underline">Tìm gia sư phù hợp →</button>
              </div>
            ) : (
              <ul className="divide-y divide-gray-100">
                {classes.slice(0, 5).map((c) => {
                  const st = classStatusLabel[c.status];
                  return (
                    <li key={c.id}>
                      <button type="button" onClick={() => onOpen('classes')} className="w-full text-left flex items-center gap-3 py-3 hover:bg-gray-50 rounded-xl px-2 -mx-2 transition-colors">
                        <img src={avatarOf(c.tutor.fullName, c.tutor.avatarUrl)} alt="" className="w-10 h-10 rounded-full object-cover border border-gray-100 shrink-0" />
                        <span className="min-w-0 flex-1">
                          <span className="block text-sm font-bold text-gray-900 truncate">{c.subjectName}</span>
                          <span className="block text-xs text-gray-500 truncate">
                            {c.tutor.fullName} · {teachingModeLabel[c.teachingMode] ?? c.teachingMode} · {formatVnd(c.tuitionFee)}/buổi
                          </span>
                        </span>
                        {st && <Badge text={st.text} cls={st.cls} />}
                      </button>
                    </li>
                  );
                })}
              </ul>
            )}
          </Card>
        </div>

        <div className="lg:col-span-2 min-w-0">
          <Card title="Lối tắt" icon={<ArrowRight className="w-4 h-4 text-[#0037b0]" />}>
            <div className="grid grid-cols-2 gap-2.5">
              {([
                { view: 'posts', label: 'Yêu cầu & Đăng tin', icon: <FileText className="w-5 h-5" />, hint: `${pendingRequests.length} yêu cầu chờ` },
                { view: 'tuition', label: 'Học phí', icon: <CircleDollarSign className="w-5 h-5" />, hint: duePayments.length ? `${duePayments.length} khoản cần đóng` : 'Đã thanh toán đủ' },
                { view: 'ratings-explore', label: 'Đánh giá gia sư', icon: <GraduationCap className="w-5 h-5" />, hint: 'Chia sẻ trải nghiệm' },
                { view: 'support', label: 'Hộp thư cứu cánh', icon: <LifeBuoy className="w-5 h-5" />, hint: 'Cần hỗ trợ?' },
              ] as { view: View; label: string; icon: React.ReactNode; hint: string }[]).map((q) => (
                <button
                  key={q.view}
                  type="button"
                  onClick={() => onOpen(q.view)}
                  className="text-left p-3.5 rounded-xl border border-gray-100 hover:border-blue-200 hover:bg-blue-50 transition-colors min-w-0"
                >
                  <span className="text-[#0037b0]">{q.icon}</span>
                  <span className="block text-xs font-bold text-gray-900 mt-2 truncate">{q.label}</span>
                  <span className="block text-[11px] text-gray-500 mt-0.5 truncate">{q.hint}</span>
                </button>
              ))}
            </div>
          </Card>
        </div>
      </div>
    </div>
  );
}
