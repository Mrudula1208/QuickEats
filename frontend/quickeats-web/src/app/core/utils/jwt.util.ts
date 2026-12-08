const ROLE_CLAIM_URI = 'http://schemas.microsoft.com/ws/2008/06/identity/claims/role';
const NAME_IDENTIFIER_CLAIM_URI = 'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier';

export interface SessionCheckResult {
  valid: boolean;
  reason: 'ok' | 'missing' | 'expired' | 'role';
  role: string;
}

export function clearAuthStorage(): void {
  if (typeof sessionStorage !== 'undefined') {
    sessionStorage.removeItem('quickeats_pending_payment_order_id');
  }
  if (typeof localStorage === 'undefined') {
    return;
  }
  localStorage.removeItem('token');
  localStorage.removeItem('userId');
  localStorage.removeItem('name');
  localStorage.removeItem('email');
  localStorage.removeItem('role');
  localStorage.removeItem('profileImageUrl');
  localStorage.removeItem('phoneNumber');
  localStorage.removeItem('gender');
  localStorage.removeItem('dateOfBirth');
  localStorage.removeItem('city');
  localStorage.removeItem('state');
  localStorage.removeItem('rewardPoints');
}

export function isSafeReturnUrl(url: string | null | undefined): boolean {
  if (!url || typeof url !== 'string') {
    return false;
  }

  const trimmed = url.trim();
  if (!trimmed.startsWith('/')) {
    return false;
  }

  // Block protocol-relative URLs (//host), backslash escapes (/\host), control chars, and auth self-loops.
  if (trimmed.startsWith('//') || trimmed.includes('\\') || /[\u0000-\u001F\u007F]/.test(trimmed)) {
    return false;
  }

  if (/^\/(login|register)(\?|#|$)/i.test(trimmed)) {
    return false;
  }

  return true;
}

export function parseJwtPayload(token: string | null): Record<string, unknown> | null {
  if (!token) {
    return null;
  }

  const parts = token.split('.');
  if (parts.length !== 3 || !parts[1]) {
    return null;
  }

  try {
    const base64Url = parts[1];
    const base64 = base64Url.replace(/-/g, '+').replace(/_/g, '/');
    const padded = base64.padEnd(base64.length + ((4 - (base64.length % 4)) % 4), '=');
    const json = atob(padded);
    return JSON.parse(json) as Record<string, unknown>;
  } catch {
    return null;
  }
}

export function isTokenExpired(token: string | null): boolean {
  const payload = parseJwtPayload(token);
  if (!payload || typeof payload['exp'] !== 'number' || !Number.isFinite(payload['exp'])) {
    return true;
  }

  return Date.now() >= payload['exp'] * 1000;
}

export function getUserIdFromToken(token: string | null): number | null {
  const payload = parseJwtPayload(token);
  if (!payload) {
    return null;
  }

  const rawId = payload[NAME_IDENTIFIER_CLAIM_URI] ?? payload['nameid'] ?? payload['sub'];
  const parsed = typeof rawId === 'number'
    ? rawId
    : (typeof rawId === 'string' && rawId.trim() !== '' ? Number(rawId.trim()) : NaN);

  return Number.isInteger(parsed) && parsed > 0 ? parsed : null;
}

export function getRoleFromToken(token: string | null): string {
  const payload = parseJwtPayload(token);
  if (!payload) {
    return '';
  }

  const rawRole = payload[ROLE_CLAIM_URI] ?? payload['role'];
  if (Array.isArray(rawRole)) {
    return typeof rawRole[0] === 'string' ? rawRole[0].trim() : '';
  }
  return typeof rawRole === 'string' ? rawRole.trim() : '';
}

export function validateSession(allowedRoles?: string[]): SessionCheckResult {
  if (typeof localStorage === 'undefined') {
    return { valid: false, reason: 'missing', role: '' };
  }

  const token = localStorage.getItem('token');
  if (!token) {
    return { valid: false, reason: 'missing', role: '' };
  }

  if (isTokenExpired(token)) {
    clearAuthStorage();
    return { valid: false, reason: 'expired', role: '' };
  }

  const tokenRole = getRoleFromToken(token);
  if (!tokenRole) {
    clearAuthStorage();
    return { valid: false, reason: 'role', role: '' };
  }

  if (allowedRoles && allowedRoles.length > 0 && !allowedRoles.includes(tokenRole)) {
    return { valid: false, reason: 'role', role: tokenRole };
  }

  return { valid: true, reason: 'ok', role: tokenRole };
}
