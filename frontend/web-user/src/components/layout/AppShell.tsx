import React, { useCallback, useEffect, useState } from 'react';
import type { NavGroup, NavItem, View } from '../../app/navigation';
import { useBreakpoint } from '../../lib/useMediaQuery';
import { MobileNavDrawer, Sidebar, SIDEBAR_COLLAPSED_WIDTH, SIDEBAR_WIDTH } from './Sidebar';
import Topbar from './Topbar';

const COLLAPSE_KEY = 'tutormatch.sidebar';

type TopbarPassThrough = Omit<React.ComponentProps<typeof Topbar>, 'onToggleNav' | 'navMode' | 'sidebarCollapsed'>;

interface AppShellProps {
  groups: NavGroup[];
  activeView: View;
  onNavigate: (view: View) => void;
  badges: Partial<Record<NonNullable<NavItem['badgeKey']>, number>>;
  topbar: TopbarPassThrough;
  children: React.ReactNode;
}

/**
 * Layout chính: Sidebar trái + Topbar + nội dung.
 * - Desktop (≥ 1024px): sidebar mở rộng mặc định, thu gọn được (lưu lựa chọn trên trình duyệt).
 * - Tablet (768–1023px): sidebar thu gọn mặc định, bấm nút để mở rộng.
 * - Mobile (< 768px): không có sidebar cố định, dùng drawer mở từ nút hamburger.
 */
export default function AppShell({ groups, activeView, onNavigate, badges, topbar, children }: AppShellProps) {
  const bp = useBreakpoint();
  const [desktopCollapsed, setDesktopCollapsed] = useState<boolean>(() => {
    try { return localStorage.getItem(COLLAPSE_KEY) === 'collapsed'; } catch { return false; }
  });
  const [tabletExpanded, setTabletExpanded] = useState(false);
  const [drawerOpen, setDrawerOpen] = useState(false);

  const collapsed = bp === 'desktop' ? desktopCollapsed : bp === 'tablet' ? !tabletExpanded : false;

  useEffect(() => {
    if (bp !== 'mobile') setDrawerOpen(false);
    if (bp !== 'tablet') setTabletExpanded(false);
  }, [bp]);

  const toggleNav = () => {
    if (bp === 'mobile') { setDrawerOpen(true); return; }
    if (bp === 'tablet') { setTabletExpanded((v) => !v); return; }
    setDesktopCollapsed((v) => {
      try { localStorage.setItem(COLLAPSE_KEY, v ? 'expanded' : 'collapsed'); } catch { /* ignore */ }
      return !v;
    });
  };

  const navigate = useCallback((view: View) => {
    onNavigate(view);
    // Tablet: sidebar mở rộng chỉ để chọn mục, chọn xong tự thu gọn lại cho rộng nội dung.
    if (bp === 'tablet') setTabletExpanded(false);
  }, [onNavigate, bp]);

  const closeDrawer = useCallback(() => setDrawerOpen(false), []);
  const width = collapsed ? SIDEBAR_COLLAPSED_WIDTH : SIDEBAR_WIDTH;

  return (
    <div className="min-h-screen bg-slate-50 font-sans text-slate-900 selection:bg-[#0037b0] selection:text-white" id="main-app-container">
      <Sidebar
        groups={groups}
        activeView={activeView}
        collapsed={collapsed}
        badges={badges}
        onNavigate={navigate}
        onLogout={topbar.onLogout}
      />
      <MobileNavDrawer
        open={drawerOpen}
        onClose={closeDrawer}
        groups={groups}
        activeView={activeView}
        badges={badges}
        onNavigate={navigate}
        onLogout={topbar.onLogout}
      />

      <div
        className="min-w-0 flex flex-col min-h-screen md:pl-[var(--sidebar-w)] transition-[padding] duration-200 ease-out"
        style={{ '--sidebar-w': `${width}px` } as React.CSSProperties}
      >
        <Topbar {...topbar} onToggleNav={toggleNav} navMode={bp === 'mobile' ? 'drawer' : 'sidebar'} sidebarCollapsed={collapsed} />
        <main className="flex-1 w-full min-w-0 max-w-[1440px] mx-auto px-4 md:px-6 lg:px-8 py-5 md:py-8" id="main-content">
          {children}
        </main>
      </div>
    </div>
  );
}
