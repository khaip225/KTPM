import React, { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Flag, MessageSquareReply } from 'lucide-react';
import { reviewsApi } from '../../api/phase3';
import { Empty, ErrorText, Loading, Modal, btnGhost, btnPrimary, inputCls } from '../../components/ui';
import { ReviewCard, SummaryCard } from '../shared/ReviewParts';

/**
 * Gia sư: CHỈ xem đánh giá về chính mình (kể cả bài đang chờ duyệt / bị ẩn để biết trạng thái),
 * phản hồi công khai và báo cáo đánh giá sai sự thật (FR-RATE-03/05).
 */
export default function TutorReviewsPage() {
  const qc = useQueryClient();
  const query = useQuery({ queryKey: ['reviews', 'about-me'], queryFn: reviewsApi.aboutMe });
  const [replyTo, setReplyTo] = useState<number | null>(null);
  const [reportOf, setReportOf] = useState<number | null>(null);
  const [text, setText] = useState('');
  const done = () => { setReplyTo(null); setReportOf(null); setText(''); void qc.invalidateQueries({ queryKey: ['reviews'] }); };

  const reply = useMutation({ mutationFn: () => reviewsApi.reply(replyTo!, text), onSuccess: done });
  const report = useMutation({ mutationFn: () => reviewsApi.report(reportOf!, text), onSuccess: () => { done(); alert('Đã gửi báo cáo tới quản trị viên.'); } });

  return (
    <div className="space-y-5 text-left" id="tutor-reviews-page">
      <div>
        <h2 className="font-display font-black text-xl text-gray-900">Đánh giá của tôi</h2>
        <p className="text-xs text-gray-500 mt-1">Học viên đánh giá bạn theo 4 tiêu chí. Điểm trung bình ảnh hưởng thứ hạng gợi ý và huy hiệu uy tín.</p>
      </div>
      {query.isLoading && <Loading />}
      <ErrorText error={query.error} />
      {query.data && (
        <>
          <SummaryCard summary={query.data.summary} />
          {query.data.items.length === 0 && <Empty title="Bạn chưa có đánh giá" hint="Nhắc học viên đánh giá sau vài buổi học để tăng uy tín." />}
          <div className="space-y-3">
            {query.data.items.map((r) => (
              <ReviewCard key={r.id} r={r} showStatus footer={
                <div className="flex gap-3 pt-1">
                  {!r.tutorReply && r.status === 'Published' && (
                    <button className="text-[11px] font-bold text-[#0037b0] inline-flex items-center gap-1" onClick={() => setReplyTo(r.id)} data-testid="btn-reply-review">
                      <MessageSquareReply className="w-3.5 h-3.5" /> Phản hồi
                    </button>
                  )}
                  {r.status === 'Published' && (
                    <button className="text-[11px] text-gray-400 hover:text-red-600 inline-flex items-center gap-1" onClick={() => setReportOf(r.id)}>
                      <Flag className="w-3.5 h-3.5" /> Báo cáo
                    </button>
                  )}
                </div>
              } />
            ))}
          </div>
        </>
      )}

      {(replyTo || reportOf) && (
        <Modal title={replyTo ? 'Phản hồi đánh giá' : 'Báo cáo đánh giá sai sự thật'} onClose={() => { setReplyTo(null); setReportOf(null); }}>
          <textarea className={`${inputCls} min-h-24`} value={text} onChange={(e) => setText(e.target.value)} maxLength={1000}
            placeholder={replyTo ? 'Cảm ơn em đã góp ý…' : 'Mô tả lý do (sai sự thật, xúc phạm…)'} />
          <ErrorText error={reply.error ?? report.error} />
          <div className="flex justify-end gap-2 mt-3">
            <button className={btnGhost} onClick={() => { setReplyTo(null); setReportOf(null); }}>Huỷ</button>
            <button className={btnPrimary} disabled={!text.trim() || reply.isPending || report.isPending}
              onClick={() => (replyTo ? reply.mutate() : report.mutate())}>Gửi</button>
          </div>
        </Modal>
      )}
    </div>
  );
}
