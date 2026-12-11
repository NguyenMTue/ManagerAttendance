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
import axios from 'axios';
import { useQueryClient } from '@tanstack/react-query';
import { apiClient } from '@/lib/axios';
import { clearLegacyClientStorage } from '@/lib/auth-storage';
import type {
  ApiResponse,
  ChangePasswordDto,
  CurrentUserDto,
  LoginDto,
  RegisterDto,
  RoleType,
  User,
} from '@/types';

interface SessionResponseDto {
  userId: string;
  email: string;
  role: RoleType | string;
  roles: string[];
  employeeId?: number | null;
  expiration?: string;
}

interface AuthContextValue {
  user: User | null;
  currentUser: CurrentUserDto | null;
  isLoading: boolean;
  isAuthenticated: boolean;
  login: (dto: LoginDto, redirectTo?: string | null) => Promise<User>;
  register: (dto: RegisterDto) => Promise<User>;
  logout: () => Promise<void>;
  changePassword: (dto: ChangePasswordDto) => Promise<void>;
  refreshProfile: () => Promise<CurrentUserDto | null>;
}

const AuthContext = createContext<AuthContextValue | undefined>(undefined);

function isSafeRelativeRedirect(target?: string | null): target is string {
  return Boolean(target && target.startsWith('/') && !target.startsWith('//') && !target.startsWith('/login'));
}

function mapCurrentUserToUser(profile: CurrentUserDto): User {
  return {
    id: profile.userId,
    email: profile.email,
    role: (profile.role || 'Employee') as RoleType,
    roles: profile.roles,
    employeeId: profile.employeeId ?? undefined,
    firstName: profile.firstName ?? undefined,
    lastName: profile.lastName ?? undefined,
  };
}

function mapSessionToUser(session: SessionResponseDto): User {
  return {
    id: session.userId,
    email: session.email,
    role: (session.role || 'Employee') as RoleType,
    roles: session.roles,
    employeeId: session.employeeId ?? undefined,
  };
}

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<User | null>(null);
  const [currentUser, setCurrentUser] = useState<CurrentUserDto | null>(null);
  const [isLoading, setIsLoading] = useState(true);
  const router = useRouter();
  const queryClient = useQueryClient();

  const refreshProfile = useCallback(async (): Promise<CurrentUserDto | null> => {
    try {
      const response = await axios.get<ApiResponse<CurrentUserDto>>('/api/session/me', {
        withCredentials: true,
      });
      const profile = response.data?.data;
      if (!profile) return null;

      setCurrentUser(profile);
      setUser(mapCurrentUserToUser(profile));
      return profile;
    } catch {
      return null;
    }
  }, []);

  useEffect(() => {
    let active = true;

    async function hydrateSession() {
      clearLegacyClientStorage();
      const profile = await refreshProfile();
      if (!active) return;

      if (!profile) {
        setUser(null);
        setCurrentUser(null);
      }
      setIsLoading(false);
    }

    void hydrateSession();
    return () => {
      active = false;
    };
  }, [refreshProfile]);

  const login = useCallback(
    async (dto: LoginDto, redirectTo?: string | null): Promise<User> => {
      clearLegacyClientStorage();
      const response = await axios.post<ApiResponse<SessionResponseDto>>('/api/session/login', dto, {
        withCredentials: true,
      });
      const data = response.data.data;
      const userObj = mapSessionToUser(data);
      setUser(userObj);
      void refreshProfile();
      router.push(isSafeRelativeRedirect(redirectTo) ? redirectTo : '/dashboard');
      return userObj;
    },
    [refreshProfile, router]
  );

  const register = useCallback(
    async (dto: RegisterDto): Promise<User> => {
      clearLegacyClientStorage();
      const response = await axios.post<ApiResponse<SessionResponseDto>>('/api/session/register', dto, {
        withCredentials: true,
      });
      const data = response.data.data;
      const userObj = mapSessionToUser(data);
      setUser(userObj);
      void refreshProfile();
      router.push('/dashboard');
      return userObj;
    },
    [refreshProfile, router]
  );

  const logout = useCallback(async () => {
    try {
      await axios.post('/api/session/logout', {}, { withCredentials: true });
    } catch {
      // Ignore network/token errors when clearing session
    } finally {
      clearLegacyClientStorage();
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
