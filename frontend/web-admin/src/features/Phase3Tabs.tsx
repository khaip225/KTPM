import React, { useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Bar, BarChart, CartesianGrid, Cell, Legend, Line, LineChart, Pie, PieChart, ResponsiveContainer, Tooltip, XAxis, YAxis,
} from 'recharts';
import {
  AlertTriangle, BadgeCheck, BarChart3, Bell, BookOpen, Bot, CheckCircle2, CircleDollarSign, EyeOff, FileText, Flag, GraduationCap,
  LifeBuoy, Lightbulb, MessageSquare, RefreshCw, Send, ShieldAlert, Star, Users, XCircle,
} from 'lucide-react';
import { ApiError } from '../api/http';
import {
  analyticsApi, billingAdminApi, moderationApi, notificationAdminApi, reviewsAdminApi, supportAdminApi,
  type Insight, type ModerationItemDto, type TicketDto,
} from '../api/phase3';
import { formatDateTime, formatVnd } from '../lib/format';

/** Các tab quản trị Phase 3–4 dùng dữ liệu thật (Analytics, Billing, Reviews, Moderation, Notification, Support). */

const showError = (err: unknown) => alert((err as ApiError).message ?? 'Có lỗi xảy ra');
const card = 'bg-white rounded-3xl border border-slate-100 shadow-sm p-6';
const btn = 'px-3 py-1.5 rounded-xl text-[11px] font-extrabold inline-flex items-center gap-1 disabled:opacity-50 cursor-pointer';
const COLORS = ['#2563eb', '#f97316', '#10b981', '#8b5cf6', '#ef4444', '#06b6d4', '#eab308', '#64748b'];

function Loading({ error }: { error?: unknown }) {
  return (
    <div className={`p-8 text-center font-bold text-xs bg-white rounded-3xl border ${error ? 'text-red-600 border-red-100' : 'text-slate-400 border-slate-100'}`}>
      {error ? (error as ApiError).message : 'Đang tải dữ liệu...'}
    </div>
  );
}

function Title({ icon, title, hint, right }: { icon: React.ReactNode; title: string; hint?: string; right?: React.ReactNode }) {
  return (
    <div className="flex flex-wrap justify-between items-end gap-3">
      <div>
        <h2 className="text-xl font-black text-slate-800 flex items-center gap-2">{icon} {title}</h2>
        {hint && <p className="text-xs text-slate-500 mt-1">{hint}</p>}
      </div>
      {right}
    </div>
  );
}

function Kpi({ icon, label, value, sub, tone = 'bg-blue-50 text-blue-700' }: { icon: React.ReactNode; label: string; value: string | number; sub?: string; tone?: string }) {
  return (
    <div className={`${card} !p-5 flex items-center gap-4`}>
      <div className={`w-11 h-11 rounded-2xl flex items-center justify-center ${tone}`}>{icon}</div>
      <div className="min-w-0">
        <p className="text-[10px] font-extrabold text-slate-400 uppercase tracking-wider">{label}</p>
        <p className="text-xl font-black text-slate-800 truncate">{value}</p>
        {sub && <p className="text-[10px] text-slate-400 font-semibold">{sub}</p>}
      </div>
    </div>
  );
}

const pill = (text: string, cls: string) => <span className={`px-2 py-0.5 rounded-full text-[10px] font-extrabold ${cls}`}>{text}</span>;

const sortedEntries = (o: Record<string, number>) => Object.entries(o).sort(([a], [b]) => a.localeCompare(b));
const hourEntries = (o: Record<string, number>) =>
  Array.from({ length: 24 }, (_, h) => ({ name: `${h}h`, value: o[String(h)] ?? 0 }));

const insightTone: Record<Insight['severity'], string> = {
  info: 'border-blue-100 bg-blue-50/60',
  success: 'border-emerald-100 bg-emerald-50/60',
  warning: 'border-amber-100 bg-amber-50/60',
  danger: 'border-rose-100 bg-rose-50/60',
};

export function InsightList({ insights }: { insights: Insight[] }) {
  if (insights.length === 0) return <p className="text-xs text-slate-400">Chưa có gợi ý — hệ thống cần thêm dữ liệu.</p>;
  return (
    <div className="grid md:grid-cols-2 gap-3">
      {insights.map((i, idx) => (
        <div key={idx} className={`rounded-2xl border p-4 ${insightTone[i.severity]}`} data-testid="insight">
          <p className="text-[10px] font-extrabold uppercase text-slate-500">{i.category}</p>
          <p className="text-sm font-black text-slate-800">{i.title}</p>
          <p className="text-xs text-slate-600 mt-1">{i.detail}</p>
        </div>
      ))}
    </div>
  );
}

// ======================================= DASHBOARD =======================================
export function DashboardTab({ onNavigateTab }: { onNavigateTab: (tab: string) => void }) {
  const q = useQuery({ queryKey: ['admin', 'analytics', 'dashboard'], queryFn: analyticsApi.dashboard });
  if (!q.data) return <Loading error={q.error} />;
  const d = q.data;
  const months = sortedEntries(d.classroom.classesCreatedByMonth).map(([name, value]) => ({ name, value }));
  const revenue = Array.from(new Set([...Object.keys(d.revenue.commissionPaidByMonth), ...Object.keys(d.revenue.tuitionPaidByMonth)]))
    .sort()
    .map((m) => ({ name: m, commission: d.revenue.commissionPaidByMonth[m] ?? 0, tuition: d.revenue.tuitionPaidByMonth[m] ?? 0 }));

  return (
    <div className="space-y-6" id="admin-dashboard">
      <Title icon={<BarChart3Icon />} title="Bảng điều khiển" hint="Số liệu tổng hợp thời gian thực từ các module (Analytics đọc qua contract, không truy cập DB module khác)."
        right={<button className={`${btn} bg-slate-100 text-slate-600`} onClick={() => void q.refetch()}><RefreshCw className="w-3.5 h-3.5" /> Làm mới</button>} />
      <div className="grid grid-cols-2 xl:grid-cols-4 gap-4">
        <Kpi icon={<Users className="w-5 h-5" />} label="Người dùng" value={d.users.totalUsers} sub={`${d.users.tutors} gia sư · ${d.users.students} học viên`} />
        <Kpi icon={<FileText className="w-5 h-5" />} label="Bài đăng mở" value={d.matching.openPosts} sub={`${d.matching.matchedPosts}/${d.matching.totalPosts} đã ghép`} tone="bg-orange-50 text-orange-700" />
        <Kpi icon={<GraduationCap className="w-5 h-5" />} label="Lớp đang học" value={d.classroom.byStatus.Active ?? 0} sub={`${d.classroom.totalClasses} lớp tổng`} tone="bg-emerald-50 text-emerald-700" />
        <Kpi icon={<CircleDollarSign className="w-5 h-5" />} label="Hoa hồng đã thu" value={formatVnd(d.revenue.totalCommissionPaid)} sub={`chờ ${formatVnd(d.revenue.totalCommissionPending)}`} tone="bg-violet-50 text-violet-700" />
      </div>
      <div className="grid grid-cols-2 xl:grid-cols-4 gap-4">
        <button onClick={() => onNavigateTab('kyc')} className="text-left"><Kpi icon={<BadgeCheck className="w-5 h-5" />} label="KYC chờ duyệt" value={d.users.pendingKyc} tone="bg-sky-50 text-sky-700" /></button>
        <button onClick={() => onNavigateTab('moderation')} className="text-left"><Kpi icon={<ShieldAlert className="w-5 h-5" />} label="Bài chờ duyệt" value={d.matching.pendingReviewPosts} tone="bg-rose-50 text-rose-700" /></button>
        <button onClick={() => onNavigateTab('reviews')} className="text-left"><Kpi icon={<Star className="w-5 h-5" />} label="Đánh giá TB" value={`${d.reviews.averageRating.toFixed(2)}★`} sub={`${d.reviews.openReports} báo cáo mở`} tone="bg-amber-50 text-amber-700" /></button>
        <button onClick={() => onNavigateTab('tickets')} className="text-left"><Kpi icon={<LifeBuoy className="w-5 h-5" />} label="Ticket đang mở" value={d.openTickets} tone="bg-slate-100 text-slate-700" /></button>
      </div>

      <div className="grid xl:grid-cols-2 gap-4">
        <div className={card}>
          <h3 className="font-black text-sm text-slate-800 mb-3">Bài đăng theo môn</h3>
          <ResponsiveContainer width="100%" height={240}>
            <BarChart data={d.postsBySubject}><CartesianGrid strokeDasharray="3 3" vertical={false} /><XAxis dataKey="name" fontSize={11} /><YAxis allowDecimals={false} fontSize={11} /><Tooltip />
              <Bar isAnimationActive={false} dataKey="value" name="Bài đăng" fill="#2563eb" radius={[8, 8, 0, 0]} /></BarChart>
          </ResponsiveContainer>
        </div>
        <div className={card}>
          <h3 className="font-black text-sm text-slate-800 mb-3">Doanh thu theo tháng</h3>
          <ResponsiveContainer width="100%" height={240}>
            <BarChart data={revenue}><CartesianGrid strokeDasharray="3 3" vertical={false} /><XAxis dataKey="name" fontSize={11} /><YAxis fontSize={11} tickFormatter={(v) => `${Math.round(v / 1000)}k`} />
              <Tooltip formatter={(v) => formatVnd(Number(v))} /><Legend />
              <Bar isAnimationActive={false} dataKey="tuition" name="Học phí (gia sư thu)" fill="#10b981" radius={[8, 8, 0, 0]} />
              <Bar isAnimationActive={false} dataKey="commission" name="Hoa hồng trung tâm" fill="#8b5cf6" radius={[8, 8, 0, 0]} /></BarChart>
          </ResponsiveContainer>
        </div>
        <div className={card}>
          <h3 className="font-black text-sm text-slate-800 mb-3">Lớp mới theo tháng</h3>
          <ResponsiveContainer width="100%" height={220}>
            <LineChart data={months}><CartesianGrid strokeDasharray="3 3" vertical={false} /><XAxis dataKey="name" fontSize={11} /><YAxis allowDecimals={false} fontSize={11} /><Tooltip />
              <Line isAnimationActive={false} type="monotone" dataKey="value" name="Lớp" stroke="#f97316" strokeWidth={3} /></LineChart>
          </ResponsiveContainer>
        </div>
        <div className={card}>
          <h3 className="font-black text-sm text-slate-800 mb-3">Trạng thái lớp học</h3>
          <ResponsiveContainer width="100%" height={220}>
            <PieChart>
              <Pie isAnimationActive={false} data={Object.entries(d.classroom.byStatus).map(([name, value]) => ({ name, value }))} dataKey="value" nameKey="name" outerRadius={80} label>
                {Object.keys(d.classroom.byStatus).map((k, i) => <Cell key={k} fill={COLORS[i % COLORS.length]} />)}
              </Pie>
              <Tooltip /><Legend />
            </PieChart>
          </ResponsiveContainer>
        </div>
      </div>

      <div className={card}>
        <h3 className="font-black text-sm text-slate-800 mb-3 flex items-center gap-2"><Lightbulb className="w-4 h-4 text-amber-500" /> Gợi ý vận hành</h3>
        <InsightList insights={d.insights} />
      </div>
    </div>
  );
}

function BarChart3Icon() {
  return <BarChart3 className="w-5 h-5 text-blue-600" />;
}

// ======================================= BÁO CÁO & THỐNG KÊ =======================================
export function ReportsTab() {
  const q = useQuery({ queryKey: ['admin', 'analytics', 'dashboard'], queryFn: analyticsApi.dashboard });
  if (!q.data) return <Loading error={q.error} />;
  const d = q.data;
  const users = sortedEntries(d.users.newUsersByMonth).map(([name, value]) => ({ name, value }));
  const districts = Object.entries(d.users.usersByDistrict).sort((a, b) => b[1] - a[1]);
  const maxDistrict = Math.max(1, ...districts.map(([, v]) => v));

  return (
    <div className="space-y-6" id="admin-reports">
      <Title icon={<BookOpen className="w-5 h-5 text-blue-600" />} title="Báo cáo & Thống kê" hint="Người dùng mới, khung giờ cao điểm, phân bố khu vực, cung – cầu theo môn (FR-DASH-ADMIN-02)." />
      <div className="grid xl:grid-cols-2 gap-4">
        <div className={card}>
          <h3 className="font-black text-sm text-slate-800 mb-3">Người dùng mới theo tháng</h3>
          <ResponsiveContainer width="100%" height={230}>
            <LineChart data={users}><CartesianGrid strokeDasharray="3 3" vertical={false} /><XAxis dataKey="name" fontSize={11} /><YAxis allowDecimals={false} fontSize={11} /><Tooltip />
              <Line isAnimationActive={false} type="monotone" dataKey="value" name="Người dùng" stroke="#2563eb" strokeWidth={3} /></LineChart>
          </ResponsiveContainer>
        </div>
        <div className={card}>
          <h3 className="font-black text-sm text-slate-800 mb-3">Khung giờ học viên đăng bài (giờ VN)</h3>
          <ResponsiveContainer width="100%" height={230}>
            <BarChart data={hourEntries(d.matching.postsByHourOfDay)}><XAxis dataKey="name" fontSize={9} interval={1} /><YAxis allowDecimals={false} fontSize={11} /><Tooltip />
              <Bar isAnimationActive={false} dataKey="value" name="Bài đăng" fill="#f97316" radius={[6, 6, 0, 0]} /></BarChart>
          </ResponsiveContainer>
        </div>
        <div className={card}>
          <h3 className="font-black text-sm text-slate-800 mb-3">Khung giờ học (số buổi)</h3>
          <ResponsiveContainer width="100%" height={230}>
            <BarChart data={hourEntries(d.classroom.sessionsByHourOfDay)}><XAxis dataKey="name" fontSize={9} interval={1} /><YAxis allowDecimals={false} fontSize={11} /><Tooltip />
              <Bar isAnimationActive={false} dataKey="value" name="Buổi học" fill="#10b981" radius={[6, 6, 0, 0]} /></BarChart>
          </ResponsiveContainer>
        </div>
        <div className={card}>
          <h3 className="font-black text-sm text-slate-800 mb-3">Phân bố người dùng theo khu vực</h3>
          <div className="space-y-2" data-testid="district-heatmap">
            {districts.map(([name, v]) => (
              <div key={name} className="flex items-center gap-3 text-xs">
                <span className="w-32 truncate font-bold text-slate-600">{name}</span>
                <div className="flex-1 h-5 rounded-lg bg-slate-50 overflow-hidden">
                  <div className="h-full rounded-lg" style={{ width: `${(v / maxDistrict) * 100}%`, background: `rgba(37,99,235,${0.25 + (v / maxDistrict) * 0.75})` }} />
                </div>
                <span className="w-8 text-right font-black text-slate-700">{v}</span>
              </div>
            ))}
          </div>
        </div>
        <div className={`${card} xl:col-span-2`}>
          <h3 className="font-black text-sm text-slate-800 mb-1">Cung – cầu theo môn</h3>
          <p className="text-[11px] text-slate-400 mb-3">Giá trị dương = số bài đăng mở nhiều hơn số gia sư dạy môn đó (thiếu gia sư).</p>
          <ResponsiveContainer width="100%" height={230}>
            <BarChart data={d.supplyDemand}><CartesianGrid strokeDasharray="3 3" vertical={false} /><XAxis dataKey="name" fontSize={11} /><YAxis allowDecimals={false} fontSize={11} /><Tooltip />
              <Bar isAnimationActive={false} dataKey="value" name="Thiếu (+) / dư (−) gia sư" radius={[6, 6, 0, 0]}>
                {d.supplyDemand.map((x, i) => <Cell key={i} fill={x.value > 0 ? '#ef4444' : '#10b981'} />)}
              </Bar></BarChart>
          </ResponsiveContainer>
        </div>
      </div>
    </div>
  );
}

// ======================================= AI INSIGHTS =======================================
export function AiInsightsTab() {
  const dash = useQuery({ queryKey: ['admin', 'analytics', 'dashboard'], queryFn: analyticsApi.dashboard });
  const ai = useMutation({ mutationFn: analyticsApi.aiInsight, onError: showError });
  return (
    <div className="space-y-6" id="admin-ai">
      <Title icon={<Bot className="w-5 h-5 text-violet-600" />} title="AI Insights"
        hint="Gợi ý từ bộ luật phân tích (Strategy). Bấm nút để Gemini tóm tắt — nếu chưa cấu hình Ai:Gemini:ApiKey hệ thống dùng thuật toán luật." />
      <div className={card}>
        {dash.data ? <InsightList insights={dash.data.insights} /> : <Loading error={dash.error} />}
      </div>
      <div className={card}>
        <div className="flex justify-between items-center mb-3">
          <h3 className="font-black text-sm text-slate-800">Nhận định tổng hợp</h3>
          <button className={`${btn} bg-violet-600 text-white`} onClick={() => ai.mutate()} disabled={ai.isPending} id="btn-ai-insight">
            <Bot className="w-3.5 h-3.5" /> {ai.isPending ? 'Đang phân tích…' : 'Phân tích bằng AI'}
          </button>
        </div>
        {ai.data && (
          <div>
            <p className="text-[10px] font-extrabold uppercase text-slate-400 mb-2">Engine: {ai.data.engine}{!ai.data.enabled && ' (chưa cấu hình Gemini)'}</p>
            <pre className="whitespace-pre-wrap text-sm text-slate-700 font-sans leading-relaxed" data-testid="ai-text">{ai.data.text}</pre>
          </div>
        )}
      </div>
    </div>
  );
}

// ======================================= DOANH THU / HOA HỒNG =======================================
export function RevenueTab() {
  const qc = useQueryClient();
  const [status, setStatus] = useState('');
  const list = useQuery({ queryKey: ['admin', 'commissions', status], queryFn: () => billingAdminApi.commissions(status || undefined) });
  const rev = useQuery({ queryKey: ['admin', 'revenue'], queryFn: billingAdminApi.revenue });
  const pay = useMutation({
    mutationFn: billingAdminApi.markPaid,
    onSuccess: () => { void qc.invalidateQueries({ queryKey: ['admin'] }); },
    onError: showError,
  });

  return (
    <div className="space-y-6" id="admin-revenue">
      <Title icon={<CircleDollarSign className="w-5 h-5 text-emerald-600" />} title="Quản lý doanh thu"
        hint="Hoa hồng phát sinh khi lớp học chính thức (12% doanh thu tháng đầu). Xác nhận khi gia sư đã chuyển khoản." />
      {rev.data && (
        <div className="grid grid-cols-2 xl:grid-cols-4 gap-4">
          <Kpi icon={<CheckCircle2 className="w-5 h-5" />} label="Hoa hồng đã thu" value={formatVnd(rev.data.totalCommissionPaid)} tone="bg-emerald-50 text-emerald-700" />
          <Kpi icon={<CircleDollarSign className="w-5 h-5" />} label="Chờ thanh toán" value={formatVnd(rev.data.totalCommissionPending)} tone="bg-amber-50 text-amber-700" />
          <Kpi icon={<AlertTriangle className="w-5 h-5" />} label="Quá hạn" value={formatVnd(rev.data.totalCommissionOverdue)} tone="bg-rose-50 text-rose-700" />
          <Kpi icon={<GraduationCap className="w-5 h-5" />} label="Học phí đã giao dịch" value={formatVnd(rev.data.totalTuitionPaid)} />
        </div>
      )}
      <div className={card}>
        <div className="flex gap-2 mb-4">
          {[['', 'Tất cả'], ['Pending', 'Chờ thanh toán'], ['Overdue', 'Quá hạn'], ['Paid', 'Đã thu']].map(([v, l]) => (
            <button key={v} onClick={() => setStatus(v)} className={`${btn} ${status === v ? 'bg-blue-600 text-white' : 'bg-slate-100 text-slate-600'}`}>{l}</button>
          ))}
        </div>
        {!list.data ? <Loading error={list.error} /> : list.data.length === 0 ? (
          <p className="text-xs text-slate-400 text-center py-6">Không có khoản hoa hồng.</p>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-xs">
              <thead className="text-slate-400 font-extrabold uppercase text-[10px]">
                <tr><th className="p-2 text-left">#</th><th className="p-2 text-left">Gia sư</th><th className="p-2 text-left">Lớp · Học viên</th>
                  <th className="p-2 text-right">Doanh thu T1</th><th className="p-2 text-right">Hoa hồng</th><th className="p-2 text-left">Hạn</th><th className="p-2 text-left">Trạng thái</th><th className="p-2" /></tr>
              </thead>
              <tbody className="divide-y divide-slate-50">
                {list.data.map((c) => (
                  <tr key={c.id} data-testid="commission-row">
                    <td className="p-2 font-mono">{c.id}</td>
                    <td className="p-2 font-bold text-slate-700">{c.tutorName}</td>
                    <td className="p-2">#{c.classId} · {c.studentName}</td>
                    <td className="p-2 text-right">{formatVnd(c.baseAmount)}</td>
                    <td className="p-2 text-right font-black">{formatVnd(c.amount)} <span className="text-slate-400 font-normal">({(c.rate * 100).toFixed(0)}%)</span></td>
                    <td className="p-2">{new Date(c.dueDate).toLocaleDateString('vi-VN')}</td>
                    <td className="p-2">{c.status === 'Paid' ? pill('Đã thu', 'bg-emerald-50 text-emerald-700') : c.status === 'Overdue' ? pill('Quá hạn', 'bg-rose-50 text-rose-700') : pill('Chờ', 'bg-amber-50 text-amber-700')}</td>
                    <td className="p-2 text-right">
                      {c.status !== 'Paid' && (
                        <button className={`${btn} bg-emerald-600 text-white`} disabled={pay.isPending}
                          onClick={() => confirm(`Xác nhận đã nhận ${formatVnd(c.amount)} từ ${c.tutorName}?`) && pay.mutate(c.id)}>
                          <CheckCircle2 className="w-3.5 h-3.5" /> Đã thu
                        </button>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>
    </div>
  );
}

// ======================================= ĐÁNH GIÁ =======================================
export function ReviewsTab() {
  const qc = useQueryClient();
  const [filter, setFilter] = useState<'' | 'PendingReview' | 'Hidden' | 'reported'>('');
  const list = useQuery({
    queryKey: ['admin', 'reviews', filter],
    queryFn: () => reviewsAdminApi.list(filter === 'reported' || filter === '' ? undefined : filter, filter === 'reported'),
  });
  const reports = useQuery({ queryKey: ['admin', 'reviews', 'reports'], queryFn: () => reviewsAdminApi.reports('Open') });
  const refresh = () => qc.invalidateQueries({ queryKey: ['admin', 'reviews'] });
  const act = useMutation({ mutationFn: (fn: () => Promise<unknown>) => fn(), onSuccess: refresh, onError: showError });

  return (
    <div className="space-y-6" id="admin-reviews">
      <Title icon={<Star className="w-5 h-5 text-amber-500" />} title="Quản lý đánh giá" hint="Ẩn/hiện đánh giá vi phạm, xử lý báo cáo (FR-RATE-05). Bài bị bộ lọc giữ lại nằm ở tab Kiểm duyệt nội dung." />
      <div className="flex gap-2">
        {([['', 'Tất cả'], ['reported', `Bị báo cáo (${reports.data?.length ?? 0})`], ['PendingReview', 'Chờ kiểm duyệt'], ['Hidden', 'Đã ẩn']] as const).map(([v, l]) => (
          <button key={v} onClick={() => setFilter(v)} className={`${btn} ${filter === v ? 'bg-blue-600 text-white' : 'bg-slate-100 text-slate-600'}`}>{l}</button>
        ))}
      </div>
      {!list.data ? <Loading error={list.error} /> : list.data.length === 0 ? (
        <div className={`${card} text-center text-xs text-slate-400`}>Không có đánh giá.</div>
      ) : (
        <div className="space-y-3">
          {list.data.map((r) => {
            const openReports = (reports.data ?? []).filter((x) => x.reviewId === r.id);
            return (
              <div key={r.id} className={`${card} !p-5 space-y-2`} data-testid="admin-review">
                <div className="flex flex-wrap justify-between gap-2">
                  <div>
                    <p className="text-sm font-black text-slate-800">{r.studentName}{r.isAnonymous && <span className="text-[10px] text-slate-400"> (ẩn danh)</span>} → {r.tutorName}</p>
                    <p className="text-[10px] text-slate-400">#{r.id} · lớp #{r.classId} · {formatDateTime(r.createdAt)} · sắc thái {r.sentimentScore ?? '—'}</p>
                  </div>
                  <div className="flex items-center gap-2">
                    <span className="text-sm font-black text-amber-600">{r.rating.toFixed(2)}★</span>
                    {r.status === 'Published' ? pill('Hiển thị', 'bg-emerald-50 text-emerald-700') : r.status === 'Hidden' ? pill('Đã ẩn', 'bg-slate-100 text-slate-500') : pill('Chờ duyệt', 'bg-amber-50 text-amber-700')}
                  </div>
                </div>
                <p className="text-[11px] text-slate-500">Chuyên môn {r.expertise} · Phương pháp {r.method} · Thái độ {r.attitude} · Đúng giờ {r.punctuality}</p>
                {r.content && <p className="text-sm text-slate-700">{r.content}</p>}
                {r.flagReason && <p className="text-[11px] text-amber-700">⚑ {r.flagReason}</p>}
                {openReports.map((rep) => (
                  <div key={rep.id} className="flex justify-between items-center gap-2 bg-rose-50/60 border border-rose-100 rounded-xl p-2.5 text-xs">
                    <span><Flag className="w-3.5 h-3.5 inline text-rose-500" /> <b>{rep.reporterName}</b>: {rep.reason}</span>
                    <button className={`${btn} bg-white border border-slate-200 text-slate-600`} onClick={() => act.mutate(() => reviewsAdminApi.dismiss(rep.id, 'Không vi phạm'))}>Bỏ qua báo cáo</button>
                  </div>
                ))}
                <div className="flex gap-2 pt-1">
                  {r.status !== 'Hidden' ? (
                    <button className={`${btn} bg-rose-50 text-rose-700 border border-rose-100`} onClick={() => {
                      const reason = prompt('Lý do ẩn đánh giá:');
                      if (reason) act.mutate(() => reviewsAdminApi.hide(r.id, reason));
                    }}><EyeOff className="w-3.5 h-3.5" /> Ẩn đánh giá</button>
                  ) : (
                    <button className={`${btn} bg-emerald-50 text-emerald-700 border border-emerald-100`} onClick={() => act.mutate(() => reviewsAdminApi.show(r.id))}>Hiện lại</button>
                  )}
                </div>
              </div>
            );
          })}
        </div>
      )}
    </div>
  );
}

// ======================================= KIỂM DUYỆT NỘI DUNG =======================================
function Highlight({ text, matches }: { text: string; matches: string[] }) {
  const parts = useMemo(() => {
    const valid = matches.filter((m) => m.trim()).map((m) => m.replace(/[.*+?^${}()|[\]\\]/g, '\\$&'));
    if (valid.length === 0) return [text];
    return text.split(new RegExp(`(${valid.join('|')})`, 'gi'));
  }, [text, matches]);
  return (
    <p className="text-sm text-slate-700 whitespace-pre-wrap">
      {parts.map((p, i) => (matches.some((m) => m.toLowerCase() === p.toLowerCase()) ? <mark key={i} className="bg-rose-200 text-rose-900 rounded px-0.5">{p}</mark> : <span key={i}>{p}</span>))}
    </p>
  );
}

export function ModerationTab() {
  const qc = useQueryClient();
  const [status, setStatus] = useState('Pending');
  const [type, setType] = useState('');
  const q = useQuery({ queryKey: ['admin', 'moderation', status, type], queryFn: () => moderationApi.queue(status || undefined, type || undefined) });
  const act = useMutation({
    mutationFn: (fn: () => Promise<unknown>) => fn(),
    onSuccess: () => { void qc.invalidateQueries({ queryKey: ['admin'] }); },
    onError: showError,
  });
  const typeLabel: Record<ModerationItemDto['targetType'], string> = { Post: 'Bài đăng', Review: 'Đánh giá', Bio: 'Giới thiệu hồ sơ' };

  return (
    <div className="space-y-6" id="admin-moderation">
      <Title icon={<ShieldAlert className="w-5 h-5 text-rose-600" />} title="Kiểm duyệt nội dung"
        hint="Nội dung bị bộ lọc tự động giữ lại (SĐT, email, link MXH, từ ngữ cấm, đánh giá mâu thuẫn/spam) chờ quản trị viên quyết định (FR-MOD-03/04)." />
      <div className="flex flex-wrap gap-2">
        {[['Pending', 'Chờ duyệt'], ['Approved', 'Đã duyệt'], ['Rejected', 'Đã từ chối'], ['', 'Tất cả']].map(([v, l]) => (
          <button key={v} onClick={() => setStatus(v)} className={`${btn} ${status === v ? 'bg-blue-600 text-white' : 'bg-slate-100 text-slate-600'}`}>{l}</button>
        ))}
        <span className="w-px bg-slate-200 mx-1" />
        {[['', 'Mọi loại'], ['Post', 'Bài đăng'], ['Review', 'Đánh giá'], ['Bio', 'Hồ sơ']].map(([v, l]) => (
          <button key={v} onClick={() => setType(v)} className={`${btn} ${type === v ? 'bg-slate-800 text-white' : 'bg-slate-100 text-slate-600'}`}>{l}</button>
        ))}
      </div>
      {!q.data ? <Loading error={q.error} /> : q.data.length === 0 ? (
        <div className={`${card} text-center text-xs text-slate-400`}>Không có nội dung cần xử lý 🎉</div>
      ) : (
        <div className="space-y-3">
          {q.data.map((i) => (
            <div key={i.id} className={`${card} !p-5 space-y-3`} data-testid="moderation-item">
              <div className="flex flex-wrap justify-between gap-2">
                <div>
                  <p className="text-sm font-black text-slate-800">{typeLabel[i.targetType]} #{i.targetId} · {i.authorName}</p>
                  <p className="text-[10px] text-slate-400">{formatDateTime(i.createdAt)}</p>
                </div>
                <div className="flex flex-wrap gap-1">{i.reasons.map((r) => <span key={r}>{pill(r, 'bg-rose-50 text-rose-700')}</span>)}</div>
              </div>
              <Highlight text={i.content} matches={i.matches} />
              {i.status === 'Pending' ? (
                <div className="flex gap-2">
                  <button className={`${btn} bg-emerald-600 text-white`} disabled={act.isPending} onClick={() => act.mutate(() => moderationApi.approve(i.id))}>
                    <CheckCircle2 className="w-3.5 h-3.5" /> Duyệt (hợp lệ)
                  </button>
                  <button className={`${btn} bg-rose-600 text-white`} disabled={act.isPending} onClick={() => {
                    const note = prompt('Lý do từ chối (gửi cho người viết):', 'Chứa thông tin liên hệ trái quy định');
                    if (note) act.mutate(() => moderationApi.reject(i.id, note));
                  }}><XCircle className="w-3.5 h-3.5" /> Từ chối</button>
                </div>
              ) : (
                <p className="text-[11px] text-slate-500">{i.status === 'Approved' ? '✔ Đã duyệt' : '✘ Đã từ chối'} {i.note && `— ${i.note}`} {i.reviewedAt && `(${formatDateTime(i.reviewedAt)})`}</p>
              )}
            </div>
          ))}
        </div>
      )}
    </div>
  );
}

// ======================================= THÔNG BÁO HÀNG LOẠT =======================================
export function NotificationsTab() {
  const qc = useQueryClient();
  const [title, setTitle] = useState('');
  const [content, setContent] = useState('');
  const [audience, setAudience] = useState('All');
  const list = useQuery({ queryKey: ['admin', 'campaigns'], queryFn: notificationAdminApi.campaigns });
  const send = useMutation({
    mutationFn: () => notificationAdminApi.send(title, content, audience),
    onSuccess: (c) => {
      alert(`Đã gửi tới ${c.totalRecipients} người dùng.`);
      setTitle(''); setContent('');
      void qc.invalidateQueries({ queryKey: ['admin', 'campaigns'] });
    },
    onError: showError,
  });
  const audienceLabel: Record<string, string> = { All: 'Toàn hệ thống', Tutors: 'Gia sư', Students: 'Học viên', Class: 'Lớp học' };

  return (
    <div className="space-y-6" id="admin-notifications">
      <Title icon={<Bell className="w-5 h-5 text-blue-600" />} title="Quản lý thông báo" hint="Gửi thông báo in-app (realtime qua SignalR) tới toàn hệ thống, chỉ gia sư hoặc chỉ học viên (FR-NOTI-02)." />
      <form className={`${card} space-y-3`} onSubmit={(e) => { e.preventDefault(); send.mutate(); }} id="campaign-form">
        <div className="grid md:grid-cols-3 gap-3">
          <input className="md:col-span-2 px-3 py-2.5 rounded-xl border border-slate-200 text-sm" placeholder="Tiêu đề" value={title} onChange={(e) => setTitle(e.target.value)} required maxLength={255} name="title" />
          <select className="px-3 py-2.5 rounded-xl border border-slate-200 text-sm" value={audience} onChange={(e) => setAudience(e.target.value)} name="audience">
            <option value="All">Toàn hệ thống</option><option value="Tutors">Chỉ gia sư</option><option value="Students">Chỉ học viên</option>
          </select>
        </div>
        <textarea className="w-full px-3 py-2.5 rounded-xl border border-slate-200 text-sm min-h-24" placeholder="Nội dung" value={content} onChange={(e) => setContent(e.target.value)} required maxLength={2000} name="content" />
        <div className="flex justify-end">
          <button className={`${btn} bg-blue-600 text-white !px-4 !py-2`} disabled={send.isPending}><Send className="w-3.5 h-3.5" /> Gửi thông báo</button>
        </div>
      </form>
      <div className={card}>
        <h3 className="font-black text-sm text-slate-800 mb-3">Lịch sử gửi</h3>
        {!list.data ? <Loading error={list.error} /> : list.data.length === 0 ? <p className="text-xs text-slate-400">Chưa gửi thông báo nào.</p> : (
          <div className="divide-y divide-slate-50">
            {list.data.map((c) => (
              <div key={c.id} className="py-3 flex justify-between gap-3" data-testid="campaign-row">
                <div className="min-w-0">
                  <p className="text-sm font-bold text-slate-800">{c.title}</p>
                  <p className="text-xs text-slate-500 truncate">{c.content}</p>
                </div>
                <div className="text-right text-[11px] shrink-0">
                  {pill(audienceLabel[c.audience] ?? c.audience, 'bg-blue-50 text-blue-700')}
                  <p className="text-slate-500 mt-1">{c.readCount}/{c.totalRecipients} đã đọc</p>
                  <p className="text-slate-400">{formatDateTime(c.createdAt)}</p>
                </div>
              </div>
            ))}
          </div>
        )}
      </div>
    </div>
  );
}

// ======================================= HỖ TRỢ (TICKETS) =======================================
const ticketStatus: Record<TicketDto['status'], [string, string]> = {
  Open: ['Mới', 'bg-blue-50 text-blue-700'],
  InProgress: ['Đang xử lý', 'bg-amber-50 text-amber-700'],
  Resolved: ['Đã giải quyết', 'bg-emerald-50 text-emerald-700'],
  Closed: ['Đã đóng', 'bg-slate-100 text-slate-500'],
};
const ticketPriority: Record<TicketDto['priority'], [string, string]> = {
  Low: ['Thấp', 'bg-slate-100 text-slate-500'],
  Normal: ['Bình thường', 'bg-sky-50 text-sky-700'],
  High: ['Cao', 'bg-orange-50 text-orange-700'],
  Urgent: ['Khẩn cấp', 'bg-rose-50 text-rose-700'],
};

export function TicketsTab() {
  const [status, setStatus] = useState('');
  const [openId, setOpenId] = useState<number | null>(null);
  const list = useQuery({ queryKey: ['admin', 'tickets', status], queryFn: () => supportAdminApi.list(status || undefined) });

  return (
    <div className="space-y-6" id="admin-tickets">
      <Title icon={<LifeBuoy className="w-5 h-5 text-blue-600" />} title="Hỗ trợ người dùng" hint="Ticket từ 'Hộp thư cứu cánh' của học viên / gia sư. Trả lời hoặc đổi trạng thái sẽ gửi thông báo cho người gửi (FR-TICKET)." />
      <div className="flex gap-2">
        {[['', 'Tất cả'], ['Open', 'Mới'], ['InProgress', 'Đang xử lý'], ['Resolved', 'Đã giải quyết'], ['Closed', 'Đã đóng']].map(([v, l]) => (
          <button key={v} onClick={() => setStatus(v)} className={`${btn} ${status === v ? 'bg-blue-600 text-white' : 'bg-slate-100 text-slate-600'}`}>{l}</button>
        ))}
      </div>
      <div className="grid xl:grid-cols-5 gap-4">
        <div className={`${card} xl:col-span-2 !p-3 space-y-1 max-h-[640px] overflow-y-auto`}>
          {!list.data ? <Loading error={list.error} /> : list.data.length === 0 ? <p className="text-xs text-slate-400 p-4">Không có ticket.</p> : list.data.map((t) => (
            <button key={t.id} onClick={() => setOpenId(t.id)} className={`w-full text-left p-3 rounded-2xl ${openId === t.id ? 'bg-blue-50' : 'hover:bg-slate-50'}`} data-testid="admin-ticket">
              <div className="flex justify-between gap-2">
                <p className="text-xs font-black text-slate-800 truncate">#{t.id} {t.title}</p>
                {pill(...ticketPriority[t.priority])}
              </div>
              <p className="text-[11px] text-slate-500 truncate">{t.ownerName} · {t.category} · {t.messageCount} tin</p>
              <div className="flex justify-between mt-1">{pill(...ticketStatus[t.status])}<span className="text-[10px] text-slate-400">{formatDateTime(t.lastActivityAt)}</span></div>
            </button>
          ))}
        </div>
        <div className="xl:col-span-3">{openId ? <TicketDetail id={openId} /> : <div className={`${card} text-center text-xs text-slate-400`}>Chọn một ticket để xem.</div>}</div>
      </div>
    </div>
  );
}

function TicketDetail({ id }: { id: number }) {
  const qc = useQueryClient();
  const [reply, setReply] = useState('');
  const q = useQuery({ queryKey: ['admin', 'ticket', id], queryFn: () => supportAdminApi.get(id) });
  const refresh = () => qc.invalidateQueries({ queryKey: ['admin'] });
  const send = useMutation({ mutationFn: () => supportAdminApi.reply(id, reply), onSuccess: () => { setReply(''); void refresh(); }, onError: showError });
  const update = useMutation({ mutationFn: (body: { status?: string; priority?: string }) => supportAdminApi.update(id, body), onSuccess: refresh, onError: showError });
  const t = q.data;
  if (!t) return <Loading error={q.error} />;

  return (
    <div className={`${card} space-y-4`} id="admin-ticket-detail">
      <div className="flex flex-wrap justify-between gap-3">
        <div>
          <p className="text-[10px] text-slate-400 font-bold">#{t.id} · {t.ownerName} ({t.ownerRole}) · {t.category}</p>
          <h3 className="font-black text-slate-800">{t.title}</h3>
        </div>
        <div className="flex gap-2">
          <select value={t.status} onChange={(e) => update.mutate({ status: e.target.value })} className="px-2 py-1.5 rounded-xl border border-slate-200 text-xs font-bold" aria-label="Trạng thái">
            {Object.entries(ticketStatus).map(([k, [l]]) => <option key={k} value={k}>{l}</option>)}
          </select>
          <select value={t.priority} onChange={(e) => update.mutate({ priority: e.target.value })} className="px-2 py-1.5 rounded-xl border border-slate-200 text-xs font-bold" aria-label="Ưu tiên">
            {Object.entries(ticketPriority).map(([k, [l]]) => <option key={k} value={k}>{l}</option>)}
          </select>
        </div>
      </div>
      <div className="space-y-2 max-h-[380px] overflow-y-auto">
        {(t.messages ?? []).map((m) => (
          <div key={m.id} className={`flex ${m.fromAdmin ? 'justify-end' : 'justify-start'}`}>
            <div className={`max-w-[80%] rounded-2xl p-3 text-sm ${m.fromAdmin ? 'bg-blue-600 text-white' : 'bg-slate-50 text-slate-700 border border-slate-100'}`}>
              <p className={`text-[10px] font-bold mb-1 ${m.fromAdmin ? 'text-blue-100' : 'text-slate-400'}`}>{m.fromAdmin ? 'Quản trị viên' : m.senderName} · {formatDateTime(m.createdAt)}</p>
              {m.content && <p className="whitespace-pre-wrap">{m.content}</p>}
              {m.attachmentUrl && <a href={m.attachmentUrl} target="_blank" rel="noreferrer" className="underline text-xs">📎 {m.attachmentName}</a>}
            </div>
          </div>
        ))}
      </div>
      {t.status !== 'Closed' && (
        <form className="flex gap-2" onSubmit={(e) => { e.preventDefault(); if (reply.trim()) send.mutate(); }}>
          <input className="flex-1 px-3 py-2.5 rounded-xl border border-slate-200 text-sm" placeholder="Trả lời người dùng…" value={reply} onChange={(e) => setReply(e.target.value)} name="reply" />
          <button className={`${btn} bg-blue-600 text-white !px-4`} disabled={send.isPending || !reply.trim()}><Send className="w-3.5 h-3.5" /> Gửi</button>
        </form>
      )}
    </div>
  );
}

// ======================================= NHẬT KÝ HỆ THỐNG =======================================
export function LogsTab() {
  const [module, setModule] = useState('');
  const q = useQuery({ queryKey: ['admin', 'logs', module], queryFn: () => analyticsApi.logs({ module: module || undefined, take: 200 }) });
  const modules = ['', 'Identity', 'Profiles', 'Catalog', 'Matching', 'Classroom', 'Billing', 'Reviews', 'Chat', 'Notification', 'Moderation', 'Support'];
  return (
    <div className="space-y-6" id="admin-logs">
      <Title icon={<MessageSquare className="w-5 h-5 text-slate-600" />} title="Nhật ký hệ thống"
        hint="Mọi thao tác ghi dữ liệu thành công được ghi tự động bởi AuditBehavior trong pipeline Mediator (bảng analytics.system_logs)." />
      <div className="flex flex-wrap gap-2">
        {modules.map((m) => <button key={m} onClick={() => setModule(m)} className={`${btn} ${module === m ? 'bg-blue-600 text-white' : 'bg-slate-100 text-slate-600'}`}>{m || 'Tất cả'}</button>)}
      </div>
      <div className={card}>
        {!q.data ? <Loading error={q.error} /> : (
          <div className="overflow-x-auto">
            <table className="w-full text-xs">
              <thead className="text-slate-400 font-extrabold uppercase text-[10px]">
                <tr><th className="p-2 text-left">Thời gian</th><th className="p-2 text-left">Người dùng</th><th className="p-2 text-left">Module</th><th className="p-2 text-left">Thao tác</th><th className="p-2 text-left">IP</th></tr>
              </thead>
              <tbody className="divide-y divide-slate-50">
                {q.data.map((l) => (
                  <tr key={l.id} data-testid="log-row">
                    <td className="p-2 font-mono text-[11px]">{formatDateTime(l.createdAt)}</td>
                    <td className="p-2 font-bold text-slate-700">{l.userName ?? (l.userId ? `#${l.userId}` : 'Khách')}</td>
                    <td className="p-2">{pill(l.module, 'bg-slate-100 text-slate-600')}</td>
                    <td className="p-2">{l.description ?? l.action} <span className="text-slate-400 font-mono">({l.action})</span></td>
                    <td className="p-2 font-mono text-slate-400">{l.ipAddress}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>
    </div>
  );
}
