import { useEffect, useState } from 'react';

/** Theo dõi một media query (vd. '(min-width: 1024px)'); cập nhật khi đổi kích thước cửa sổ. */
export function useMediaQuery(query: string): boolean {
  const get = () => (typeof window !== 'undefined' && typeof window.matchMedia === 'function' ? window.matchMedia(query).matches : false);
  const [matches, setMatches] = useState(get);

  useEffect(() => {
    if (typeof window.matchMedia !== 'function') return;
    const mql = window.matchMedia(query);
    const onChange = () => setMatches(mql.matches);
    onChange();
    mql.addEventListener('change', onChange);
    return () => mql.removeEventListener('change', onChange);
  }, [query]);

  return matches;
}

/** Breakpoint của layout: mobile < 768px ≤ tablet < 1024px ≤ desktop. */
export function useBreakpoint(): 'mobile' | 'tablet' | 'desktop' {
  const isTabletUp = useMediaQuery('(min-width: 768px)');
  const isDesktop = useMediaQuery('(min-width: 1024px)');
  return isDesktop ? 'desktop' : isTabletUp ? 'tablet' : 'mobile';
}
