import { NextRequest, NextResponse } from 'next/server';
import {
  ACCESS_TOKEN_COOKIE,
  REFRESH_TOKEN_COOKIE,
  verifyAccessTokenEdge,
} from '@/lib/jwt-edge';
import {
  clearSessionCookies,
  forwardClientIpHeaders,
  getServerApiBaseUrl,
  isSecureCookie,
  refreshTokensOnServer,
  setSessionCookies,
} from '@/lib/server-auth';
import type { ApiResponse, AuthResponseDto } from '@/types';

const HANGFIRE_COOKIE_NAME = 'ma_hangfire_session';

interface HangfireSessionPayload {
  url: string;
  expiresAt: string;
  sessionToken: string;
}

export async function POST(request: NextRequest) {
  let accessToken = request.cookies.get(ACCESS_TOKEN_COOKIE)?.value;
  const refreshToken = request.cookies.get(REFRESH_TOKEN_COOKIE)?.value;
  let rotated: AuthResponseDto | null = null;

  const verified = await verifyAccessTokenEdge(accessToken);
  if ((!accessToken || !verified.valid || verified.expired) && refreshToken) {
    rotated = await refreshTokensOnServer(refreshToken, request);
    if (rotated?.token) {
      accessToken = rotated.token;
    }
  }

  if (!accessToken) {
    const unauthorized = NextResponse.json(
      { success: false, message: 'Unauthorized.', data: null },
      { status: 401, headers: { 'Cache-Control': 'no-store' } }
    );
    clearSessionCookies(unauthorized);
    return unauthorized;
  }

  let backendRes: Response;
  try {
    backendRes = await fetch(`${getServerApiBaseUrl()}/auth/hangfire-session`, {
      method: 'POST',
      headers: {
        Authorization: `Bearer ${accessToken}`,
        Accept: 'application/json',
        ...forwardClientIpHeaders(request),
      },
      cache: 'no-store',
    });
  } catch {
    return NextResponse.json(
      { success: false, message: 'Không thể kết nối tới máy chủ API.', data: null },
      { status: 502, headers: { 'Cache-Control': 'no-store' } }
    );
  }

  if (!backendRes.ok) {
    const errText = await backendRes.text();
    return new NextResponse(errText, {
      status: backendRes.status,
      headers: {
        'Content-Type': backendRes.headers.get('content-type') || 'application/json',
        'Cache-Control': 'no-store',
      },
    });
  }

  const payload = (await backendRes.json()) as ApiResponse<HangfireSessionPayload>;
  const data = payload?.data;
  if (!data?.sessionToken) {
    return NextResponse.json(
      { success: false, message: 'Failed to create Hangfire session.', data: null },
      { status: 502, headers: { 'Cache-Control': 'no-store' } }
    );
  }

  const response = NextResponse.json(
    {
      success: true,
      message: payload.message,
      data: {
        url: data.url,
        expiresAt: data.expiresAt,
      },
    },
    { status: 200, headers: { 'Cache-Control': 'no-store' } }
  );

  if (rotated) {
    setSessionCookies(response, rotated.token, rotated.refreshToken, request);
  }

  response.cookies.set(HANGFIRE_COOKIE_NAME, data.sessionToken, {
    httpOnly: true,
    sameSite: 'lax',
    secure: isSecureCookie(request),
    path: '/hangfire',
    maxAge: 30 * 60,
  });

  return response;
}
