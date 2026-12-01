import React from 'react';
import { Star } from 'lucide-react';
import type { ReviewDto, ReviewSummary } from '../../api/phase3';
import { avatarOf } from '../../lib/format';
import { Badge } from '../../components/ui';

export const CRITERIA: { key: 'expertise' | 'method' | 'attitude' | 'punctuality'; label: string }[] = [
  { key: 'expertise', label: 'Chuyên môn' },
  { key: 'method', label: 'Phương pháp' },
  { key: 'attitude', label: 'Thái độ' },
  { key: 'punctuality', label: 'Đúng giờ' },
];

export const REVIEW_STATUS: Record<string, { text: string; cls: string }> = {
  Published: { text: 'Đang hiển thị', cls: 'bg-emerald-50 text-emerald-700' },
  PendingReview: { text: 'Chờ kiểm duyệt', cls: 'bg-amber-50 text-amber-700' },
  Hidden: { text: 'Đã ẩn', cls: 'bg-gray-100 text-gray-600' },
};

export function Stars({ value, size = 'w-3.5 h-3.5' }: { value: number; size?: string }) {
  return (
    <span className="inline-flex gap-0.5" aria-label={`${value} sao`}>
      {[1, 2, 3, 4, 5].map((i) => (
        <Star key={i} className={`${size} ${i <= Math.round(value) ? 'text-amber-500 fill-amber-500' : 'text-gray-300'}`} />
      ))}
    </span>
  );
}

export function StarInput({ value, onChange, label }: { value: number; onChange: (v: number) => void; label: string }) {
  return (
    <div className="flex items-center justify-between gap-3">
      <span className="text-xs font-bold text-gray-700">{label}</span>
      <span className="inline-flex gap-1">
        {[1, 2, 3, 4, 5].map((i) => (
          <button type="button" key={i} onClick={() => onChange(i)} aria-label={`${label} ${i} sao`} data-testid={`star-${label}-${i}`}>
            <Star className={`w-6 h-6 transition-transform hover:scale-110 ${i <= value ? 'text-amber-500 fill-amber-500' : 'text-gray-300'}`} />
          </button>
        ))}
      </span>
    </div>
  );
}

export function SummaryCard({ summary }: { summary: ReviewSummary }) {
  return (
    <div className="bg-white rounded-2xl border border-gray-100 p-5 grid md:grid-cols-3 gap-5 items-center" data-testid="review-summary">
      <div className="text-center">
        <p className="font-display font-black text-4xl text-gray-900">{summary.average.toFixed(1)}</p>
        <Stars value={summary.average} size="w-4 h-4" />
        <p className="text-xs text-gray-500 mt-1">{summary.total} đánh giá</p>
      </div>
      <div className="space-y-1.5">
        {[5, 4, 3, 2, 1].map((star) => {
          const count = summary.distribution[String(star)] ?? 0;
          const pct = summary.total ? (count / summary.total) * 100 : 0;
          return (
            <div key={star} className="flex items-center gap-2 text-[11px] text-gray-500">
              <span className="w-6">{star}★</span>
              <div className="flex-1 h-2 bg-gray-100 rounded-full overflow-hidden"><div className="h-full bg-amber-400" style={{ width: `${pct}%` }} /></div>
              <span className="w-5 text-right">{count}</span>
            </div>
          );
        })}
      </div>
      <div className="space-y-1.5">
        {CRITERIA.map((c) => (
          <div key={c.key} className="flex justify-between text-xs">
            <span className="text-gray-600">{c.label}</span>
            <span className="font-bold text-gray-900">{(summary[c.key] as number).toFixed(1)}</span>
          </div>
        ))}
      </div>
    </div>
  );
}

export function ReviewCard({ r, showStatus, footer }: { r: ReviewDto; showStatus?: boolean; footer?: React.ReactNode }) {
  return (
    <div className="bg-white border border-gray-100 rounded-2xl p-4 space-y-2" data-testid="review-card">
      <div className="flex justify-between gap-3">
        <div className="flex items-center gap-2.5">
          <img src={avatarOf(r.studentName, r.studentAvatarUrl)} alt="" className="w-9 h-9 rounded-full" />
          <div>
            <p className="text-sm font-bold text-gray-900">{r.studentName}</p>
            <p className="text-[10px] text-gray-400">{new Date(r.createdAt).toLocaleDateString('vi-VN')} · gia sư {r.tutorName}</p>
          </div>
        </div>
        <div className="text-right space-y-1">
          <div className="flex items-center gap-1 justify-end"><Stars value={r.rating} /><span className="text-xs font-bold">{r.rating.toFixed(1)}</span></div>
          {showStatus && <Badge {...REVIEW_STATUS[r.status]} />}
        </div>
      </div>
      <div className="flex flex-wrap gap-2 text-[10px] text-gray-500">
        {CRITERIA.map((c) => <span key={c.key} className="bg-gray-50 px-2 py-0.5 rounded-lg">{c.label}: {r[c.key]}★</span>)}
      </div>
      {r.content && <p className="text-sm text-gray-700 whitespace-pre-wrap">{r.content}</p>}
      {showStatus && r.flagReason && r.status !== 'Published' && <p className="text-[11px] text-amber-700">Lý do kiểm duyệt: {r.flagReason}</p>}
      {r.tutorReply && (
        <div className="bg-blue-50/60 border border-blue-100 rounded-xl p-3 text-xs text-gray-700">
          <span className="font-bold text-[#0037b0]">Phản hồi của gia sư: </span>{r.tutorReply}
        </div>
      )}
      {footer}
    </div>
  );
}
