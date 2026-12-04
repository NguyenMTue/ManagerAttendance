import type { AuthResponseDto, RoleType, User } from '@/types';

const TOKEN_KEY = 'jwt_token';
const REFRESH_TOKEN_KEY = 'refresh_token';
const USER_INFO_KEY = 'user_info';

export const AUTH_COOKIE_FLAG = 'ma_auth';
export const AUTH_COOKIE_ROLE = 'ma_role';

export function getApiBaseUrl(): string {
  return process.env.NEXT_PUBLIC_API_URL || 'http://localhost:5000/api';
}

export function getHubBaseUrl(): string {
  const apiUrl = getApiBaseUrl();
  return apiUrl.replace(/\/api\/?$/i, '');
}

export function getAccessToken(): string | null {
  if (typeof window === 'undefined') return null;
  return localStorage.getItem(TOKEN_KEY);
}

export function getRefreshToken(): string | null {
  if (typeof window === 'undefined') return null;
  return localStorage.getItem(REFRESH_TOKEN_KEY);
}

export function getStoredUser(): User | null {
  if (typeof window === 'undefined') return null;
  const raw = localStorage.getItem(USER_INFO_KEY);
  if (!raw) return null;
  try {
    return JSON.parse(raw) as User;
  } catch {
    return null;
  }
}

export function syncAuthCookies(role: string): void {
  if (typeof document === 'undefined') return;
  const maxAge = 60 * 60 * 24 * 7; // 7 days (matches default refresh token lifetime)
  document.cookie = `${AUTH_COOKIE_FLAG}=1; Path=/; Max-Age=${maxAge}; SameSite=Lax`;
  document.cookie = `${AUTH_COOKIE_ROLE}=${encodeURIComponent(role)}; Path=/; Max-Age=${maxAge}; SameSite=Lax`;
}

export function clearAuthCookies(): void {
  if (typeof document === 'undefined') return;
  document.cookie = `${AUTH_COOKIE_FLAG}=; Path=/; Max-Age=0; SameSite=Lax`;
  document.cookie = `${AUTH_COOKIE_ROLE}=; Path=/; Max-Age=0; SameSite=Lax`;
}

export function saveAuthSession(data: AuthResponseDto, existingUser?: Partial<User>): User {
  const normalizedRole = (data.role || 'Employee') as RoleType;
  const userObj: User = {
    id: data.userId,
    email: data.email,
    role: normalizedRole,
    roles: data.roles,
    employeeId: data.employeeId ?? existingUser?.employeeId,
    firstName: existingUser?.firstName,
    lastName: existingUser?.lastName,
  };

  if (typeof window !== 'undefined') {
    localStorage.setItem(TOKEN_KEY, data.token);
    if (data.refreshToken) {
      localStorage.setItem(REFRESH_TOKEN_KEY, data.refreshToken);
    }
    localStorage.setItem(USER_INFO_KEY, JSON.stringify(userObj));
    syncAuthCookies(normalizedRole);
  }

  return userObj;
}

export function saveStoredUser(user: User): void {
  if (typeof window !== 'undefined') {
    localStorage.setItem(USER_INFO_KEY, JSON.stringify(user));
    syncAuthCookies(user.role);
  }
}

export function clearAuthSession(): void {
  if (typeof window !== 'undefined') {
    localStorage.removeItem(TOKEN_KEY);
    localStorage.removeItem(REFRESH_TOKEN_KEY);
    localStorage.removeItem(USER_INFO_KEY);
    clearAuthCookies();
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
