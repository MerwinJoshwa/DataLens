import type { ApiEnvelope, AuthResponse } from '../types/api';

const API_BASE = (import.meta.env.VITE_API_BASE_URL as string | undefined) || '/api';

const TOKEN_KEY = 'datalens_access_token';
const REFRESH_KEY = 'datalens_refresh_token';

export class ApiError extends Error {
  status: number;
  errors?: Record<string, string[]>;
  constructor(message: string, status: number, errors?: Record<string, string[]>) {
    super(message);
    this.status = status;
    this.errors = errors;
  }
}

export const tokenStore = {
  getAccess: () => localStorage.getItem(TOKEN_KEY),
  getRefresh: () => localStorage.getItem(REFRESH_KEY),
  set: (access: string, refresh: string) => {
    localStorage.setItem(TOKEN_KEY, access);
    localStorage.setItem(REFRESH_KEY, refresh);
  },
  clear: () => {
    localStorage.removeItem(TOKEN_KEY);
    localStorage.removeItem(REFRESH_KEY);
  },
};

let refreshPromise: Promise<string | null> | null = null;

async function attemptRefresh(): Promise<string | null> {
  if (refreshPromise) return refreshPromise;
  refreshPromise = (async () => {
    const refreshToken = tokenStore.getRefresh();
    if (!refreshToken) return null;
    try {
      const resp = await fetch(`${API_BASE}/auth/refresh`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ refreshToken }),
        credentials: 'include',
      });
      if (!resp.ok) {
        tokenStore.clear();
        return null;
      }
      const payload = (await resp.json()) as ApiEnvelope<AuthResponse>;
      tokenStore.set(payload.data.accessToken, payload.data.refreshToken);
      return payload.data.accessToken;
    } catch {
      return null;
    } finally {
      refreshPromise = null;
    }
  })();
  return refreshPromise;
}

export async function apiRequest<T>(
  path: string,
  options: RequestInit = {},
  retryOn401 = true,
): Promise<T> {
  const headers = new Headers(options.headers);
  const accessToken = tokenStore.getAccess();
  if (accessToken && !headers.has('Authorization')) {
    headers.set('Authorization', `Bearer ${accessToken}`);
  }
  if (options.body && !(options.body instanceof FormData) && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json');
  }

  const resp = await fetch(`${API_BASE}${path}`, {
    ...options,
    headers,
    credentials: 'include',
  });

  if (resp.status === 401 && retryOn401 && !path.startsWith('/auth/login') && !path.startsWith('/auth/refresh')) {
    const refreshed = await attemptRefresh();
    if (refreshed) {
      return apiRequest<T>(path, options, false);
    }
  }

  if (resp.status === 204) {
    return undefined as T;
  }

  const text = await resp.text();
  let json: Record<string, unknown> | null = null;
  if (text) {
    try {
      json = JSON.parse(text) as Record<string, unknown>;
    } catch {
      // non-JSON response
    }
  }

  if (!resp.ok) {
    const detail = (json?.detail as string) || (json?.error as string) || (json?.title as string) || `Request failed (${resp.status})`;
    throw new ApiError(detail, resp.status, json?.errors as Record<string, string[]> | undefined);
  }

  if (json && 'data' in json) {
    return json.data as T;
  }
  return (json ?? text) as T;
}

export async function apiDownload(path: string, fallbackFilename: string): Promise<void> {
  const headers = new Headers();
  const accessToken = tokenStore.getAccess();
  if (accessToken) headers.set('Authorization', `Bearer ${accessToken}`);

  const resp = await fetch(`${API_BASE}${path}`, { headers, credentials: 'include' });
  if (!resp.ok) {
    throw new ApiError(`Download failed (${resp.status})`, resp.status);
  }
  const blob = await resp.blob();
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  const disposition = resp.headers.get('Content-Disposition');
  const match = disposition?.match(/filename="?([^"]+)"?/i);
  a.href = url;
  a.download = match?.[1] || fallbackFilename;
  document.body.appendChild(a);
  a.click();
  a.remove();
  URL.revokeObjectURL(url);
}
