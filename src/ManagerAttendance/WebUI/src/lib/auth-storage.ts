const LEGACY_TOKEN_KEY = 'jwt_token';
const LEGACY_REFRESH_TOKEN_KEY = 'refresh_token';
const LEGACY_USER_INFO_KEY = 'user_info';
const LEGACY_COOKIE_FLAG = 'ma_auth';
const LEGACY_COOKIE_ROLE = 'ma_role';

export function getApiBaseUrl(): string {
  return process.env.NEXT_PUBLIC_API_URL || 'http://localhost:5000/api';
}

export function getHubBaseUrl(): string {
  const apiUrl = getApiBaseUrl();
  return apiUrl.replace(/\/api\/?$/i, '');
}

export function clearLegacyClientStorage(): void {
  if (typeof window !== 'undefined') {
    localStorage.removeItem(LEGACY_TOKEN_KEY);
    localStorage.removeItem(LEGACY_REFRESH_TOKEN_KEY);
    localStorage.removeItem(LEGACY_USER_INFO_KEY);
  }
  if (typeof document !== 'undefined') {
    document.cookie = `${LEGACY_COOKIE_FLAG}=; Path=/; Max-Age=0; SameSite=Lax`;
    document.cookie = `${LEGACY_COOKIE_ROLE}=; Path=/; Max-Age=0; SameSite=Lax`;
  }
}

export function isManagementRole(role?: string | null): boolean {
  return role === 'Admin' || role === 'Director' || role === 'HR' || role === 'Manager';
}

export function isCanManageEmployeesRole(role?: string | null): boolean {
  return role === 'Admin' || role === 'HR' || role === 'Manager';
}

export function isAdminOrHR(role?: string | null): boolean {
  return role === 'Admin' || role === 'HR';
}

export function isExecutiveRole(role?: string | null): boolean {
  return role === 'Admin' || role === 'Director';
}

export function isAdminRole(role?: string | null): boolean {
  return role === 'Admin';
}

interface ApiErrorPayload {
  message?: string;
  errors?: string[];
}

export function getErrorMessage(error: unknown, fallback = 'Đã xảy ra lỗi không mong muốn.'): string {
  if (!error || typeof error !== 'object') return fallback;
  const axiosErr = error as {
    response?: { data?: ApiErrorPayload; status?: number };
    message?: string;
  };

  const payload = axiosErr.response?.data;
  if (payload?.errors && payload.errors.length > 0) {
    return payload.errors.join(' ');
  }
  if (payload?.message) {
    return payload.message;
  }
  if (axiosErr.message) {
    return axiosErr.message;
  }
  return fallback;
}
