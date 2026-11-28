/** Tiện ích hiển thị dùng chung. */

/** Ảnh đại diện: dùng ảnh thật nếu có, không thì sinh avatar chữ cái đầu (SVG cục bộ, không gọi dịch vụ ngoài). */
export function avatarOf(name: string, url?: string | null): string {
  if (url) return url;
  const initials = name
    .split(/\s+/)
    .filter(Boolean)
    .slice(-2)
    .map((w) => w[0]?.toUpperCase() ?? '')
    .join('');
  const palette = ['#0037b0', '#9d4300', '#006a48', '#7c3aed', '#be123c', '#0e7490'];
  const color = palette[Array.from(name).reduce((sum, ch) => sum + ch.charCodeAt(0), 0) % palette.length];
  const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="96" height="96"><rect width="96" height="96" fill="${color}"/><text x="50%" y="54%" dominant-baseline="middle" text-anchor="middle" font-family="Arial, sans-serif" font-size="38" font-weight="700" fill="#fff">${initials}</text></svg>`;
  return `data:image/svg+xml;charset=utf-8,${encodeURIComponent(svg)}`;
}

export function formatDate(iso?: string | null): string {
  if (!iso) return '—';
  return new Date(iso).toLocaleDateString('vi-VN');
}

export function formatDateTime(iso?: string | null): string {
  if (!iso) return '—';
  return new Date(iso).toLocaleString('vi-VN');
}

export function formatVnd(value?: number | null): string {
  if (value == null) return '—';
  return `${value.toLocaleString('vi-VN')}đ`;
}

export const roleLabel: Record<string, string> = {
  ADMIN: 'Quản trị viên',
  TUTOR: 'Gia sư',
  STUDENT: 'Học viên',
};
