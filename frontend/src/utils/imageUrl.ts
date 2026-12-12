/** Resolves relative image paths from the API (/images/...) for dev preview and production. */
export function resolveImageSrc(url?: string): string {
  if (!url) return '';
  if (
    url.startsWith('http://') ||
    url.startsWith('https://') ||
    url.startsWith('data:') ||
    url.startsWith('blob:')
  ) {
    return url;
  }
  const base = import.meta.env.VITE_API_URL || '';
  return `${base}${url}`;
}