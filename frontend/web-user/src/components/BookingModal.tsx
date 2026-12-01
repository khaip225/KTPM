/**
 * @license
 * SPDX-License-Identifier: Apache-2.0
 */

import React, { useState } from 'react';
import { Tutor } from '../types';
import { X, Calendar as CalendarIcon, Clock, Video, MapPin, Send, AlertTriangle, LoaderCircle, Sparkles } from 'lucide-react';

export interface BookingData {
  subjectId: number;
  date: string;
  startTime: string;
  method: 'online' | 'offline';
  address?: string;
  notes?: string;
  isTrial: boolean;
}

interface BookingModalProps {
  tutor: Tutor;
  onClose: () => void;
  /** Gửi yêu cầu đặt lịch lên server (POST /class-requests). Ném lỗi nếu thất bại. */
  onSubmit: (bookingData: BookingData) => Promise<void>;
}

/** Học viên gửi yêu cầu đặt lịch / học thử trực tiếp tới gia sư — gia sư sẽ Chấp nhận hoặc Từ chối (FR-MATCH-03). */
export default function BookingModal({ tutor, onClose, onSubmit }: BookingModalProps) {
  const subjects = tutor.subjectOptions ?? [];
  const canOnline = tutor.teachingMode !== 'Offline';
  const canOffline = tutor.teachingMode !== 'Online';

  const [subjectId, setSubjectId] = useState<number>(subjects[0]?.id ?? 0);
  const [date, setDate] = useState('');
  const [startTime, setStartTime] = useState('');
  const [method, setMethod] = useState<'online' | 'offline'>(canOnline ? 'online' : 'offline');
  const [address, setAddress] = useState('');
  const [notes, setNotes] = useState('');
  const [isTrial, setIsTrial] = useState(true);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string>();
  const [submitted, setSubmitted] = useState(false);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!date || !startTime) {
      setError('Vui lòng chọn ngày và giờ bắt đầu mong muốn.');
      return;
    }
    setError(undefined);
    setSubmitting(true);
    try {
      await onSubmit({
        subjectId,
        date,
        startTime,
        method,
        address: method === 'offline' ? address : undefined,
        notes,
        isTrial,
      });
      setSubmitted(true);
    } catch (err) {
      setError((err as Error).message);
    } finally {
      setSubmitting(false);
    }
  };

  if (submitted) {
    return (
      <div className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-black/45 backdrop-blur-md">
        <div className="bg-white w-full max-w-md rounded-2xl p-6 shadow-xl text-center space-y-4 animate-float">
          <div className="w-16 h-16 bg-green-100 text-green-700 rounded-full flex items-center justify-center mx-auto">
            <Send className="w-8 h-8" />
          </div>
          <div>
            <h3 className="font-display text-xl font-bold text-gray-900">Gửi yêu cầu thành công!</h3>
            <p className="text-gray-500 text-sm mt-2">
              Yêu cầu của bạn đã được chuyển đến gia sư <strong>{tutor.name}</strong>. Khi gia sư chấp nhận, lớp học sẽ xuất hiện
              trong mục <strong>Lớp học</strong>.
            </p>
          </div>
          <button
            onClick={onClose}
            className="w-full bg-[#0037b0] text-white py-3 rounded-xl font-semibold shadow-md active:scale-95 transition-transform"
          >
            Đóng
          </button>
        </div>
      </div>
    );
  }

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-black/45 backdrop-blur-sm overflow-y-auto">
      <div className="bg-white w-full max-w-lg rounded-2xl p-6 shadow-2xl relative animate-in fade-in zoom-in duration-200 my-8">
        <button
          onClick={onClose}
          className="absolute top-4 right-4 p-2 rounded-full hover:bg-gray-100 transition-colors"
          aria-label="Đóng"
        >
          <X className="w-5 h-5 text-gray-400" />
        </button>

        <div className="text-center mb-6">
          <h2 className="font-display text-xl font-bold text-gray-900">Gửi yêu cầu đặt lịch</h2>
          <p className="text-gray-500 text-xs mt-1">Điền thông tin để thống nhất lịch học đầu tiên với gia sư.</p>
        </div>

        {/* Tutor Mini Card */}
        <div className="bg-gray-50 border border-gray-100 rounded-xl p-4 flex items-center gap-4 mb-6">
          <div className="w-14 h-14 rounded-full overflow-hidden border border-gray-200 flex-shrink-0">
            <img src={tutor.avatar} alt={tutor.name} className="w-full h-full object-cover" />
          </div>
          <div className="flex-1 min-w-0">
            <h4 className="font-display font-bold text-gray-900 text-sm truncate">{tutor.name}</h4>
            <p className="text-xs text-gray-500 truncate mt-0.5">{tutor.subject}</p>
          </div>
          <div className="text-right">
            <p className="text-[#0037b0] font-bold text-sm font-sans">{tutor.price.toLocaleString('vi-VN')}đ/buổi</p>
            <p className="text-[10px] text-gray-400">Học thử: tối đa 2 buổi</p>
          </div>
        </div>

        <form onSubmit={handleSubmit} className="space-y-4">
          {error && (
            <div role="alert" className="p-3 rounded-xl bg-red-50 border border-red-100 text-red-700 text-xs font-semibold">
              {error}
            </div>
          )}

          <div className="space-y-1">
            <label className="block text-xs font-semibold text-gray-700" htmlFor="booking-subject">Môn học</label>
            <select
              id="booking-subject"
              value={subjectId}
              onChange={(e) => setSubjectId(Number(e.target.value))}
              className="w-full px-4 py-2.5 bg-gray-50 border border-gray-200 rounded-xl text-sm focus:border-[#0037b0] focus:ring-4 focus:ring-blue-100 outline-none"
              required
            >
              {subjects.map((s) => (
                <option key={s.id} value={s.id}>{s.name}</option>
              ))}
            </select>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
            <div className="space-y-1">
              <label className="block text-xs font-semibold text-gray-700">Ngày mong muốn</label>
              <div className="relative flex items-center">
                <CalendarIcon className="absolute left-3 w-4 h-4 text-gray-400 pointer-events-none" />
                <input
                  type="date"
                  value={date}
                  min={new Date().toISOString().slice(0, 10)}
                  onChange={(e) => setDate(e.target.value)}
                  className="w-full pl-10 pr-3 py-2.5 bg-gray-50 border border-gray-200 rounded-xl text-sm focus:border-[#0037b0] focus:ring-4 focus:ring-blue-100 outline-none transition-all"
                  required
                />
              </div>
            </div>

            <div className="space-y-1">
              <label className="block text-xs font-semibold text-gray-700">Thời gian bắt đầu</label>
              <div className="relative flex items-center">
                <Clock className="absolute left-3 w-4 h-4 text-gray-400 pointer-events-none" />
                <input
                  type="time"
                  value={startTime}
                  onChange={(e) => setStartTime(e.target.value)}
                  className="w-full pl-10 pr-3 py-2.5 bg-gray-50 border border-gray-200 rounded-xl text-sm focus:border-[#0037b0] focus:ring-4 focus:ring-blue-100 outline-none transition-all"
                  required
                />
              </div>
            </div>
          </div>

          <div className="space-y-2">
            <label className="block text-xs font-semibold text-gray-700">Hình thức học</label>
            <div className="grid grid-cols-2 gap-3">
              <button
                type="button"
                disabled={!canOnline}
                onClick={() => setMethod('online')}
                className={`py-3 rounded-xl border flex flex-col items-center justify-center gap-1.5 transition-all text-xs font-semibold disabled:opacity-40 disabled:cursor-not-allowed ${
                  method === 'online' ? 'border-[#0037b0] bg-blue-50/50 text-[#0037b0]' : 'border-gray-200 hover:bg-gray-50 text-gray-600'
                }`}
              >
                <Video className="w-4 h-4" />
                Học trực tuyến (Online)
              </button>
              <button
                type="button"
                disabled={!canOffline}
                onClick={() => setMethod('offline')}
                className={`py-3 rounded-xl border flex flex-col items-center justify-center gap-1.5 transition-all text-xs font-semibold disabled:opacity-40 disabled:cursor-not-allowed ${
                  method === 'offline' ? 'border-[#0037b0] bg-blue-50/50 text-[#0037b0]' : 'border-gray-200 hover:bg-gray-50 text-gray-600'
                }`}
              >
                <MapPin className="w-4 h-4" />
                Tại địa chỉ của tôi
              </button>
            </div>
          </div>

          {method === 'offline' && (
            <div className="space-y-1 animate-in slide-in-from-top-2 duration-150">
              <label className="block text-xs font-semibold text-gray-700">Địa chỉ cụ thể</label>
              <input
                type="text"
                placeholder="Nhập số nhà, tên đường, quận/huyện..."
                value={address}
                onChange={(e) => setAddress(e.target.value)}
                className="w-full px-4 py-2.5 bg-gray-50 border border-gray-200 rounded-xl text-sm focus:border-[#0037b0] focus:ring-4 focus:ring-blue-100 outline-none transition-all"
                required
              />
            </div>
          )}

          <label className="flex items-start gap-3 p-3 rounded-xl border border-violet-100 bg-violet-50/50 cursor-pointer">
            <input
              type="checkbox"
              checked={isTrial}
              onChange={(e) => setIsTrial(e.target.checked)}
              className="mt-0.5 w-4 h-4 accent-[#0037b0]"
            />
            <span className="text-xs text-violet-900">
              <span className="font-bold flex items-center gap-1"><Sparkles className="w-3.5 h-3.5" /> Học thử trước (1–2 buổi)</span>
              Sau buổi học thử, bạn quyết định học chính thức hoặc dừng lại.
            </span>
          </label>

          <div className="space-y-1">
            <label className="block text-xs font-semibold text-gray-700">Ghi chú cho gia sư</label>
            <textarea
              placeholder="Mô tả mức học lực hiện tại hoặc yêu cầu đặc biệt..."
              rows={3}
              value={notes}
              onChange={(e) => setNotes(e.target.value)}
              className="w-full px-4 py-2.5 bg-gray-50 border border-gray-200 rounded-xl text-sm focus:border-[#0037b0] focus:ring-4 focus:ring-blue-100 outline-none transition-all resize-none"
            />
          </div>

          <div className="flex gap-3 bg-amber-50/70 p-3 rounded-xl border border-amber-200/50 text-[11px] text-amber-800 leading-normal">
            <AlertTriangle className="w-4 h-4 text-amber-600 shrink-0 mt-0.5" />
            <p>Số điện thoại, email trong ghi chú sẽ tự động bị ẩn để bảo vệ hai bên (quy định chống lách luật).</p>
          </div>

          <div className="flex gap-4 pt-2">
            <button
              type="button"
              onClick={onClose}
              className="flex-1 py-3 text-sm font-semibold border border-gray-200 hover:bg-gray-50 text-gray-600 rounded-xl active:scale-95 transition-transform"
            >
              Hủy bỏ
            </button>
            <button
              type="submit"
              disabled={submitting || subjects.length === 0}
              className="flex-1 py-3 text-sm font-semibold bg-[#0037b0] hover:bg-[#1d4ed8] text-white rounded-xl shadow-md active:scale-95 transition-transform flex items-center justify-center gap-1.5 disabled:opacity-60"
            >
              {submitting ? <LoaderCircle className="w-4 h-4 animate-spin" /> : <Send className="w-4 h-4" />}
              Gửi yêu cầu
            </button>
          </div>
        </form>
      </div>
    </div>
  );
}
