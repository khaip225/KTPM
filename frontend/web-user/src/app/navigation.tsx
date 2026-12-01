import React from 'react';
import {
  BookOpen,
  Compass,
  FileText,
  GraduationCap,
  LayoutDashboard,
  LifeBuoy,
  MessageSquare,
  Star,
  UserCog,
  Wallet,
} from 'lucide-react';

/** Các màn hình của web-user. Mỗi màn có một đường dẫn riêng để active state, F5 và nút Back hoạt động đúng. */
export type View =
  | 'dashboard'
  | 'home'
  | 'search'
  | 'posts'
  | 'create-post'
  | 'classes'
  | 'class-details'
  | 'tutor-board'
  | 'tuition'
  | 'ratings-explore'
  | 'ratings-details'
  | 'ratings-rate'
  | 'my-reviews'
  | 'chats'
  | 'notifications'
  | 'support'
  | 'profile';

/** Màn hình ↔ URL. Màn chi tiết (class-details, ratings-details, ratings-rate) cần dữ liệu trong bộ nhớ nên không có URL riêng. */
export const VIEW_PATHS: Partial<Record<View, string>> = {
  dashboard: '/',
  home: '/tutors',
  search: '/tutors/search',
  posts: '/posts',
  'create-post': '/posts/new',
  classes: '/classes',
  'tutor-board': '/find-classes',
  tuition: '/tuition',
  'ratings-explore': '/reviews',
  'my-reviews': '/my-reviews',
  chats: '/messages',
  notifications: '/notifications',
  support: '/support',
  profile: '/profile',
};

/** Màn chỉ tồn tại trong bộ nhớ, hiển thị "đè" lên đường dẫn hiện tại. */
export const TRANSIENT_VIEWS: ReadonlySet<View> = new Set<View>(['class-details', 'ratings-details', 'ratings-rate']);

const STUDENT_VIEWS: ReadonlySet<View> = new Set<View>([
  'dashboard', 'home', 'search', 'posts', 'create-post', 'classes', 'class-details', 'tuition',
  'ratings-explore', 'ratings-details', 'ratings-rate', 'chats', 'notifications', 'support', 'profile',
]);
const TUTOR_VIEWS: ReadonlySet<View> = new Set<View>([
  'dashboard', 'tutor-board', 'classes', 'tuition', 'my-reviews', 'chats', 'notifications', 'support', 'profile',
]);

export function isViewAllowed(view: View, isTutor: boolean): boolean {
  return (isTutor ? TUTOR_VIEWS : STUDENT_VIEWS).has(view);
}

/** Đường dẫn → màn hình; null nếu không khớp (App sẽ chuyển về trang Tổng quan). */
export function viewFromPath(pathname: string): View | null {
  const path = pathname.length > 1 ? pathname.replace(/\/+$/, '') : pathname;
  const hit = (Object.entries(VIEW_PATHS) as [View, string][]).find(([, p]) => p === path);
  return hit ? hit[0] : null;
}

export interface NavItem {
  id: string;
  view: View;
  label: string;
  icon: React.ReactNode;
  /** Các màn con cũng làm mục này sáng lên (vd. "Đăng tin" thuộc "Yêu cầu & Đăng tin"). */
  also?: View[];
  /** Khoá badge do AppShell truyền số liệu vào (vd. số tin nhắn chưa đọc). */
  badgeKey?: 'chats';
}

export interface NavGroup {
  id: string;
  label: string;
  items: NavItem[];
}

const icon = (Icon: React.ComponentType<{ className?: string }>) => <Icon className="w-[18px] h-[18px] shrink-0" />;

/** Menu theo vai trò: gia sư và học viên có các mục RIÊNG (gia sư chỉ xem đánh giá của chính mình). */
export function navGroupsFor(isTutor: boolean): NavGroup[] {
  if (isTutor) {
    return [
      {
        id: 'main', label: 'Giảng dạy', items: [
          { id: 'nav-dashboard', view: 'dashboard', label: 'Tổng quan', icon: icon(LayoutDashboard) },
          { id: 'nav-tutor-board', view: 'tutor-board', label: 'Tìm lớp dạy', icon: icon(Compass) },
          { id: 'nav-classes', view: 'classes', label: 'Lớp học', icon: icon(BookOpen) },
          { id: 'nav-tuition', view: 'tuition', label: 'Học phí & Hoa hồng', icon: icon(Wallet) },
        ],
      },
      {
        id: 'connect', label: 'Tương tác', items: [
          { id: 'nav-my-reviews', view: 'my-reviews', label: 'Đánh giá của tôi', icon: icon(Star) },
          { id: 'nav-chats', view: 'chats', label: 'Tin nhắn', icon: icon(MessageSquare), badgeKey: 'chats' },
          { id: 'nav-support', view: 'support', label: 'Hộp thư cứu cánh', icon: icon(LifeBuoy) },
        ],
      },
      {
        id: 'account', label: 'Tài khoản', items: [
          { id: 'nav-profile', view: 'profile', label: 'Hồ sơ gia sư', icon: icon(UserCog) },
        ],
      },
    ];
  }
  return [
    {
      id: 'main', label: 'Học tập', items: [
        { id: 'nav-dashboard', view: 'dashboard', label: 'Tổng quan', icon: icon(LayoutDashboard) },
        { id: 'nav-home', view: 'home', label: 'Tìm gia sư', icon: icon(GraduationCap), also: ['search'] },
        { id: 'nav-posts', view: 'posts', label: 'Yêu cầu & Đăng tin', icon: icon(FileText), also: ['create-post'] },
        { id: 'nav-classes', view: 'classes', label: 'Lớp học', icon: icon(BookOpen), also: ['class-details'] },
        { id: 'nav-tuition', view: 'tuition', label: 'Học phí', icon: icon(Wallet) },
      ],
    },
    {
      id: 'connect', label: 'Tương tác', items: [
        { id: 'nav-ratings', view: 'ratings-explore', label: 'Đánh giá gia sư', icon: icon(Star), also: ['ratings-details', 'ratings-rate'] },
        { id: 'nav-chats', view: 'chats', label: 'Tin nhắn', icon: icon(MessageSquare), badgeKey: 'chats' },
        { id: 'nav-support', view: 'support', label: 'Hộp thư cứu cánh', icon: icon(LifeBuoy) },
      ],
    },
    {
      id: 'account', label: 'Tài khoản', items: [
        { id: 'nav-profile', view: 'profile', label: 'Hồ sơ & Cài đặt', icon: icon(UserCog) },
      ],
    },
  ];
}

export function isNavItemActive(item: NavItem, view: View): boolean {
  return item.view === view || (item.also ?? []).includes(view);
}

/** Tiêu đề hiển thị trên Topbar cho từng màn hình. */
export function viewTitle(view: View, isTutor: boolean): string {
  const fromNav = navGroupsFor(isTutor).flatMap((g) => g.items).find((i) => isNavItemActive(i, view));
  if (view === 'create-post') return 'Đăng tin tìm gia sư';
  if (view === 'notifications') return 'Thông báo';
  if (view === 'class-details') return 'Chi tiết lớp học';
  return fromNav?.label ?? 'Tutor Match';
}
