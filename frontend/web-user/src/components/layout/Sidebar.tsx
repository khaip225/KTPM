import React, { useEffect } from 'react';
import { LogOut, Sparkles, X } from 'lucide-react';
import { isNavItemActive, type NavGroup, type NavItem, type View } from '../../app/navigation';

export const SIDEBAR_WIDTH = 250;
export const SIDEBAR_COLLAPSED_WIDTH = 76;

interface SidebarContentProps {
  groups: NavGroup[];
  activeView: View;
  collapsed: boolean;
  badges: Partial<Record<NonNullable<NavItem['badgeKey']>, number>>;
  onNavigate: (view: View) => void;
  onLogout: () => void;
  /** Tiền tố id để bản desktop và bản drawer mobile không trùng id. */
  idPrefix?: string;
  /** Nút đóng (chỉ có ở drawer mobile). */
  onClose?: () => void;
}

export function Brand({ collapsed, onClick }: { collapsed: boolean; onClick: () => void }) {
  return (
    <button
      type="button"
      onClick={onClick}
      className={`flex items-center gap-2.5 min-w-0 text-left ${collapsed ? 'justify-center' : ''}`}
      aria-label="Tutor Match — về trang Tổng quan"
    >
      <span className="w-10 h-10 rounded-xl bg-[#0037b0] text-white flex items-center justify-center shadow-md shadow-blue-500/15 shrink-0">
        <Sparkles className="w-5 h-5" />
      </span>
      {!collapsed && (
        <span className="min-w-0">
          <span className="font-display font-black text-[15px] text-gray-900 tracking-tight flex items-center gap-1.5 leading-none">
            Tutor Match
            <span className="text-[9px] bg-blue-50 text-[#0037b0] px-1.5 py-0.5 rounded-full font-bold">PRO</span>
          </span>
          <span className="block text-[9px] text-[#0037b0] font-bold tracking-widest uppercase mt-1.5">Academic Confidence</span>
        </span>
      )}
    </button>
  );
}

function SidebarLink({ item, active, collapsed, badge, onClick, id }: {
  item: NavItem; active: boolean; collapsed: boolean; badge?: number; onClick: () => void; id: string;
}) {
  const hasBadge = badge !== undefined && badge > 0;
  return (
    <button
      type="button"
      id={id}
      onClick={onClick}
      aria-current={active ? 'page' : undefined}
      aria-label={collapsed ? item.label : undefined}
      title={collapsed ? item.label : undefined}
      className={`relative w-full flex items-center gap-3 rounded-xl text-[13.5px] font-semibold transition-colors duration-150 outline-none focus-visible:ring-2 focus-visible:ring-[#0037b0]/40 ${
        collapsed ? 'justify-center h-11' : 'px-3 h-10'
      } ${active ? 'bg-blue-50 text-[#0037b0]' : 'text-gray-600 hover:bg-gray-50 hover:text-gray-900'}`}
    >
      {active && <span className="absolute left-0 top-2 bottom-2 w-1 rounded-r-full bg-[#0037b0]" aria-hidden />}
      {item.icon}
      {!collapsed && <span className="flex-1 text-left truncate">{item.label}</span>}
      {hasBadge && !collapsed && (
        <span className="min-w-5 h-5 px-1.5 rounded-full bg-red-600 text-white text-[10px] font-black flex items-center justify-center">
          {badge > 99 ? '99+' : badge}
        </span>
      )}
      {hasBadge && collapsed && <span className="absolute top-2 right-3 w-2 h-2 rounded-full bg-red-600 ring-2 ring-white" aria-hidden />}
    </button>
  );
}

/** Nội dung sidebar dùng chung cho bản cố định (desktop/tablet) và drawer (mobile). */
export function SidebarContent({ groups, activeView, collapsed, badges, onNavigate, onLogout, idPrefix = '', onClose }: SidebarContentProps) {
  return (
    <div className="h-full flex flex-col">
      <div className={`h-[72px] shrink-0 flex items-center border-b border-gray-100 ${collapsed ? 'justify-center px-2' : 'justify-between px-5'}`}>
        <Brand collapsed={collapsed} onClick={() => onNavigate('dashboard')} />
        {onClose && (
          <button type="button" onClick={onClose} className="p-2 rounded-xl text-gray-500 hover:bg-gray-100" aria-label="Đóng menu">
            <X className="w-5 h-5" />
          </button>
        )}
      </div>

      <nav className={`flex-1 overflow-y-auto overscroll-contain py-4 ${collapsed ? 'px-3' : 'px-3'}`} aria-label="Điều hướng chính">
        {groups.map((group, gi) => (
          <div key={group.id} className={gi > 0 ? 'mt-4 pt-4 border-t border-gray-100' : ''}>
            {!collapsed && (
              <p className="px-3 mb-2 text-[10.5px] font-bold text-gray-400 uppercase tracking-widest">{group.label}</p>
            )}
            <div className="space-y-1">
              {group.items.map((item) => (
                <SidebarLink
                  key={item.id}
                  id={`${idPrefix}${item.id}`}
                  item={item}
                  active={isNavItemActive(item, activeView)}
                  collapsed={collapsed}
                  badge={item.badgeKey ? badges[item.badgeKey] : undefined}
                  onClick={() => onNavigate(item.view)}
                />
              ))}
            </div>
          </div>
        ))}
      </nav>

      <div className="shrink-0 p-3 border-t border-gray-100">
        <button
          type="button"
          onClick={onLogout}
          id={`${idPrefix}nav-logout`}
          title={collapsed ? 'Đăng xuất' : undefined}
          aria-label={collapsed ? 'Đăng xuất' : undefined}
          className={`w-full flex items-center gap-3 rounded-xl text-[13.5px] font-semibold text-gray-500 hover:bg-red-50 hover:text-red-700 transition-colors ${
            collapsed ? 'justify-center h-11' : 'px-3 h-10'
          }`}
        >
          <LogOut className="w-[18px] h-[18px] shrink-0" />
          {!collapsed && 'Đăng xuất'}
        </button>
      </div>
    </div>
  );
}

/** Sidebar cố định bên trái (từ 768px). Thu gọn thành dạng chỉ có icon. */
export function Sidebar(props: Omit<SidebarContentProps, 'onClose' | 'idPrefix'>) {
  return (
    <aside
      className="hidden md:block fixed inset-y-0 left-0 z-40 bg-white border-r border-gray-200 transition-[width] duration-200 ease-out"
      style={{ width: props.collapsed ? SIDEBAR_COLLAPSED_WIDTH : SIDEBAR_WIDTH }}
      id="app-sidebar"
      data-collapsed={props.collapsed}
    >
      <SidebarContent {...props} />
    </aside>
  );
}

/** Drawer điều hướng cho mobile (< 768px), mở bằng nút hamburger trên Topbar. */
export function MobileNavDrawer({ open, onClose, ...rest }: Omit<SidebarContentProps, 'collapsed' | 'idPrefix' | 'onClose'> & { open: boolean; onClose: () => void }) {
  useEffect(() => {
    if (!open) return;
    const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape') onClose(); };
    document.addEventListener('keydown', onKey);
    const prev = document.body.style.overflow;
    document.body.style.overflow = 'hidden';
    return () => {
      document.removeEventListener('keydown', onKey);
      document.body.style.overflow = prev;
    };
  }, [open, onClose]);

  if (!open) return null;
  return (
    <div className="md:hidden fixed inset-0 z-50" role="dialog" aria-modal="true" aria-label="Menu điều hướng">
      <div className="absolute inset-0 bg-black/40 backdrop-blur-[2px] tm-fade-in" onClick={onClose} />
      <aside className="absolute inset-y-0 left-0 w-[280px] max-w-[85vw] bg-white shadow-2xl tm-slide-in-left" id="mobile-nav-drawer">
        <SidebarContent
          {...rest}
          collapsed={false}
          idPrefix="m-"
          onClose={onClose}
          onNavigate={(view) => { rest.onNavigate(view); onClose(); }}
        />
      </aside>
    </div>
  );
}
