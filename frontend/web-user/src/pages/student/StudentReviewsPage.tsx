import React, { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ArrowLeft, PenLine, Star } from 'lucide-react';
import { reviewsApi, type EligibleClassDto } from '../../api/phase3';
import { avatarOf } from '../../lib/format';
import { Empty, ErrorText, Loading, Modal, btnGhost, btnPrimary, inputCls } from '../../components/ui';
import { CRITERIA, ReviewCard, StarInput, SummaryCard } from '../shared/ReviewParts';

/**
 * Học viên: đánh giá gia sư đã/đang dạy mình (FR-RATE-01/02) + xem đánh giá của một gia sư bất kỳ.
 * `viewTutorId` ≠ null → hiển thị trang đánh giá công khai của gia sư đó.
 */
export default function StudentReviewsPage({ viewTutorId, onCloseTutor }: { viewTutorId: number | null; onCloseTutor: () => void }) {
  if (viewTutorId) return <TutorPublicReviews tutorId={viewTutorId} onBack={onCloseTutor} />;
  return <MyReviews />;
}

function MyReviews() {
  const eligible = useQuery({ queryKey: ['reviews', 'eligible'], queryFn: reviewsApi.eligible });
  const mine = useQuery({ queryKey: ['reviews', 'mine'], queryFn: reviewsApi.mine });
  const [writing, setWriting] = useState<EligibleClassDto | null>(null);

  return (
    <div className="space-y-8 text-left" id="student-reviews-page">
      <div>
        <h2 className="font-display font-black text-xl text-gray-900">Đánh giá gia sư</h2>
        <p className="text-xs text-gray-500 mt-1">Chỉ đánh giá được gia sư đã/đang dạy bạn (lớp học chính thức). Có thể ẩn danh.</p>
      </div>

      <section className="space-y-3">
        <h3 className="font-display font-bold text-sm text-gray-900">Lớp chờ bạn đánh giá</h3>
        {eligible.isLoading && <Loading />}
        <ErrorText error={eligible.error} />
        {!eligible.isLoading && (eligible.data ?? []).length === 0 && (
          <Empty title="Không có lớp nào cần đánh giá" hint="Sau khi xác nhận học chính thức, lớp sẽ xuất hiện ở đây." />
        )}
        <div className="grid md:grid-cols-2 gap-3">
          {(eligible.data ?? []).map((c) => (
            <div key={c.classId} className="bg-white border border-gray-100 rounded-2xl p-4 flex items-center gap-3" data-testid="eligible-class">
              <img src={avatarOf(c.tutorName, c.tutorAvatarUrl)} alt="" className="w-11 h-11 rounded-full" />
              <div className="flex-1 min-w-0">
                <p className="font-bold text-sm text-gray-900 truncate">{c.tutorName}</p>
                <p className="text-[11px] text-gray-500">{c.subjectName} · lớp #{c.classId} · {c.classStatus === 'Completed' ? 'đã kết thúc' : 'đang học'}</p>
              </div>
              <button className={btnPrimary} onClick={() => setWriting(c)} data-testid="btn-write-review"><PenLine className="w-4 h-4" /> Đánh giá</button>
            </div>
          ))}
        </div>
      </section>

      <section className="space-y-3">
        <h3 className="font-display font-bold text-sm text-gray-900">Đánh giá bạn đã viết</h3>
        {mine.isLoading && <Loading />}
        {!mine.isLoading && (mine.data ?? []).length === 0 && <p className="text-xs text-gray-500">Bạn chưa viết đánh giá nào.</p>}
        <div className="space-y-3">
          {(mine.data ?? []).map((r) => <ReviewCard key={r.id} r={r} showStatus />)}
        </div>
      </section>

      {writing && <WriteReviewModal target={writing} onClose={() => setWriting(null)} />}
    </div>
  );
}

function WriteReviewModal({ target, onClose }: { target: EligibleClassDto; onClose: () => void }) {
  const qc = useQueryClient();
  const [scores, setScores] = useState({ expertise: 5, method: 5, attitude: 5, punctuality: 5 });
  const [content, setContent] = useState('');
  const [anonymous, setAnonymous] = useState(false);
  const write = useMutation({
    mutationFn: () => reviewsApi.write({ classId: target.classId, ...scores, content: content.trim() || null, isAnonymous: anonymous }),
    onSuccess: (review) => {
      void qc.invalidateQueries({ queryKey: ['reviews'] });
      if (review.status === 'PendingReview')
        alert('Đánh giá của bạn đang chờ kiểm duyệt (nội dung có dấu hiệu cần xem xét). Cảm ơn bạn!');
      onClose();
    },
  });

  const avg = (scores.expertise + scores.method + scores.attitude + scores.punctuality) / 4;
  return (
    <Modal title={`Đánh giá ${target.tutorName}`} onClose={onClose}>
      <form className="space-y-4" onSubmit={(e) => { e.preventDefault(); write.mutate(); }} id="review-form">
        <div className="space-y-2.5 bg-gray-50 rounded-xl p-4">
          {CRITERIA.map((c) => (
            <StarInput key={c.key} label={c.label} value={scores[c.key]} onChange={(v) => setScores({ ...scores, [c.key]: v })} />
          ))}
          <p className="text-right text-xs font-bold text-gray-700 flex items-center justify-end gap-1">
            Điểm tổng: {avg.toFixed(2)} <Star className="w-3.5 h-3.5 text-amber-500 fill-amber-500" />
          </p>
        </div>
        <textarea className={`${inputCls} min-h-24`} placeholder="Chia sẻ trải nghiệm học tập (không ghi SĐT/email)…" value={content} onChange={(e) => setContent(e.target.value)} maxLength={1000} name="content" />
        <label className="flex items-center gap-2 text-xs text-gray-700">
          <input type="checkbox" checked={anonymous} onChange={(e) => setAnonymous(e.target.checked)} name="anonymous" /> Đánh giá ẩn danh (gia sư và người khác không thấy tên bạn)
        </label>
        <ErrorText error={write.error} />
        <div className="flex justify-end gap-2">
          <button type="button" className={btnGhost} onClick={onClose}>Huỷ</button>
          <button className={btnPrimary} disabled={write.isPending} id="btn-submit-review">Gửi đánh giá</button>
        </div>
      </form>
    </Modal>
  );
}

function TutorPublicReviews({ tutorId, onBack }: { tutorId: number; onBack: () => void }) {
  const query = useQuery({ queryKey: ['reviews', 'tutor', tutorId], queryFn: () => reviewsApi.ofTutor(tutorId) });
  const [reporting, setReporting] = useState<number | null>(null);
  const [reason, setReason] = useState('');
  const report = useMutation({
    mutationFn: () => reviewsApi.report(reporting!, reason),
    onSuccess: () => { setReporting(null); setReason(''); alert('Đã gửi báo cáo tới quản trị viên.'); },
  });

  return (
    <div className="space-y-5 text-left" id="tutor-public-reviews">
      <button onClick={onBack} className="text-xs font-bold text-gray-500 inline-flex items-center gap-1 hover:text-[#0037b0]"><ArrowLeft className="w-4 h-4" /> Quay lại</button>
      {query.isLoading && <Loading />}
      <ErrorText error={query.error} />
      {query.data && (
        <>
          <h2 className="font-display font-black text-xl text-gray-900">Đánh giá về gia sư {query.data.items[0]?.tutorName ?? ''}</h2>
          <SummaryCard summary={query.data.summary} />
          {query.data.items.length === 0 && <Empty title="Gia sư chưa có đánh giá" />}
          <div className="space-y-3">
            {query.data.items.map((r) => (
              <ReviewCard key={r.id} r={r} footer={
                <button className="text-[11px] text-gray-400 hover:text-red-600" onClick={() => setReporting(r.id)}>Báo cáo đánh giá</button>
              } />
            ))}
          </div>
        </>
      )}
      {reporting && (
        <Modal title="Báo cáo đánh giá" onClose={() => setReporting(null)}>
          <textarea className={`${inputCls} min-h-20`} value={reason} onChange={(e) => setReason(e.target.value)} placeholder="Lý do (sai sự thật, xúc phạm…)" />
          <ErrorText error={report.error} />
          <div className="flex justify-end gap-2 mt-3">
            <button className={btnGhost} onClick={() => setReporting(null)}>Huỷ</button>
            <button className={btnPrimary} disabled={!reason.trim() || report.isPending} onClick={() => report.mutate()}>Gửi báo cáo</button>
          </div>
        </Modal>
      )}
    </div>
  );
}
