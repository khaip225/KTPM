import React, { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { BadgePercent, CalendarDays, CheckCircle2, CircleDollarSign, Receipt, Wallet } from 'lucide-react';
import { billingApi, type ClassBillingDto, type PaymentDto } from '../../api/phase3';
import { formatVnd } from '../../lib/format';
import { Badge, Empty, ErrorText, Loading, Modal, btnGhost, btnPrimary, inputCls } from '../../components/ui';

export const PAYMENT_STATUS: Record<string, { text: string; cls: string }> = {
  Pending: { text: 'Chờ đóng', cls: 'bg-amber-50 text-amber-700' },
  StudentConfirmed: { text: 'Chờ gia sư xác nhận', cls: 'bg-blue-50 text-blue-700' },
  Paid: { text: 'Đã thanh toán', cls: 'bg-emerald-50 text-emerald-700' },
  Overdue: { text: 'Quá hạn', cls: 'bg-red-50 text-red-700' },
};

const dateVn = (d: string) => new Date(d).toLocaleDateString('vi-VN');

/** Học phí (học viên & gia sư) + hoa hồng (gia sư) — UC08, FR-PAY, FR-COM. */
export default function TuitionPage({ isTutor }: { isTutor: boolean }) {
  const qc = useQueryClient();
  const query = useQuery({ queryKey: ['billing', 'mine'], queryFn: billingApi.mine });
  const refresh = () => qc.invalidateQueries({ queryKey: ['billing'] });
  const confirm = useMutation({ mutationFn: billingApi.confirm, onSuccess: refresh });
  const [periodFor, setPeriodFor] = useState<ClassBillingDto | null>(null);

  if (query.isLoading) return <Loading />;
  const data = query.data;
  if (!data) return <ErrorText error={query.error} />;

  return (
    <div className="space-y-8 text-left" id="tuition-page">
      <div>
        <h2 className="font-display font-black text-xl text-gray-900">{isTutor ? 'Học phí & Hoa hồng' : 'Học phí của tôi'}</h2>
        <p className="text-xs text-gray-500 mt-1">
          {isTutor
            ? 'Chọn ngày thu học phí cho từng lớp, xác nhận khi đã nhận tiền và theo dõi khoản hoa hồng phải nộp cho trung tâm.'
            : 'Theo dõi các kỳ học phí, hạn đóng và báo cho gia sư khi bạn đã chuyển khoản.'}
        </p>
      </div>

      {isTutor && data.income && (
        <div className="grid grid-cols-2 lg:grid-cols-4 gap-4">
          <Stat icon={<Wallet className="w-5 h-5" />} label="Thu nhập tháng này" value={formatVnd(data.income.incomeThisMonth)} tone="emerald" />
          <Stat icon={<Receipt className="w-5 h-5" />} label="Học phí chưa thu" value={formatVnd(data.income.unpaidTuition)} tone="amber" />
          <Stat icon={<BadgePercent className="w-5 h-5" />} label="Hoa hồng cần nộp" value={formatVnd(data.income.commissionDue)} tone="red" />
          <Stat icon={<CircleDollarSign className="w-5 h-5" />} label="Lớp đang thu phí" value={String(data.classes.filter((c) => c.isActive).length)} tone="blue" />
        </div>
      )}

      {/* Lớp đang thu phí */}
      <section className="space-y-3">
        <h3 className="font-display font-bold text-gray-900 text-sm">Lớp học chính thức</h3>
        {data.classes.length === 0 && <Empty title="Chưa có lớp học chính thức" hint="Lớp chuyển sang ACTIVE (học viên xác nhận học chính thức) sẽ xuất hiện ở đây." />}
        <div className="grid md:grid-cols-2 gap-3">
          {data.classes.map((c) => (
            <ClassBillingCard key={c.classId} c={c} isTutor={isTutor} onCreatePeriod={() => setPeriodFor(c)} />
          ))}
        </div>
      </section>

      {/* Kỳ học phí */}
      <section className="space-y-3">
        <h3 className="font-display font-bold text-gray-900 text-sm">Các kỳ học phí</h3>
        <ErrorText error={confirm.error} />
        {data.payments.length === 0 ? (
          <Empty title="Chưa có kỳ học phí" hint={isTutor ? 'Hệ thống tự lập kỳ vào ngày thu bạn chọn, hoặc bấm "Lập kỳ học phí" để tạo ngay.' : 'Gia sư sẽ lập kỳ học phí vào ngày thu hằng tháng.'} />
        ) : (
          <div className="bg-white rounded-2xl border border-gray-100 overflow-x-auto">
            <table className="w-full text-xs">
              <thead className="bg-gray-50 text-gray-500 font-bold">
                <tr>
                  <th className="p-3 text-left">Kỳ</th>
                  <th className="p-3 text-left">{isTutor ? 'Học viên' : 'Gia sư'} · Môn</th>
                  <th className="p-3 text-right">Số buổi</th>
                  <th className="p-3 text-right">Số tiền</th>
                  <th className="p-3 text-left">Hạn đóng</th>
                  <th className="p-3 text-left">Trạng thái</th>
                  <th className="p-3" />
                </tr>
              </thead>
              <tbody className="divide-y divide-gray-50">
                {data.payments.map((p) => (
                  <tr key={p.id} data-testid="payment-row">
                    <td className="p-3 font-bold">{p.period}</td>
                    <td className="p-3">{isTutor ? p.studentName : p.tutorName} · {p.subjectName}</td>
                    <td className="p-3 text-right">{p.sessions}</td>
                    <td className="p-3 text-right font-bold text-gray-900">{formatVnd(p.amount)}</td>
                    <td className="p-3">{dateVn(p.dueDate)}</td>
                    <td className="p-3"><Badge {...PAYMENT_STATUS[p.status]} /></td>
                    <td className="p-3 text-right">
                      <PaymentAction p={p} isTutor={isTutor} busy={confirm.isPending} onConfirm={() => confirm.mutate(p.id)} />
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>

      {/* Hoa hồng */}
      {isTutor && (
        <section className="space-y-3">
          <h3 className="font-display font-bold text-gray-900 text-sm">Hoa hồng trung tâm</h3>
          <p className="text-[11px] text-gray-500">Hoa hồng tính trên doanh thu tháng đầu của mỗi lớp chính thức. Chuyển khoản cho trung tâm, quản trị viên sẽ xác nhận.</p>
          {data.commissions.length === 0 ? (
            <Empty title="Chưa phát sinh hoa hồng" />
          ) : (
            <div className="grid md:grid-cols-2 gap-3">
              {data.commissions.map((c) => (
                <div key={c.id} className="bg-white border border-gray-100 rounded-2xl p-4 space-y-2" data-testid="commission-card">
                  <div className="flex justify-between items-center">
                    <p className="font-bold text-sm text-gray-900">Lớp #{c.classId} · {c.studentName}</p>
                    <Badge {...(c.status === 'Paid' ? PAYMENT_STATUS.Paid : c.status === 'Overdue' ? PAYMENT_STATUS.Overdue : { text: 'Chờ thanh toán', cls: 'bg-amber-50 text-amber-700' })} />
                  </div>
                  <p className="text-xs text-gray-500">Doanh thu tháng đầu {formatVnd(c.baseAmount)} × {(c.rate * 100).toFixed(0)}% ({c.policyName})</p>
                  <div className="flex justify-between items-end">
                    <p className="font-display font-black text-lg text-[#9d4300]">{formatVnd(c.amount)}</p>
                    <p className="text-[11px] text-gray-500">{c.status === 'Paid' ? `Đã nộp ${dateVn(c.paidAt!)}` : `Hạn ${dateVn(c.dueDate)}`}</p>
                  </div>
                </div>
              ))}
            </div>
          )}
        </section>
      )}

      {periodFor && <CreatePeriodModal c={periodFor} onClose={() => setPeriodFor(null)} onDone={() => { setPeriodFor(null); void refresh(); }} />}
    </div>
  );
}

function PaymentAction({ p, isTutor, busy, onConfirm }: { p: PaymentDto; isTutor: boolean; busy: boolean; onConfirm: () => void }) {
  if (p.status === 'Paid') return <CheckCircle2 className="w-4 h-4 text-emerald-600 inline" />;
  if (isTutor)
    return <button className={btnPrimary} disabled={busy} onClick={onConfirm} data-testid="btn-tutor-confirm">Đã nhận tiền</button>;
  if (p.status === 'StudentConfirmed') return <span className="text-[11px] text-gray-400">Đã báo chuyển</span>;
  return <button className={btnPrimary} disabled={busy} onClick={onConfirm} data-testid="btn-student-confirm">Tôi đã chuyển khoản</button>;
}

function ClassBillingCard({ c, isTutor, onCreatePeriod }: { c: ClassBillingDto; isTutor: boolean; onCreatePeriod: () => void }) {
  const qc = useQueryClient();
  const [day, setDay] = useState(c.billingDay ?? 5);
  const save = useMutation({
    mutationFn: () => billingApi.setBillingDay(c.classId, day),
    onSuccess: () => qc.invalidateQueries({ queryKey: ['billing'] }),
  });

  return (
    <div className="bg-white border border-gray-100 rounded-2xl p-4 space-y-3" data-testid="class-billing">
      <div className="flex justify-between items-start gap-2">
        <div>
          <p className="text-[10px] font-bold text-gray-400">Lớp #{c.classId} · {c.subjectName}</p>
          <p className="font-bold text-sm text-gray-900">{isTutor ? c.studentName : c.tutorName}</p>
        </div>
        <p className="text-sm font-black text-[#0037b0]">{formatVnd(c.feePerSession)}<span className="text-[10px] text-gray-400">/buổi</span></p>
      </div>
      {!c.isActive && <Badge text="Đã dừng thu (lớp huỷ/kết thúc)" cls="bg-gray-100 text-gray-500" />}
      {isTutor && c.isActive ? (
        <div className="flex flex-wrap items-center gap-2">
          <CalendarDays className="w-4 h-4 text-gray-400" />
          <span className="text-xs text-gray-600">Ngày thu hằng tháng</span>
          <input type="number" min={1} max={28} value={day} onChange={(e) => setDay(Number(e.target.value))} className="w-16 px-2 py-1.5 border border-gray-200 rounded-lg text-sm" aria-label="Ngày thu" />
          <button className={btnGhost} onClick={() => save.mutate()} disabled={save.isPending}>Lưu</button>
          <button className={btnPrimary} onClick={onCreatePeriod}>Lập kỳ học phí</button>
          <ErrorText error={save.error} />
        </div>
      ) : (
        <p className="text-xs text-gray-500">Ngày thu: {c.billingDay ? `ngày ${c.billingDay} hằng tháng` : 'gia sư chưa chọn'}</p>
      )}
    </div>
  );
}

function CreatePeriodModal({ c, onClose, onDone }: { c: ClassBillingDto; onClose: () => void; onDone: () => void }) {
  const [sessions, setSessions] = useState<string>('');
  const [note, setNote] = useState('');
  const create = useMutation({
    mutationFn: () => billingApi.createPayment(c.classId, sessions ? Number(sessions) : null, note || null),
    onSuccess: onDone,
  });
  return (
    <Modal title={`Lập kỳ học phí tháng này — lớp #${c.classId}`} onClose={onClose}>
      <form className="space-y-3" onSubmit={(e) => { e.preventDefault(); create.mutate(); }}>
        <label className="block text-xs font-bold text-gray-600">Số buổi (để trống = hệ thống đếm buổi đã học trong 30 ngày qua)
          <input className={`${inputCls} mt-1`} type="number" min={1} max={60} value={sessions} onChange={(e) => setSessions(e.target.value)} />
        </label>
        <label className="block text-xs font-bold text-gray-600">Ghi chú cho học viên
          <input className={`${inputCls} mt-1`} value={note} onChange={(e) => setNote(e.target.value)} maxLength={500} placeholder="VD: chuyển khoản Vietcombank 0123…" />
        </label>
        <p className="text-xs text-gray-500">Tạm tính: {sessions ? formatVnd(Number(sessions) * c.feePerSession) : 'theo số buổi thực tế'}</p>
        <ErrorText error={create.error} />
        <div className="flex justify-end gap-2">
          <button type="button" className={btnGhost} onClick={onClose}>Huỷ</button>
          <button className={btnPrimary} disabled={create.isPending}>Tạo kỳ học phí</button>
        </div>
      </form>
    </Modal>
  );
}

export function Stat({ icon, label, value, tone }: { icon: React.ReactNode; label: string; value: string; tone: 'emerald' | 'amber' | 'red' | 'blue' | 'violet' }) {
  const tones = {
    emerald: 'bg-emerald-50 text-emerald-700',
    amber: 'bg-amber-50 text-amber-700',
    red: 'bg-red-50 text-red-700',
    blue: 'bg-blue-50 text-[#0037b0]',
    violet: 'bg-violet-50 text-violet-700',
  };
  return (
    <div className="bg-white rounded-2xl border border-gray-100 p-4 flex items-center gap-3">
      <div className={`w-10 h-10 rounded-xl flex items-center justify-center ${tones[tone]}`}>{icon}</div>
      <div className="min-w-0">
        <p className="text-[10px] font-bold text-gray-400 uppercase tracking-wide">{label}</p>
        <p className="font-display font-black text-base text-gray-900 truncate">{value}</p>
      </div>
    </div>
  );
}
