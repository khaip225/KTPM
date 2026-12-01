import React, { useDeferredValue, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Clock, Compass, MapPin, Search, Send, ShieldAlert, Sparkles } from 'lucide-react';
import { catalogApi, classRequestsApi, postsApi } from '../../api/services';
import type { PostDto } from '../../api/types';
import { useAuth } from '../../auth/AuthContext';
import { applicationStatusLabel, teachingModeLabel } from '../../lib/adapters';
import { avatarOf, formatDate, formatVnd } from '../../lib/format';
import { Badge, btnDanger, btnGhost, btnPrimary, Empty, ErrorText, inputCls, Loading, Modal } from '../../components/ui';

type Tab = 'posts' | 'applications' | 'requests';

/**
 * Cổng gia sư: FR-POST-02 tìm bài đăng phù hợp, FR-POST-03 ứng tuyển, FR-MATCH-03 phản hồi yêu cầu đặt lịch.
 * Chưa KYC thì vẫn xem được nhưng không thể nhận lớp (FR-KYC-04).
 */
export default function TutorBoardPage({ onOpenProfile, onOpenClasses }: { onOpenProfile: () => void; onOpenClasses: () => void }) {
  const { profile } = useAuth();
  const kycVerified = profile?.tutor?.isKycVerified ?? false;
  const [tab, setTab] = useState<Tab>('posts');
  const requestsQuery = useQuery({ queryKey: ['class-requests', 'mine'], queryFn: classRequestsApi.mine });
  const pendingRequests = requestsQuery.data?.filter((r) => r.status === 'Pending').length ?? 0;

  return (
    <div className="space-y-6 animate-in fade-in duration-200 text-left">
      <div className="flex flex-col sm:flex-row justify-between gap-4 border-b border-gray-100 pb-5">
        <div>
          <h2 className="font-display font-black text-xl text-gray-900 tracking-tight">Tìm lớp dạy</h2>
          <p className="text-xs text-gray-500 mt-1">Ứng tuyển vào bài đăng của học viên hoặc phản hồi yêu cầu đặt lịch gửi tới bạn.</p>
        </div>
        <div className="flex bg-gray-100 rounded-xl p-1 self-start" role="tablist">
          {([['posts', 'Bài đăng'], ['applications', 'Đơn của tôi'], ['requests', `Yêu cầu đặt lịch${pendingRequests ? ` (${pendingRequests})` : ''}`]] as const).map(([key, label]) => (
            <button
              key={key}
              role="tab"
              aria-selected={tab === key}
              onClick={() => setTab(key)}
              className={`px-3 py-1.5 rounded-lg text-xs font-bold ${tab === key ? 'bg-white shadow text-[#0037b0]' : 'text-gray-500'}`}
            >
              {label}
            </button>
          ))}
        </div>
      </div>

      {!kycVerified && (
        <div className="p-4 rounded-xl bg-amber-50 border border-amber-100 text-sm text-amber-900 flex flex-col sm:flex-row sm:items-center justify-between gap-3">
          <span className="flex gap-2"><ShieldAlert className="w-4 h-4 shrink-0 mt-0.5" />Bạn cần hoàn tất xác thực danh tính (KYC) trước khi ứng tuyển hoặc nhận lớp.</span>
          <button className={btnPrimary} onClick={onOpenProfile}>Nộp hồ sơ KYC</button>
        </div>
      )}

      {tab === 'posts' && <OpenPosts canApply={kycVerified} />}
      {tab === 'applications' && <MyApplications onOpenClasses={onOpenClasses} />}
      {tab === 'requests' && <IncomingRequests canAccept={kycVerified} onOpenClasses={onOpenClasses} />}
    </div>
  );
}

function OpenPosts({ canApply }: { canApply: boolean }) {
  const subjectsQuery = useQuery({ queryKey: ['catalog', 'subjects'], queryFn: () => catalogApi.subjects() });
  const [subjectId, setSubjectId] = useState<number | ''>('');
  const [mode, setMode] = useState('');
  const [search, setSearch] = useState('');
  const deferredSearch = useDeferredValue(search);
  const [applyingTo, setApplyingTo] = useState<PostDto | null>(null);

  const postsQuery = useQuery({
    queryKey: ['posts', 'browse', subjectId, mode, deferredSearch],
    queryFn: () => postsApi.browse({ subjectId: subjectId || undefined, mode: mode || undefined, search: deferredSearch || undefined, pageSize: 30 }),
  });

  return (
    <div className="space-y-4">
      <div className="grid gap-2 sm:grid-cols-[1fr_200px_160px]">
        <label className="relative">
          <Search className="w-4 h-4 text-gray-400 absolute left-3 top-1/2 -translate-y-1/2" />
          <input className={`${inputCls} pl-9`} placeholder="Tìm theo tiêu đề, mô tả..." value={search} onChange={(e) => setSearch(e.target.value)} aria-label="Tìm bài đăng" />
        </label>
        <select className={inputCls} value={subjectId} onChange={(e) => setSubjectId(e.target.value ? Number(e.target.value) : '')} aria-label="Môn học">
          <option value="">Tất cả môn</option>
          {subjectsQuery.data?.map((s) => <option key={s.id} value={s.id}>{s.name}</option>)}
        </select>
        <select className={inputCls} value={mode} onChange={(e) => setMode(e.target.value)} aria-label="Hình thức">
          <option value="">Mọi hình thức</option>
          <option value="Online">Online</option>
          <option value="Offline">Tại nhà</option>
        </select>
      </div>

      {postsQuery.isLoading ? <Loading /> : postsQuery.error ? <ErrorText error={postsQuery.error} /> : postsQuery.data!.items.length === 0 ? (
        <Empty title="Không có bài đăng phù hợp" hint="Thử bỏ bớt bộ lọc." />
      ) : (
        <div className="grid gap-4 md:grid-cols-2">
          {postsQuery.data!.items.map((p) => (
            <article key={p.id} className="bg-white border border-gray-100 rounded-2xl p-5 shadow-sm flex flex-col gap-3" data-post-id={p.id}>
              <div className="flex items-start justify-between gap-3">
                <div className="min-w-0">
                  <p className="text-[11px] font-bold text-[#0037b0] uppercase tracking-wide">{p.subjectName}</p>
                  <h3 className="font-display font-extrabold text-sm text-gray-900">{p.title}</h3>
                </div>
                <p className="font-display font-extrabold text-sm text-emerald-700 shrink-0">{p.preferredFee ? `${formatVnd(p.preferredFee)}/buổi` : 'Thoả thuận'}</p>
              </div>
              <p className="text-xs text-gray-600 line-clamp-3 whitespace-pre-wrap">{p.description}</p>
              <div className="flex flex-wrap gap-x-3 gap-y-1 text-[11px] text-gray-500">
                <span className="flex items-center gap-1"><Compass className="w-3.5 h-3.5" /> {teachingModeLabel[p.teachingMode]}</span>
                {p.scheduleNote && <span className="flex items-center gap-1"><Clock className="w-3.5 h-3.5" /> {p.scheduleNote}</span>}
                {p.address && <span className="flex items-center gap-1"><MapPin className="w-3.5 h-3.5" /> {p.address}</span>}
                {p.wantsTrial && <span className="flex items-center gap-1 text-violet-700"><Sparkles className="w-3.5 h-3.5" /> Học thử</span>}
              </div>
              <div className="flex items-center justify-between gap-2 pt-2 border-t border-gray-50">
                <span className="text-[11px] text-gray-400">{p.student.fullName} · {p.applicationCount} ứng viên · {formatDate(p.createdAt)}</span>
                {p.myApplicationStatus ? (
                  <Badge {...applicationStatusLabel[p.myApplicationStatus]} />
                ) : (
                  <button className={btnPrimary} disabled={!canApply} onClick={() => setApplyingTo(p)} title={canApply ? '' : 'Cần hoàn tất KYC'}>
                    <Send className="w-3.5 h-3.5" /> Ứng tuyển
                  </button>
                )}
              </div>
            </article>
          ))}
        </div>
      )}

      {applyingTo && <ApplyModal post={applyingTo} onClose={() => setApplyingTo(null)} />}
    </div>
  );
}

function ApplyModal({ post, onClose }: { post: PostDto; onClose: () => void }) {
  const queryClient = useQueryClient();
  const [message, setMessage] = useState('');
  const [fee, setFee] = useState(post.preferredFee?.toString() ?? '');
  const apply = useMutation({
    mutationFn: () => postsApi.apply(post.id, { message, proposedFee: fee ? Number(fee) : null }),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['posts'] });
      onClose();
    },
  });

  return (
    <Modal title={`Ứng tuyển: ${post.title}`} onClose={onClose}>
      <div className="space-y-4">
        <label className="block space-y-1">
          <span className="text-xs font-semibold text-gray-600">Lời nhắn cho học viên</span>
          <textarea className={`${inputCls} min-h-[100px]`} value={message} onChange={(e) => setMessage(e.target.value)}
            placeholder="Giới thiệu kinh nghiệm, phương pháp dạy... (SĐT/email sẽ bị ẩn)" />
        </label>
        <label className="block space-y-1">
          <span className="text-xs font-semibold text-gray-600">Học phí đề xuất (VNĐ / buổi)</span>
          <input type="number" min={10000} step={10000} className={inputCls} value={fee} onChange={(e) => setFee(e.target.value)} />
        </label>
        <ErrorText error={apply.error} />
        <div className="flex justify-end gap-2">
          <button className={btnGhost} onClick={onClose}>Huỷ</button>
          <button className={btnPrimary} disabled={apply.isPending} onClick={() => apply.mutate()}>Gửi ứng tuyển</button>
        </div>
      </div>
    </Modal>
  );
}

function MyApplications({ onOpenClasses }: { onOpenClasses: () => void }) {
  const queryClient = useQueryClient();
  const query = useQuery({ queryKey: ['posts', 'my-applications'], queryFn: postsApi.myApplications });
  const withdraw = useMutation({
    mutationFn: (postId: number) => postsApi.withdraw(postId),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['posts'] }),
    onError: (e) => alert((e as Error).message),
  });

  if (query.isLoading) return <Loading />;
  if (query.error) return <ErrorText error={query.error} />;
  if (query.data!.length === 0) return <Empty title="Bạn chưa ứng tuyển bài nào" />;

  return (
    <div className="space-y-3">
      {query.data!.map((a) => (
        <div key={a.applicationId} className="bg-white border border-gray-100 rounded-xl p-4 flex flex-col sm:flex-row sm:items-center justify-between gap-3">
          <div className="min-w-0">
            <p className="text-sm font-bold text-gray-900">{a.post.title}</p>
            <p className="text-[11px] text-gray-500">{a.post.subjectName} · {a.post.student.fullName} · ứng tuyển {formatDate(a.appliedAt)}</p>
          </div>
          <div className="flex items-center gap-2">
            <Badge {...applicationStatusLabel[a.status]} />
            {a.status === 'Pending' && <button className={btnDanger} onClick={() => withdraw.mutate(a.post.id)}>Rút đơn</button>}
            {a.status === 'Accepted' && <button className={btnPrimary} onClick={onOpenClasses}>Vào lớp</button>}
          </div>
        </div>
      ))}
    </div>
  );
}

function IncomingRequests({ canAccept, onOpenClasses }: { canAccept: boolean; onOpenClasses: () => void }) {
  const queryClient = useQueryClient();
  const query = useQuery({ queryKey: ['class-requests', 'mine'], queryFn: classRequestsApi.mine });
  const refresh = () => {
    void queryClient.invalidateQueries({ queryKey: ['class-requests'] });
    void queryClient.invalidateQueries({ queryKey: ['classes'] });
  };
  const accept = useMutation({ mutationFn: (id: number) => classRequestsApi.accept(id), onSuccess: refresh });
  const reject = useMutation({ mutationFn: ({ id, reason }: { id: number; reason?: string }) => classRequestsApi.reject(id, reason), onSuccess: refresh });

  if (query.isLoading) return <Loading />;
  if (query.error) return <ErrorText error={query.error} />;
  if (query.data!.length === 0) return <Empty title="Chưa có yêu cầu đặt lịch nào" hint="Học viên đặt lịch từ hồ sơ của bạn sẽ hiện ở đây." />;

  return (
    <div className="space-y-3">
      <ErrorText error={accept.error ?? reject.error} />
      {query.data!.map((r) => (
        <div key={r.id} className="bg-white border border-gray-100 rounded-xl p-4 flex flex-col sm:flex-row gap-3" data-request-id={r.id}>
          <img src={avatarOf(r.student.fullName, r.student.avatarUrl)} alt="" className="w-10 h-10 rounded-full object-cover" />
          <div className="flex-1 min-w-0 space-y-1">
            <p className="text-sm font-bold text-gray-900">{r.student.fullName} · {r.subjectName} {r.isTrial && <span className="text-violet-700 text-xs">· muốn học thử</span>}</p>
            <p className="text-[11px] text-gray-500">{teachingModeLabel[r.teachingMode]}{r.address ? ` · ${r.address}` : ''} · {formatVnd(r.proposedFee)}/buổi</p>
            {r.proposedSchedule && <p className="text-[11px] text-gray-500">Lịch mong muốn: {r.proposedSchedule}</p>}
            {r.message && <p className="text-xs text-gray-600 italic">"{r.message}"</p>}
          </div>
          <div className="flex sm:flex-col gap-2 shrink-0 items-end">
            {r.status === 'Pending' ? (
              <>
                <button className={btnPrimary} disabled={!canAccept || accept.isPending} onClick={() => accept.mutate(r.id)}>Nhận lớp</button>
                <button className={btnDanger} disabled={reject.isPending}
                  onClick={() => reject.mutate({ id: r.id, reason: prompt('Lý do từ chối (không bắt buộc):') ?? undefined })}>
                  Từ chối
                </button>
              </>
            ) : r.status === 'Accepted' ? (
              <button className={btnGhost} onClick={onOpenClasses}>Đã nhận — xem lớp</button>
            ) : (
              <Badge text={r.status === 'Rejected' ? 'Đã từ chối' : 'Học viên đã huỷ'} cls="bg-gray-100 text-gray-600" />
            )}
          </div>
        </div>
      ))}
    </div>
  );
}
