import { HttpInterceptorFn } from '@angular/common/http';
import { environment } from '../../environments/environment';

export function isApiAuthEligibleUrl(requestUrl: string, apiBaseUrl: string): boolean {
  if (!requestUrl || !apiBaseUrl) {
    return false;
  }

  if (/\/Auth\/(login|register)(\?|#|$)/i.test(requestUrl)) {
    return false;
  }

  if (apiBaseUrl.startsWith('/')) {
    const normalizedPrefix = apiBaseUrl.replace(/\/+$/, '');
    if (requestUrl.startsWith('/')) {
      return requestUrl === normalizedPrefix || requestUrl.startsWith(`${normalizedPrefix}/`);
    }
    if (typeof window === 'undefined') {
      return false;
    }
    try {
      const reqParsed = new URL(requestUrl, window.location.origin);
      return (
        reqParsed.origin === window.location.origin &&
        (reqParsed.pathname === normalizedPrefix || reqParsed.pathname.startsWith(`${normalizedPrefix}/`))
      );
    } catch {
      return false;
    }
  }

  try {
    const originFallback = typeof window !== 'undefined' ? window.location.origin : 'http://localhost';
    const apiParsed = new URL(apiBaseUrl, originFallback);
    const reqParsed = new URL(requestUrl, originFallback);
    const normalizedApiPath = apiParsed.pathname.replace(/\/+$/, '');

    return (
      reqParsed.origin === apiParsed.origin &&
      (reqParsed.pathname === normalizedApiPath || reqParsed.pathname.startsWith(`${normalizedApiPath}/`))
    );
  } catch {
    return false;
  }
}

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  // Read token safely only in browser contexts and only attach it to requests targeting the configured API origin.
  const token = typeof localStorage !== 'undefined' ? localStorage.getItem('token') : null;

  if (token && isApiAuthEligibleUrl(req.url, environment.apiUrl)) {
    req = req.clone({
      setHeaders: {
        Authorization: `Bearer ${token}`
      }
    });
  }

  return next(req);
};


