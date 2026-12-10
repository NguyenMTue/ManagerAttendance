import { NextRequest, NextResponse } from 'next/server';
import {
  ACCESS_TOKEN_COOKIE,
  LEGACY_AUTH_FLAG_COOKIE,
  LEGACY_AUTH_ROLE_COOKIE,
  REFRESH_TOKEN_COOKIE,
} from '@/lib/jwt-edge';
import type { ApiResponse, AuthResponseDto } from '@/types';

export interface PublicSessionData {
  userId: string;
  email: string;
  role: string;
  roles: string[];
  employeeId?: number | null;
  expiration: string;
}

const SESSION_COOKIE_MAX_AGE_SECONDS = 60 * 60 * 24 * 7; // 7 days

export function getServerApiBaseUrl(): string {
  const raw =
    process.env.INTERNAL_API_URL ||
    process.env.NEXT_PUBLIC_API_URL ||
    'http://localhost:5000/api';
  return raw.replace(/\/+$/, '');
}

export function isSecureCookie(request?: NextRequest): boolean {
  if (process.env.COOKIE_SECURE === 'true') return true;
  if (process.env.COOKIE_SECURE === 'false') return false;
  if (request?.nextUrl?.protocol === 'https:') return true;
  const forwardedProto = request?.headers.get('x-forwarded-proto');
  if (forwardedProto === 'https') return true;
  return process.env.NODE_ENV === 'production';
}

export function setSessionCookies(
  response: NextResponse,
  token: string,
  refreshToken?: string | null,
  request?: NextRequest
): void {
  const secure = isSecureCookie(request);

  response.cookies.set(ACCESS_TOKEN_COOKIE, token, {
    httpOnly: true,
    sameSite: 'lax',
    secure,
    path: '/',
    maxAge: SESSION_COOKIE_MAX_AGE_SECONDS,
  });

  if (refreshToken) {
    response.cookies.set(REFRESH_TOKEN_COOKIE, refreshToken, {
      httpOnly: true,
      sameSite: 'lax',
      secure,
      path: '/',
      maxAge: SESSION_COOKIE_MAX_AGE_SECONDS,
    });
  }

  // Clean up legacy client-writable cookies from v1.0
  response.cookies.set(LEGACY_AUTH_FLAG_COOKIE, '', { path: '/', maxAge: 0 });
  response.cookies.set(LEGACY_AUTH_ROLE_COOKIE, '', { path: '/', maxAge: 0 });
}

export function clearSessionCookies(response: NextResponse): void {
  response.cookies.set(ACCESS_TOKEN_COOKIE, '', { httpOnly: true, sameSite: 'lax', path: '/', maxAge: 0 });
  response.cookies.set(REFRESH_TOKEN_COOKIE, '', { httpOnly: true, sameSite: 'lax', path: '/', maxAge: 0 });
  response.cookies.set(LEGACY_AUTH_FLAG_COOKIE, '', { path: '/', maxAge: 0 });
  response.cookies.set(LEGACY_AUTH_ROLE_COOKIE, '', { path: '/', maxAge: 0 });
}

export function toPublicSessionData(data: AuthResponseDto): PublicSessionData {
  return {
    userId: data.userId,
    email: data.email,
    role: data.role,
    roles: data.roles,
    employeeId: data.employeeId,
    expiration: data.expiration,
  };
}

export function forwardClientIpHeaders(request: NextRequest): Record<string, string> {
  const headers: Record<string, string> = {};
  const forwardedFor = request.headers.get('x-forwarded-for');
  if (forwardedFor) {
    headers['X-Forwarded-For'] = forwardedFor;
  }
  return headers;
}

export async function refreshTokensOnServer(
  refreshToken: string,
  request?: NextRequest
): Promise<AuthResponseDto | null> {
  try {
    const res = await fetch(`${getServerApiBaseUrl()}/auth/refresh-token`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        ...(request ? forwardClientIpHeaders(request) : {}),
      },
      body: JSON.stringify({ refreshToken }),
      cache: 'no-store',
    });

    if (!res.ok) {
      return null;
    }

    const payload = (await res.json()) as ApiResponse<AuthResponseDto>;
    if (!payload?.success || !payload.data?.token) {
      return null;
    }

    return payload.data;
  } catch {
    return null;
  }
}

export async function handleAuthCookieForward(
  request: NextRequest,
  backendPath: '/auth/login' | '/auth/register'
): Promise<NextResponse> {
  let bodyText: string;
  try {
    bodyText = await request.text();
  } catch {
    return NextResponse.json(
      { success: false, message: 'Invalid request body.', data: null },
      { status: 400 }
    );
  }

  let backendRes: Response;
  try {
    backendRes = await fetch(`${getServerApiBaseUrl()}${backendPath}`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        ...forwardClientIpHeaders(request),
      },
      body: bodyText,
      cache: 'no-store',
    });
  } catch {
    return NextResponse.json(
      { success: false, message: 'Không thể kết nối tới máy chủ API.', data: null },
      { status: 502 }
    );
  }

  const rawPayload = await backendRes.text();
  let parsed: ApiResponse<AuthResponseDto> | null = null;
  try {
    parsed = JSON.parse(rawPayload) as ApiResponse<AuthResponseDto>;
  } catch {
    parsed = null;
  }

  if (!backendRes.ok || !parsed?.data?.token) {
    return new NextResponse(rawPayload, {
      status: backendRes.status,
      headers: {
        'Content-Type': backendRes.headers.get('content-type') || 'application/json',
        'Cache-Control': 'no-store',
      },
    });
  }

  const sanitizedResponse = NextResponse.json(
    {
      success: parsed.success,
      message: parsed.message,
      data: toPublicSessionData(parsed.data),
    },
    {
      status: backendRes.status,
      headers: { 'Cache-Control': 'no-store' },
    }
  );

  setSessionCookies(sanitizedResponse, parsed.data.token, parsed.data.refreshToken, request);
  return sanitizedResponse;
}
