import { NextRequest, NextResponse } from 'next/server';
import { REFRESH_TOKEN_COOKIE } from '@/lib/jwt-edge';
import {
  clearSessionCookies,
  refreshTokensOnServer,
  setSessionCookies,
  toPublicSessionData,
} from '@/lib/server-auth';

export async function POST(request: NextRequest) {
  const refreshToken = request.cookies.get(REFRESH_TOKEN_COOKIE)?.value;
  if (!refreshToken) {
    const res = NextResponse.json(
      { success: false, message: 'Refresh token is missing.', data: null },
      { status: 401, headers: { 'Cache-Control': 'no-store' } }
    );
    clearSessionCookies(res);
    return res;
  }

  const rotated = await refreshTokensOnServer(refreshToken, request);
  if (!rotated) {
    const res = NextResponse.json(
      { success: false, message: 'Session expired. Please login again.', data: null },
      { status: 401, headers: { 'Cache-Control': 'no-store' } }
    );
    clearSessionCookies(res);
    return res;
  }

  const response = NextResponse.json(
    {
      success: true,
      message: 'Token refreshed successfully.',
      data: toPublicSessionData(rotated),
    },
    { status: 200, headers: { 'Cache-Control': 'no-store' } }
  );

  setSessionCookies(response, rotated.token, rotated.refreshToken, request);
  return response;
}
