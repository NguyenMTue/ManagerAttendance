import { NextRequest, NextResponse } from 'next/server';
import { ACCESS_TOKEN_COOKIE, REFRESH_TOKEN_COOKIE } from '@/lib/jwt-edge';
import {
  clearSessionCookies,
  forwardClientIpHeaders,
  getServerApiBaseUrl,
  refreshTokensOnServer,
  setSessionCookies,
} from '@/lib/server-auth';
import type { AuthResponseDto } from '@/types';

async function fetchMeFromBackend(token: string, request: NextRequest): Promise<Response> {
  return fetch(`${getServerApiBaseUrl()}/auth/me`, {
    method: 'GET',
    headers: {
      Accept: 'application/json',
      Authorization: `Bearer ${token}`,
      ...forwardClientIpHeaders(request),
    },
    cache: 'no-store',
  });
}

export async function GET(request: NextRequest) {
  let accessToken = request.cookies.get(ACCESS_TOKEN_COOKIE)?.value;
  const refreshToken = request.cookies.get(REFRESH_TOKEN_COOKIE)?.value;

  let rotatedTokens: AuthResponseDto | null = null;
  let backendRes: Response | null = null;

  if (accessToken) {
    try {
      backendRes = await fetchMeFromBackend(accessToken, request);
    } catch {
      return NextResponse.json(
        { success: false, message: 'Không thể kết nối tới máy chủ API.', data: null },
        { status: 502, headers: { 'Cache-Control': 'no-store' } }
      );
    }
  }

  if ((!backendRes || backendRes.status === 401) && refreshToken) {
    rotatedTokens = await refreshTokensOnServer(refreshToken, request);
    if (rotatedTokens) {
      accessToken = rotatedTokens.token;
      try {
        backendRes = await fetchMeFromBackend(accessToken, request);
      } catch {
        return NextResponse.json(
          { success: false, message: 'Không thể kết nối tới máy chủ API.', data: null },
          { status: 502, headers: { 'Cache-Control': 'no-store' } }
        );
      }
    }
  }

  if (!backendRes || backendRes.status === 401) {
    const res = NextResponse.json(
      { success: false, message: 'Unauthenticated.', data: null },
      { status: 401, headers: { 'Cache-Control': 'no-store' } }
    );
    clearSessionCookies(res);
    return res;
  }

  const rawBody = await backendRes.text();
  const response = new NextResponse(rawBody, {
    status: backendRes.status,
    headers: {
      'Content-Type': backendRes.headers.get('content-type') || 'application/json',
      'Cache-Control': 'no-store',
    },
  });

  if (rotatedTokens) {
    setSessionCookies(response, rotatedTokens.token, rotatedTokens.refreshToken, request);
  }

  return response;
}
