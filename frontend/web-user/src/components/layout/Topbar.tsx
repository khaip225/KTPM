import React, { useEffect, useRef, useState } from 'react';
import { Bell, ChevronDown, LogOut, Menu, Moon, PanelLeftClose, PanelLeftOpen, Plus, Sun, UserCog } from 'lucide-react';

interface TopbarProps {
  title: string;
  /** mobile: mở drawer; tablet/desktop: thu gọn / mở rộng sidebar. */
  onToggleNav: () => void;
  navMode: 'drawer' | 'sidebar';
  sidebarCollapsed: boolean;
  dark: boolean;
  onToggleDark: () => void;
  unreadCount: number;
  notificationsActive: boolean;
  onOpenNotifications: () => void;
  cta?: { label: string; shortLabel: string; onClick: () => void; id: string; icon?: React.ReactNode };
  user: { name: string; role: string; avatar: string };
  onOpenProfile: () => void;
  onLogout: () => void;
}

const iconBtn =
  'relative w-10 h-10 shrink-0 rounded-xl border flex items-center justify-center transition-colors outline-none focus-visible:ring-2 focus-visible:ring-[#0037b0]/40';

/** Thanh trên cùng của vùng nội dung: điều hướng sidebar, giao diện tối, thông báo, CTA và tài khoản. */
export default function Topbar(props: TopbarProps) {
  const { title, onToggleNav, navMode, sidebarCollapsed, dark, onToggleDark, unreadCount, notificationsActive, cta, user } = props;
  const [menuOpen, setMenuOpen] = useState(false);
  const menuRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (!menuOpen) return;
    const onDown = (e: MouseEvent) => { if (!menuRef.current?.contains(e.target as Node)) setMenuOpen(false); };
    const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape') setMenuOpen(false); };
    document.addEventListener('mousedown', onDown);
    document.addEventListener('keydown', onKey);
    return () => {
      document.removeEventListener('mousedown', onDown);
      document.removeEventListener('keydown', onKey);
    };
  }, [menuOpen]);

  const navLabel = navMode === 'drawer' ? 'Mở menu' : sidebarCollapsed ? 'Mở rộng thanh bên' : 'Thu gọn thanh bên';

  return (
    <header className="sticky top-0 z-30 h-16 md:h-[72px] bg-white border-b border-gray-200 shadow-[0_1px_2px_rgba(15,23,42,0.03)]" id="main-header">
      <div className="h-full px-3 sm:px-4 md:px-6 flex items-center gap-2 sm:gap-3">
        <button
          type="button"
          onClick={onToggleNav}
          className={`${iconBtn} border-transparent text-gray-500 hover:bg-gray-100`}
          aria-label={navLabel}
          title={navLabel}
          id="sidebar-toggle"
        >
          {navMode === 'drawer' ? <Menu className="w-5 h-5" /> : sidebarCollapsed ? <PanelLeftOpen className="w-5 h-5" /> : <PanelLeftClose className="w-5 h-5" />}
        </button>

        <h1 className="flex-1 min-w-0 font-display font-bold text-base md:text-lg text-gray-900 truncate" id="page-title">{title}</h1>

        <div className="flex items-center gap-1.5 sm:gap-2.5 shrink-0">
          <button
            type="button"
            onClick={onToggleDark}
            className={`${iconBtn} border-gray-200 text-gray-500 hover:bg-gray-50`}
            title={dark ? 'Giao diện sáng' : 'Giao diện tối'}
            aria-label={dark ? 'Chuyển sang giao diện sáng' : 'Chuyển sang giao diện tối'}
            id="theme-toggle"
          >
            {dark ? <Sun className="w-[18px] h-[18px]" /> : <Moon className="w-[18px] h-[18px]" />}
          </button>

          <button
            type="button"
            onClick={props.onOpenNotifications}
            className={`${iconBtn} ${notificationsActive ? 'bg-blue-50 border-blue-200 text-[#0037b0]' : 'border-gray-200 text-gray-500 hover:bg-gray-50'}`}
            id="bell-notification-btn"
            title="Thông báo"
            aria-label={unreadCount > 0 ? `Thông báo, ${unreadCount} chưa đọc` : 'Thông báo'}
          >
            <Bell className="w-[18px] h-[18px]" />
            {unreadCount > 0 && (
              <span className="absolute -top-1.5 -right-1.5 min-w-5 h-5 px-1 bg-red-600 text-white text-[10px] font-black rounded-full flex items-center justify-center ring-2 ring-white" id="bell-unread">
                {unreadCount > 99 ? '99+' : unreadCount}
              </span>
            )}
          </button>

          {cta && (
            <button
              type="button"
              onClick={cta.onClick}
              className="h-10 shrink-0 flex items-center gap-2 px-3 sm:px-4 bg-[#0037b0] hover:bg-blue-800 text-white font-semibold text-xs sm:text-[13px] rounded-xl shadow-sm shadow-blue-500/20 transition-colors active:scale-[0.98]"
              id={cta.id}
              aria-label={cta.label}
            >
              {cta.icon ?? <Plus className="w-4 h-4" />}
              <span className="hidden lg:inline">{cta.label}</span>
              <span className="hidden sm:inline lg:hidden">{cta.shortLabel}</span>
            </button>
          )}

          <div className="relative pl-1 sm:pl-2.5 sm:ml-0.5 sm:border-l border-gray-200" ref={menuRef}>
            <button
              type="button"
              onClick={() => setMenuOpen((o) => !o)}
              className="flex items-center gap-2.5 rounded-xl p-1 sm:pr-2 hover:bg-gray-50 transition-colors"
              id="user-profile-disk"
              aria-haspopup="menu"
              aria-expanded={menuOpen}
            >
              <img src={user.avatar} alt="" className="w-9 h-9 rounded-full object-cover border border-gray-200 shrink-0" />
              <span className="hidden lg:block text-left max-w-[160px]">
                <span className="block text-[13px] font-bold text-gray-800 leading-tight truncate">{user.name}</span>
                <span className="block text-[11px] text-gray-500 font-medium mt-0.5">{user.role}</span>
              </span>
              <ChevronDown className={`hidden lg:block w-4 h-4 text-gray-400 transition-transform ${menuOpen ? 'rotate-180' : ''}`} />
            </button>

            {menuOpen && (
              <div className="absolute right-0 top-full mt-2 w-60 bg-white border border-gray-200 rounded-2xl shadow-xl p-2 tm-pop-in" role="menu">
                <div className="px-3 py-2.5 border-b border-gray-100 mb-1">
                  <p className="text-sm font-bold text-gray-900 truncate">{user.name}</p>
                  <p className="text-xs text-gray-500">{user.role}</p>
                </div>
                <button
                  type="button"
                  role="menuitem"
                  onClick={() => { setMenuOpen(false); props.onOpenProfile(); }}
                  className="w-full flex items-center gap-2.5 px-3 py-2.5 rounded-xl text-sm font-semibold text-gray-700 hover:bg-gray-50"
                >
                  <UserCog className="w-4 h-4" /> Hồ sơ & Cài đặt
                </button>
                <button
                  type="button"
                  role="menuitem"
                  onClick={() => { setMenuOpen(false); props.onLogout(); }}
                  className="w-full flex items-center gap-2.5 px-3 py-2.5 rounded-xl text-sm font-semibold text-red-700 hover:bg-red-50"
                >
                  <LogOut className="w-4 h-4" /> Đăng xuất
                </button>
              </div>
            )}
          </div>
        </div>
      </div>
    </header>
  );
}
