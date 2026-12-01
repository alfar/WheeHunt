import { useSyncExternalStore, type AnchorHTMLAttributes } from 'react'

// A tiny hash router: no dependency, and deep links work without server configuration.

function subscribe(callback: () => void) {
  window.addEventListener('hashchange', callback)
  return () => window.removeEventListener('hashchange', callback)
}

const getPath = () => window.location.hash.replace(/^#/, '') || '/'

/** The current path split into segments: "/blueprints/abc" gives ["blueprints", "abc"]. */
export function useRoute(): string[] {
  const path = useSyncExternalStore(subscribe, getPath)
  return path.split('/').filter(Boolean)
}

export function navigate(path: string) {
  window.location.hash = path
}

export function Link({ to, ...props }: { to: string } & Omit<AnchorHTMLAttributes<HTMLAnchorElement>, 'href'>) {
  return <a href={`#${to}`} {...props} />
}
