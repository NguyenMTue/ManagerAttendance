import axios, { AxiosError, InternalAxiosRequestConfig } from 'axios';
import { clearLegacyClientStorage } from '@/lib/auth-storage';

export const apiClient = axios.create({
  baseURL: '/api/proxy',
  withCredentials: true,
  headers: {
    'Content-Type': 'application/json',
  },
});

interface RetryableRequestConfig extends InternalAxiosRequestConfig {
  _retry?: boolean;
}

let refreshPromise: Promise<boolean> | null = null;

async function refreshSessionCookie(): Promise<boolean> {
  try {
    const response = await axios.post('/api/session/refresh', {}, { withCredentials: true });
    return response.status >= 200 && response.status < 300;
  } catch {
    return false;
  }
}

async function redirectToLogin(): Promise<void> {
  clearLegacyClientStorage();
  try {
    await axios.post('/api/session/logout', {}, { withCredentials: true });
  } catch {
    // Ignore logout errors during forced redirect
  }
  if (typeof window !== 'undefined' && !window.location.pathname.startsWith('/login')) {
    const current = window.location.pathname + window.location.search;
    const target = current && current !== '/' ? `/login?redirect=${encodeURIComponent(current)}` : '/login';
    window.location.href = target;
  }
}

apiClient.interceptors.response.use(
  (response) => response,
  async (error: AxiosError) => {
    const originalRequest = error.config as RetryableRequestConfig | undefined;
    const status = error.response?.status;

    if (
      status === 401 &&
      originalRequest &&
      !originalRequest._retry &&
      typeof window !== 'undefined'
    ) {
      originalRequest._retry = true;

      if (!refreshPromise) {
        refreshPromise = refreshSessionCookie().finally(() => {
          refreshPromise = null;
        });
      }

      const refreshed = await refreshPromise;
      if (refreshed) {
        return apiClient(originalRequest);
      }

      await redirectToLogin();
    }

    return Promise.reject(error);
  }
);
