import axios, { AxiosError, InternalAxiosRequestConfig } from 'axios';
import type { ApiResponse, AuthResponseDto } from '@/types';
import {
  clearAuthSession,
  getAccessToken,
  getApiBaseUrl,
  getRefreshToken,
  getStoredUser,
  saveAuthSession,
} from '@/lib/auth-storage';

const API_BASE_URL = getApiBaseUrl();

export const apiClient = axios.create({
  baseURL: API_BASE_URL,
  headers: {
    'Content-Type': 'application/json',
  },
});

interface RetryableRequestConfig extends InternalAxiosRequestConfig {
  _retry?: boolean;
}

let refreshPromise: Promise<string | null> | null = null;

async function refreshAccessToken(): Promise<string | null> {
  const refreshToken = getRefreshToken();
  if (!refreshToken) {
    return null;
  }

  try {
    const response = await axios.post<ApiResponse<AuthResponseDto>>(
      `${API_BASE_URL}/auth/refresh-token`,
      { refreshToken },
      { headers: { 'Content-Type': 'application/json' } }
    );

    const payload = response.data?.data;
    if (!payload?.token) {
      return null;
    }

    const existingUser = getStoredUser() ?? undefined;
    saveAuthSession(payload, existingUser);
    return payload.token;
  } catch {
    return null;
  }
}

function isAuthEndpoint(url?: string): boolean {
  if (!url) return false;
  return (
    url.includes('/auth/login') ||
    url.includes('/auth/register') ||
    url.includes('/auth/refresh-token')
  );
}

function redirectToLogin(): void {
  clearAuthSession();
  if (typeof window !== 'undefined' && !window.location.pathname.startsWith('/login')) {
    const current = window.location.pathname + window.location.search;
    const target = current && current !== '/' ? `/login?redirect=${encodeURIComponent(current)}` : '/login';
    window.location.href = target;
  }
}

apiClient.interceptors.request.use(
  (config) => {
    if (typeof window !== 'undefined') {
      const token = getAccessToken();
      if (token && config.headers) {
        config.headers.Authorization = `Bearer ${token}`;
      }
    }
    return config;
  },
  (error) => Promise.reject(error)
);

apiClient.interceptors.response.use(
  (response) => response,
  async (error: AxiosError) => {
    const originalRequest = error.config as RetryableRequestConfig | undefined;
    const status = error.response?.status;

    if (
      status === 401 &&
      originalRequest &&
      !originalRequest._retry &&
      !isAuthEndpoint(originalRequest.url) &&
      typeof window !== 'undefined'
    ) {
      originalRequest._retry = true;

      if (!refreshPromise) {
        refreshPromise = refreshAccessToken().finally(() => {
          refreshPromise = null;
        });
      }

      const newToken = await refreshPromise;
      if (newToken) {
        if (originalRequest.headers) {
          originalRequest.headers.Authorization = `Bearer ${newToken}`;
        }
        return apiClient(originalRequest);
      }

      redirectToLogin();
    }

    return Promise.reject(error);
  }
);
