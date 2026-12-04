'use client';

import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
  type ReactNode,
} from 'react';
import { useRouter } from 'next/navigation';
import { useQueryClient } from '@tanstack/react-query';
import { apiClient } from '@/lib/axios';
import {
  clearAuthSession,
  getAccessToken,
  getRefreshToken,
  getStoredUser,
  saveAuthSession,
  saveStoredUser,
  syncAuthCookies,
} from '@/lib/auth-storage';
import type {
  ApiResponse,
  AuthResponseDto,
  ChangePasswordDto,
  CurrentUserDto,
  LoginDto,
  RegisterDto,
  RoleType,
  User,
} from '@/types';

interface AuthContextValue {
  user: User | null;
  currentUser: CurrentUserDto | null;
  isLoading: boolean;
  isAuthenticated: boolean;
  login: (dto: LoginDto, redirectTo?: string | null) => Promise<AuthResponseDto>;
  register: (dto: RegisterDto) => Promise<AuthResponseDto>;
  logout: () => Promise<void>;
  changePassword: (dto: ChangePasswordDto) => Promise<void>;
  refreshProfile: () => Promise<CurrentUserDto | null>;
}

const AuthContext = createContext<AuthContextValue | undefined>(undefined);

function isSafeRelativeRedirect(target?: string | null): target is string {
  return Boolean(target && target.startsWith('/') && !target.startsWith('//') && !target.startsWith('/login'));
}

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<User | null>(null);
  const [currentUser, setCurrentUser] = useState<CurrentUserDto | null>(null);
  const [isLoading, setIsLoading] = useState(true);
  const router = useRouter();
  const queryClient = useQueryClient();

  const refreshProfile = useCallback(async (): Promise<CurrentUserDto | null> => {
    const token = getAccessToken();
    if (!token) {
      return null;
    }

    try {
      const response = await apiClient.get<ApiResponse<CurrentUserDto>>('/auth/me');
      const profile = response.data.data;
      if (!profile) return null;

      setCurrentUser(profile);
      const syncedUser: User = {
        id: profile.userId,
        email: profile.email,
        role: (profile.role || 'Employee') as RoleType,
        roles: profile.roles,
        employeeId: profile.employeeId ?? undefined,
        firstName: profile.firstName ?? undefined,
        lastName: profile.lastName ?? undefined,
      };
      setUser(syncedUser);
      saveStoredUser(syncedUser);
      return profile;
    } catch {
      return null;
    }
  }, []);

  useEffect(() => {
    let active = true;

    async function hydrateSession() {
      const token = getAccessToken();
      const stored = getStoredUser();

      if (token && stored) {
        syncAuthCookies(stored.role);
        if (active) {
          setUser(stored);
          setIsLoading(false);
        }
        await refreshProfile();
      } else if (token) {
        const profile = await refreshProfile();
        if (!profile && active) {
          clearAuthSession();
          setUser(null);
        }
        if (active) {
          setIsLoading(false);
        }
      } else {
        clearAuthSession();
        if (active) {
          setUser(null);
          setIsLoading(false);
        }
      }
    }

    void hydrateSession();
    return () => {
      active = false;
    };
  }, [refreshProfile]);

  const login = useCallback(
    async (dto: LoginDto, redirectTo?: string | null): Promise<AuthResponseDto> => {
      const response = await apiClient.post<ApiResponse<AuthResponseDto>>('/auth/login', dto);
      const data = response.data.data;
      const userObj = saveAuthSession(data);
      setUser(userObj);
      void refreshProfile();
      router.push(isSafeRelativeRedirect(redirectTo) ? redirectTo : '/dashboard');
      return data;
    },
    [refreshProfile, router]
  );

  const register = useCallback(
    async (dto: RegisterDto): Promise<AuthResponseDto> => {
      const response = await apiClient.post<ApiResponse<AuthResponseDto>>('/auth/register', dto);
      const data = response.data.data;
      const userObj = saveAuthSession(data);
      setUser(userObj);
      void refreshProfile();
      router.push('/dashboard');
      return data;
    },
    [refreshProfile, router]
  );

  const logout = useCallback(async () => {
    const refreshToken = getRefreshToken();
    try {
      if (getAccessToken()) {
        await apiClient.post('/auth/logout', { refreshToken, revokeAll: !refreshToken });
      }
    } catch {
      // Ignore network/token errors when clearing local session
    } finally {
      clearAuthSession();
      setUser(null);
      setCurrentUser(null);
      queryClient.clear();
      router.push('/login');
    }
  }, [queryClient, router]);

  const changePassword = useCallback(async (dto: ChangePasswordDto) => {
    await apiClient.post<ApiResponse<unknown>>('/auth/change-password', dto);
  }, []);

  const value = useMemo<AuthContextValue>(
    () => ({
      user,
      currentUser,
      isLoading,
      isAuthenticated: Boolean(user),
      login,
      register,
      logout,
      changePassword,
      refreshProfile,
    }),
    [user, currentUser, isLoading, login, register, logout, changePassword, refreshProfile]
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuthContext(): AuthContextValue {
  const ctx = useContext(AuthContext);
  if (!ctx) {
    throw new Error('useAuth must be used within AuthProvider');
  }
  return ctx;
}
