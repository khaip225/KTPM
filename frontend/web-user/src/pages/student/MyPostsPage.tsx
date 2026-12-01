import React, { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { BadgeCheck, Clock, Compass, MapPin, PlusCircle, ShieldAlert, Sparkles, Star, Users, X } from 'lucide-react';
import { classRequestsApi, postsApi } from '../../api/services';
import type { PostDto } from '../../api/types';
import { applicationStatusLabel, postStatusLabel, teachingModeLabel } from '../../lib/adapters';
import { avatarOf, formatDate, formatVnd } from '../../lib/format';
import { Badge, btnDanger, btnGhost, btnPrimary, Empty, ErrorText, Loading, Modal } from '../../components/ui';

/** FR-POST-01 + BR-02: học viên quản lý bài đăng, xem ứng viên, chọn gia sư; theo dõi yêu cầu đặt lịch đã gửi. */
export default function MyPostsPage({ onCreate, onOpenClasses }: { onCreate: () => void; onOpenClasses: () => void }) {
  const queryClient = useQueryClient();
  const postsQuery = useQuery({ queryKey: ['posts', 'mine'], queryFn: postsApi.mine });
  const requestsQuery = useQuery({ queryKey: ['class-requests', 'mine'], queryFn: classRequestsApi.mine });
  const [openPost, setOpenPost] = useState<PostDto | null>(null);

  const closePost = useMutation({
    mutationFn: (id: number) => postsApi.close(id),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['posts', 'mine'] }),
    onError: (e) => alert((e as Error).message),
  });
  const cancelRequest = useMutation({
    mutationFn: (id: number) => classRequestsApi.cancel(id),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['class-requests', 'mine'] }),
    onError: (e) => alert((e as Error).message),
  });

  return (
    <div className="space-y-8 animate-in fade-in duration-200 text-left">
      <div className="flex flex-col sm:flex-row justify-between items-start sm:items-center gap-4 border-b border-gray-100 pb-5">
        <div>
          <h2 className="font-display font-black text-xl text-gray-900 tracking-tight">Yêu cầu tìm gia sư của tôi</h2>
          <p className="text-xs text-gray-500 mt-1">Bài đăng tự hết hạn sau 14 ngày nếu chưa có gia sư ứng tuyển.</p>
        </div>
        <button onClick={onCreate} className={btnPrimary} id="create-post-dashboard-btn">
          <PlusCircle className="w-4 h-4" /> Đăng tin tìm gia sư mới
        </button>
      </div>

      {postsQuery.isLoading ? (
        <Loading />
      ) : postsQuery.error ? (
        <ErrorText error={postsQuery.error} />
      ) : postsQuery.data!.length === 0 ? (
        <Empty title="Bạn chưa có bài đăng nào" hint="Đăng bài để các gia sư phù hợp chủ động ứng tuyển." />
      ) : (
        <div className="space-y-4">
          {postsQuery.data!.map((post) => {
            const status = postStatusLabel[post.status];
            return (
              <article key={post.id} className="bg-white border border-gray-100 rounded-2xl p-6 shadow-sm flex flex-col md:flex-row justify-between gap-6" data-post-id={post.id}>
                <div className="space-y-3 flex-1 min-w-0">
                  <div className="flex flex-wrap items-center gap-2">
                    <Badge {...status} />
                    <span className="text-[10px] text-gray-400 font-medium">Đăng {formatDate(post.createdAt)} · hết hạn {formatDate(post.expiresAt)}</span>
                  </div>
                  <div>
                    <h3 className="font-display font-extrabold text-base text-gray-900">{post.title}</h3>
                    <p className="text-xs font-semibold text-[#0037b0] uppercase tracking-wide mt-0.5">{post.subjectName}</p>
                  </div>
                  <p className="text-xs text-gray-600 leading-relaxed whitespace-pre-wrap break-words">{post.description}</p>
                  <div className="flex flex-wrap gap-x-4 gap-y-1 text-xs text-gray-500">
                    {post.scheduleNote && <span className="flex items-center gap-1"><Clock className="w-3.5 h-3.5" /> {post.scheduleNote}</span>}
                    <span className="flex items-center gap-1"><Compass className="w-3.5 h-3.5" /> {teachingModeLabel[post.teachingMode]}</span>
                    {post.address && <span className="flex items-center gap-1"><MapPin className="w-3.5 h-3.5" /> {post.address}</span>}
                    {post.wantsTrial && <span className="flex items-center gap-1 text-violet-700"><Sparkles className="w-3.5 h-3.5" /> Muốn học thử</span>}
                  </div>
                  {post.status === 'PendingReview' && post.moderationNote && (
                    <p className="text-[11px] text-amber-800 bg-amber-50 border border-amber-100 rounded-lg p-2 flex gap-1.5">
                      <ShieldAlert className="w-3.5 h-3.5 shrink-0 mt-0.5" /> {post.moderationNote}
                    </p>
                  )}
                  {post.matchedTutor && (
                    <p className="text-xs text-blue-800 font-semibold">Đã chọn gia sư: {post.matchedTutor.fullName}</p>
                  )}
                </div>

                <div className="shrink-0 flex md:flex-col justify-between items-end gap-4 border-t md:border-t-0 md:border-l border-gray-100 pt-4 md:pt-0 md:pl-6">
                  <div className="text-left md:text-right">
                    <p className="text-[10px] text-gray-400 font-bold uppercase tracking-wider">Học phí mong muốn</p>
                    <p className="font-display font-extrabold text-[#0037b0] text-sm">{post.preferredFee ? `${formatVnd(post.preferredFee)}/buổi` : 'Thoả thuận'}</p>
                  </div>
                  <div className="text-left md:text-right">
                    <p className="text-[10px] text-gray-400 font-bold uppercase tracking-wider">Ứng viên</p>
                    <p className="font-display font-extrabold text-gray-900 text-sm">{post.applicationCount} gia sư</p>
                  </div>
                  <div className="flex gap-2">
                    {(post.status === 'Open' || post.status === 'PendingReview') && (
                      <button
                        onClick={() => confirm('Đóng bài đăng này? Các ứng viên đang chờ sẽ bị từ chối.') && closePost.mutate(post.id)}
                        className="p-2 border border-gray-200 hover:bg-red-50 hover:border-red-300 text-gray-400 hover:text-red-600 rounded-xl"
                        title="Đóng bài đăng"
                        aria-label="Đóng bài đăng"
                      >
                        <X className="w-4 h-4" />
                      </button>
                    )}
                    <button onClick={() => setOpenPost(post)} className={btnGhost}>
                      <Users className="w-4 h-4" /> Ứng viên & gợi ý
                    </button>
                  </div>
                </div>
              </article>
            );
          })}
        </div>
      )}

      <section className="space-y-3">
        <h3 className="font-display font-bold text-base text-gray-900">Yêu cầu đặt lịch đã gửi</h3>
        {requestsQuery.isLoading ? (
          <Loading />
        ) : requestsQuery.data && requestsQuery.data.length > 0 ? (
          <div className="grid gap-3 md:grid-cols-2">
            {requestsQuery.data.map((r) => (
              <div key={r.id} className="bg-white border border-gray-100 rounded-xl p-4 flex gap-3 items-start">
                <img src={avatarOf(r.tutor.fullName, r.tutor.avatarUrl)} alt="" className="w-10 h-10 rounded-full object-cover" />
                <div className="flex-1 min-w-0 space-y-1">
                  <p className="text-sm font-bold text-gray-900">{r.tutor.fullName} · {r.subjectName}</p>
                  <p className="text-[11px] text-gray-500">
                    {r.isTrial ? 'Học thử · ' : ''}{teachingModeLabel[r.teachingMode]} · {formatVnd(r.proposedFee)}/buổi · gửi {formatDate(r.createdAt)}
                  </p>
                  <Badge
                    text={{ Pending: 'Chờ gia sư phản hồi', Accepted: 'Đã chấp nhận — xem Lớp học', Rejected: 'Bị từ chối', Cancelled: 'Đã huỷ' }[r.status]}
                    cls={{ Pending: 'bg-amber-50 text-amber-800', Accepted: 'bg-emerald-50 text-emerald-800', Rejected: 'bg-gray-100 text-gray-600', Cancelled: 'bg-gray-100 text-gray-600' }[r.status]}
                  />
                  {r.rejectReason && <p className="text-[11px] text-gray-500">Lý do: {r.rejectReason}</p>}
                </div>
                {r.status === 'Pending' && (
                  <button onClick={() => cancelRequest.mutate(r.id)} className="text-[11px] font-bold text-red-600 hover:underline">Huỷ</button>
                )}
                {r.status === 'Accepted' && (
                  <button onClick={onOpenClasses} className="text-[11px] font-bold text-[#0037b0] hover:underline">Lớp học</button>
                )}
              </div>
            ))}
          </div>
        ) : (
          <p className="text-xs text-gray-400">Chưa gửi yêu cầu nào. Chọn một gia sư ở trang chủ và bấm "Đặt lịch".</p>
        )}
      </section>

      {openPost && <ApplicantsModal post={openPost} onClose={() => setOpenPost(null)} onOpenClasses={onOpenClasses} />}
    </div>
  );
}

/** Danh sách gia sư ứng tuyển + gợi ý gia sư phù hợp nhất (auto-ranking FR-MATCH-02). */
function ApplicantsModal({ post, onClose, onOpenClasses }: { post: PostDto; onClose: () => void; onOpenClasses: () => void }) {
  const queryClient = useQueryClient();
  const detailQuery = useQuery({ queryKey: ['posts', post.id], queryFn: () => postsApi.detail(post.id) });
  const recommendedQuery = useQuery({
    queryKey: ['posts', post.id, 'recommended'],
    queryFn: () => postsApi.recommended(post.id, 3),
    enabled: post.status === 'Open',
  });

  const refresh = () => {
    void queryClient.invalidateQueries({ queryKey: ['posts'] });
    void queryClient.invalidateQueries({ queryKey: ['classes'] });
  };
  const accept = useMutation({
    mutationFn: (applicationId: number) => postsApi.accept(post.id, applicationId),
    onSuccess: refresh,
  });
  const reject = useMutation({ mutationFn: (applicationId: number) => postsApi.reject(post.id, applicationId), onSuccess: refresh });

  const detail = detailQuery.data;
  const isOpen = detail?.post.status === 'Open';

  return (
    <Modal title={`Ứng viên — ${post.title}`} onClose={onClose} wide>
      {detailQuery.isLoading ? (
        <Loading />
      ) : (
        <div className="space-y-6">
          {accept.isSuccess && (
            <div className="p-4 rounded-xl bg-emerald-50 border border-emerald-100 text-sm text-emerald-900 flex flex-col sm:flex-row sm:items-center justify-between gap-3">
              <span><BadgeCheck className="w-4 h-4 inline mr-1" />Đã chọn gia sư! Lớp học đã được tạo{post.wantsTrial ? ' ở trạng thái học thử' : ''}.</span>
              <button onClick={onOpenClasses} className={btnPrimary}>Xem lớp học</button>
            </div>
          )}
          <ErrorText error={accept.error ?? reject.error} />

          <section className="space-y-3">
            <h3 className="text-sm font-bold text-gray-800">Gia sư đã ứng tuyển ({detail?.applications.length ?? 0})</h3>
            {detail && detail.applications.length === 0 && <p className="text-xs text-gray-400">Chưa có gia sư nào ứng tuyển.</p>}
            {detail?.applications.map((a) => (
              <div key={a.id} className="border border-gray-100 rounded-xl p-4 flex flex-col sm:flex-row gap-4" data-applicant={a.tutorUserId}>
                <img src={avatarOf(a.fullName, a.avatarUrl)} alt="" className="w-12 h-12 rounded-full object-cover" />
                <div className="flex-1 space-y-1 min-w-0">
                  <p className="font-bold text-sm text-gray-900 flex items-center gap-1.5">
                    {a.fullName} {a.trustedBadge && <BadgeCheck className="w-4 h-4 text-[#0037b0]" aria-label="Đã xác thực" />}
                  </p>
                  <p className="text-[11px] text-gray-500 flex items-center gap-2">
                    <span className="flex items-center gap-0.5"><Star className="w-3 h-3 fill-orange-400 text-orange-400" /> {a.ratingAvg.toFixed(1)} ({a.totalReviews})</span>
                    · {a.experienceYears} năm KN · đề xuất {formatVnd(a.proposedFee ?? a.teachingFee)}/buổi
                  </p>
                  {a.message && <p className="text-xs text-gray-600 italic">"{a.message}"</p>}
                  <Badge {...applicationStatusLabel[a.status]} />
                </div>
                {isOpen && a.status === 'Pending' && (
                  <div className="flex sm:flex-col gap-2 shrink-0">
                    <button
                      onClick={() => confirm(`Chọn ${a.fullName}? Các ứng viên khác sẽ tự động bị từ chối.`) && accept.mutate(a.id)}
                      disabled={accept.isPending}
                      className={btnPrimary}
                    >
                      Chọn gia sư này
                    </button>
                    <button onClick={() => reject.mutate(a.id)} disabled={reject.isPending} className={btnDanger}>Từ chối</button>
                  </div>
                )}
              </div>
            ))}
          </section>

          {isOpen && (
            <section className="space-y-3">
              <h3 className="text-sm font-bold text-gray-800 flex items-center gap-1.5">
                <Sparkles className="w-4 h-4 text-violet-600" /> Gợi ý gia sư phù hợp nhất (chấm điểm theo khoảng cách, đánh giá, học phí...)
              </h3>
              {recommendedQuery.isLoading && <Loading />}
              <div className="grid gap-3 sm:grid-cols-3">
                {recommendedQuery.data?.map((t) => (
                  <div key={t.userId} className="border border-violet-100 bg-violet-50/40 rounded-xl p-3 space-y-1">
                    <div className="flex items-center gap-2">
                      <img src={avatarOf(t.fullName, t.avatarUrl)} alt="" className="w-8 h-8 rounded-full object-cover" />
                      <p className="text-xs font-bold text-gray-900 truncate">{t.fullName}</p>
                    </div>
                    <p className="text-[11px] text-gray-500">{formatVnd(t.teachingFee)}/buổi · ⭐ {t.ratingAvg.toFixed(1)}</p>
                    <p className="text-[11px] font-bold text-violet-800">Điểm phù hợp: {t.matchScore.toFixed(0)}/100</p>
                  </div>
                ))}
              </div>
              <p className="text-[11px] text-gray-400">Gợi ý để tham khảo — gia sư cần chủ động ứng tuyển, hoặc bạn đặt lịch trực tiếp từ trang chủ.</p>
            </section>
          )}
        </div>
      )}
    </Modal>
  );
}
