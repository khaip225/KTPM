import React from 'react';
import { useQuery } from '@tanstack/react-query';
import { BadgeCheck, BookOpen, CalendarClock, Clock, Lightbulb, Star, Users, Wallet } from 'lucide-react';
import { dashboardApi, type Insight } from '../../api/phase3';
import { formatVnd } from '../../lib/format';
import { ErrorText, Loading } from '../../components/ui';
import { Stat } from '../shared/TuitionPage';

const severityCls: Record<Insight['severity'], string> = {
  info: 'border-blue-100 bg-blue-50/60',
  success: 'border-emerald-100 bg-emerald-50/60',
  warning: 'border-amber-100 bg-amber-50/60',
  danger: 'border-red-100 bg-red-50/60',
};

/** Biểu đồ cột đơn giản (CSS) — không cần thư viện chart. */
export function Bars({ data, format = (v: number) => String(v), color = 'bg-[#0037b0]' }: { data: [string, number][]; format?: (v: number) => string; color?: string }) {
  const max = Math.max(1, ...data.map(([, v]) => v));
  if (data.length === 0) return <p className="text-xs text-gray-400 py-6 text-center">Chưa có dữ liệu</p>;
  return (
    <div className="flex items-end gap-2 h-40 pt-4">
      {data.map(([label, v]) => (
        <div key={label} className="flex-1 flex flex-col items-center gap-1 min-w-0">
          <span className="text-[9px] font-bold text-gray-500 truncate">{format(v)}</span>
          <div className={`w-full max-w-10 rounded-t-lg ${color}`} style={{ height: `${Math.max(4, (v / max) * 110)}px` }} title={`${label}: ${format(v)}`} />
          <span className="text-[9px] text-gray-400 truncate">{label}</span>
        </div>
      ))}
    </div>
  );
}

/** Dashboard gia sư (FR-DASH-TUTOR): thu nhập, học viên, lịch dạy hôm nay, giờ dạy, gợi ý tối ưu. */
export default function TutorDashboardPage({ onOpen }: { onOpen: (view: string) => void }) {
  const query = useQuery({ queryKey: ['tutor', 'dashboard'], queryFn: dashboardApi.tutor });
  if (query.isLoading) return <Loading />;
  const d = query.data;
  if (!d) return <ErrorText error={query.error} />;

  const income = Object.entries(d.income.incomeByMonth).sort(([a], [b]) => a.localeCompare(b)).slice(-6)
    .map(([k, v]) => [k.slice(5) + '/' + k.slice(2, 4), v] as [string, number]);
  const hours = Object.entries(d.teaching.teachingHoursByMonth).sort(([a], [b]) => a.localeCompare(b)).slice(-6)
    .map(([k, v]) => [k.slice(5) + '/' + k.slice(2, 4), v] as [string, number]);
  const byHour = Object.entries(d.teaching.sessionsByHourOfDay).sort(([a], [b]) => Number(a) - Number(b))
    .map(([k, v]) => [`${k}h`, v] as [string, number]);

  return (
    <div className="space-y-6 text-left" id="tutor-dashboard">
      <div className="flex flex-wrap justify-between gap-3 items-end">
        <div>
          <h2 className="font-display font-black text-xl text-gray-900">Tổng quan giảng dạy</h2>
          <p className="text-xs text-gray-500 mt-1">Số liệu cập nhật theo lớp học, lịch dạy và học phí của bạn.</p>
        </div>
        {!d.isKycVerified && (
          <button onClick={() => onOpen('profile')} className="text-xs font-bold text-red-700 bg-red-50 border border-red-200 px-3 py-2 rounded-xl">
            ⚠ Chưa xác thực KYC — hoàn tất để nhận lớp
          </button>
        )}
      </div>

      <div className="grid grid-cols-2 lg:grid-cols-4 gap-4">
        <Stat icon={<Wallet className="w-5 h-5" />} label="Thu nhập tháng này" value={formatVnd(d.income.incomeThisMonth)} tone="emerald" />
        <Stat icon={<Users className="w-5 h-5" />} label="Học viên đang dạy" value={String(d.teaching.activeStudents)} tone="blue" />
        <Stat icon={<BookOpen className="w-5 h-5" />} label="Lớp đang hoạt động" value={`${d.teaching.activeClasses}/${d.teaching.totalClasses}`} tone="violet" />
        <Stat icon={<Star className="w-5 h-5" />} label="Đánh giá" value={`${d.ratingAvg.toFixed(1)}★ (${d.totalReviews})`} tone="amber" />
      </div>

      <div className="grid lg:grid-cols-3 gap-4">
        <div className="bg-white rounded-2xl border border-gray-100 p-5 lg:col-span-1">
          <h3 className="font-display font-bold text-sm text-gray-900 flex items-center gap-2"><CalendarClock className="w-4 h-4 text-[#0037b0]" /> Lịch dạy hôm nay</h3>
          {d.todaySessions.length === 0 ? (
            <p className="text-xs text-gray-400 mt-4">Hôm nay bạn không có buổi dạy.</p>
          ) : (
            <ul className="mt-3 space-y-2">
              {d.todaySessions.map((s, i) => (
                <li key={i} className="text-xs bg-gray-50 rounded-xl p-2.5 flex items-center gap-2 cursor-pointer hover:bg-blue-50" onClick={() => onOpen('classes')} data-testid="today-session">
                  <Clock className="w-3.5 h-3.5 text-gray-400" /> {s.name}
                </li>
              ))}
            </ul>
          )}
          <div className="mt-4 grid grid-cols-2 gap-2 text-center text-[11px]">
            <div className="bg-emerald-50 rounded-xl p-2"><p className="font-black text-emerald-700 text-base">{d.teaching.completedSessions}</p>buổi đã dạy</div>
            <div className="bg-red-50 rounded-xl p-2"><p className="font-black text-red-700 text-base">{d.teaching.cancelledSessions}</p>buổi đã huỷ</div>
          </div>
        </div>

        <div className="bg-white rounded-2xl border border-gray-100 p-5 lg:col-span-2">
          <h3 className="font-display font-bold text-sm text-gray-900">Thu nhập 6 tháng gần nhất</h3>
          <Bars data={income} format={(v) => `${Math.round(v / 1000)}k`} color="bg-emerald-500" />
          <div className="flex flex-wrap gap-4 text-[11px] text-gray-500 border-t border-gray-50 pt-3 mt-2">
            <span>Học phí chưa thu: <b className="text-amber-700">{formatVnd(d.income.unpaidTuition)}</b></span>
            <span>Hoa hồng cần nộp: <b className="text-red-700">{formatVnd(d.income.commissionDue)}</b></span>
            <button className="text-[#0037b0] font-bold ml-auto" onClick={() => onOpen('tuition')}>Quản lý học phí →</button>
          </div>
        </div>
      </div>

      <div className="grid lg:grid-cols-2 gap-4">
        <div className="bg-white rounded-2xl border border-gray-100 p-5">
          <h3 className="font-display font-bold text-sm text-gray-900">Giờ dạy theo tháng</h3>
          <Bars data={hours} format={(v) => `${v}h`} color="bg-violet-500" />
        </div>
        <div className="bg-white rounded-2xl border border-gray-100 p-5">
          <h3 className="font-display font-bold text-sm text-gray-900">Khung giờ dạy (số buổi)</h3>
          <Bars data={byHour} color="bg-sky-500" />
        </div>
      </div>

      <div className="bg-white rounded-2xl border border-gray-100 p-5 space-y-3">
        <h3 className="font-display font-bold text-sm text-gray-900 flex items-center gap-2"><Lightbulb className="w-4 h-4 text-amber-500" /> Gợi ý tối ưu cho bạn</h3>
        {d.suggestions.length === 0 && <p className="text-xs text-gray-400">Chưa có gợi ý.</p>}
        <div className="grid md:grid-cols-2 gap-3">
          {d.suggestions.map((s, i) => (
            <div key={i} className={`rounded-xl border p-3 ${severityCls[s.severity]}`} data-testid="tutor-suggestion">
              <p className="text-[10px] font-bold uppercase text-gray-500">{s.category}</p>
              <p className="text-sm font-bold text-gray-900 flex items-center gap-1">{s.severity === 'success' && <BadgeCheck className="w-4 h-4 text-emerald-600" />}{s.title}</p>
              <p className="text-xs text-gray-600 mt-0.5">{s.detail}</p>
            </div>
          ))}
        </div>
      </div>
    </div>
  );
}
