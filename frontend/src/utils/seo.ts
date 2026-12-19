export const SITE_URL = 'https://www.hagigabestyle.co.il';
export const SITE_NAME = 'חגיגה בסטייל';
export const DEFAULT_OG_IMAGE = `${SITE_URL}/hero-banner.png`;

export function absoluteUrl(pathOrUrl?: string | null): string {
  if (!pathOrUrl) return DEFAULT_OG_IMAGE;
  if (pathOrUrl.startsWith('http://') || pathOrUrl.startsWith('https://')) return pathOrUrl;
  return pathOrUrl.startsWith('/') ? `${SITE_URL}${pathOrUrl}` : `${SITE_URL}/${pathOrUrl}`;
}

export function truncate(text: string, max = 160): string {
  const normalized = text.replace(/\s+/g, ' ').trim();
  if (normalized.length <= max) return normalized;
  return `${normalized.slice(0, max - 1).trimEnd()}…`;
}

export function localBusinessJsonLd() {
  return {
    '@context': 'https://schema.org',
    '@type': 'Store',
    name: SITE_NAME,
    alternateName: 'Hagiga BaStyle',
    url: `${SITE_URL}/`,
    image: DEFAULT_OG_IMAGE,
    telephone: '+972-50-3208666',
    email: 'service@hagigabestyle.co.il',
    address: {
      '@type': 'PostalAddress',
      streetAddress: 'שלום הגליל 8',
      addressLocality: 'נהריה',
      addressCountry: 'IL',
    },
    openingHoursSpecification: [
      {
        '@type': 'OpeningHoursSpecification',
        dayOfWeek: ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday'],
        opens: '09:00',
        closes: '19:00',
      },
      {
        '@type': 'OpeningHoursSpecification',
        dayOfWeek: 'Friday',
        opens: '09:00',
        closes: '14:00',
      },
    ],
  };
}

export function breadcrumbJsonLd(items: { name: string; path: string }[]) {
  return {
    '@context': 'https://schema.org',
    '@type': 'BreadcrumbList',
    itemListElement: items.map((item, index) => ({
      '@type': 'ListItem',
      position: index + 1,
      name: item.name,
      item: item.path === '/' ? `${SITE_URL}/` : `${SITE_URL}${item.path}`,
    })),
  };
}
