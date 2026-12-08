import { environment } from '../../../environments/environment';

// Resolves uploaded API image paths (/uploads/...) against the backend origin in production
// while preserving relative /uploads/... paths in local development for Angular's proxy.
export function resolveImageUrl(url?: string | null): string {
  if (!url) {
    return '';
  }

  const trimmed = url.trim();
  if (!trimmed) {
    return '';
  }

  if (/^https?:\/\//i.test(trimmed) || trimmed.startsWith('data:') || trimmed.startsWith('blob:')) {
    return trimmed;
  }

  if (trimmed.startsWith('/uploads/') || trimmed.startsWith('uploads/')) {
    const normalized = trimmed.startsWith('/') ? trimmed : `/${trimmed}`;
    if (environment.production) {
      const apiOrigin = environment.apiUrl.replace(/\/api\/?$/, '');
      if (apiOrigin && /^https?:\/\//i.test(apiOrigin)) {
        return `${apiOrigin}${normalized}`;
      }
    }
    return normalized;
  }

  return trimmed;
}
