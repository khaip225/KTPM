import React from 'react';
import { LoaderCircle, X } from 'lucide-react';

/** Thành phần giao diện nhỏ dùng chung cho các trang Phase 2. */

export function Badge({ text, cls }: { text: string; cls: string }) {
  return <span className={`inline-flex items-center px-2.5 py-0.5 rounded-full text-[10px] font-bold border border-transparent ${cls}`}>{text}</span>;
}

export function Modal({ title, onClose, children, wide }: { title: string; onClose: () => void; children: React.ReactNode; wide?: boolean }) {
  return (
    <div className="fixed inset-0 z-50 flex items-start sm:items-center justify-center p-4 bg-black/45 backdrop-blur-sm overflow-y-auto" role="dialog" aria-modal="true" aria-label={title}>
      <div className={`bg-white w-full ${wide ? 'max-w-3xl' : 'max-w-lg'} rounded-2xl p-6 shadow-2xl relative my-8`}>
        <button onClick={onClose} className="absolute top-4 right-4 p-2 rounded-full hover:bg-gray-100" aria-label="Đóng">
          <X className="w-5 h-5 text-gray-400" />
        </button>
        <h2 className="font-display text-lg font-bold text-gray-900 pr-10 mb-4">{title}</h2>
        {children}
      </div>
    </div>
  );
}

export function Loading({ text = 'Đang tải...' }: { text?: string }) {
  return (
    <div className="py-10 flex items-center justify-center gap-2 text-sm text-gray-400 font-semibold">
      <LoaderCircle className="w-4 h-4 animate-spin" /> {text}
    </div>
  );
}

export function Empty({ title, hint, action }: { title: string; hint?: string; action?: React.ReactNode }) {
  return (
    <div className="bg-white border border-dashed border-gray-200 rounded-2xl p-10 text-center space-y-2">
      <p className="font-display font-bold text-gray-800">{title}</p>
      {hint && <p className="text-xs text-gray-500">{hint}</p>}
      {action && <div className="pt-3">{action}</div>}
    </div>
  );
}

export function ErrorText({ error }: { error: unknown }) {
  if (!error) return null;
  return <p className="text-xs font-semibold text-red-600">{(error as Error).message}</p>;
}

export const btnPrimary =
  'px-4 py-2 bg-[#0037b0] hover:bg-blue-800 text-white text-xs font-bold rounded-xl shadow-sm disabled:opacity-60 inline-flex items-center justify-center gap-1.5';
export const btnGhost =
  'px-4 py-2 border border-gray-200 hover:bg-gray-50 text-gray-700 text-xs font-bold rounded-xl disabled:opacity-60 inline-flex items-center justify-center gap-1.5';
export const btnDanger =
  'px-4 py-2 border border-red-200 bg-red-50 hover:bg-red-100 text-red-700 text-xs font-bold rounded-xl disabled:opacity-60 inline-flex items-center justify-center gap-1.5';
export const inputCls =
  'w-full px-3 py-2.5 bg-gray-50 border border-gray-200 rounded-xl text-sm focus:border-[#0037b0] focus:ring-4 focus:ring-blue-100 outline-none';
