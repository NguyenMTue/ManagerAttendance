import { NextRequest, NextResponse } from 'next/server';
import {
  ACCESS_TOKEN_COOKIE,
  REFRESH_TOKEN_COOKIE,
  verifyAccessTokenEdge,
} from '@/lib/jwt-edge';
import {
  clearSessionCookies,
  refreshTokensOnServer,
  setSessionCookies,
} from '@/lib/server-auth';

export async function GET(request: NextRequest) {
  const accessToken = request.cookies.get(ACCESS_TOKEN_COOKIE)?.value;
  const refreshToken = request.cookies.get(REFRESH_TOKEN_COOKIE)?.value;

  if (accessToken) {
    const verified = await verifyAccessTokenEdge(accessToken);
    if (verified.valid && !verified.expired) {
      return NextResponse.json(
        { token: accessToken },
        { status: 200, headers: { 'Cache-Control': 'no-store' } }
      );
    }
  }

  if (refreshToken) {
    const rotated = await refreshTokensOnServer(refreshToken, request);
    if (rotated?.token) {
      const response = NextResponse.json(
        { token: rotated.token },
        { status: 200, headers: { 'Cache-Control': 'no-store' } }
      );
      setSessionCookies(response, rotated.token, rotated.refreshToken, request);
      return response;
    }
  }

  const unauthorized = NextResponse.json(
    { token: null },
    { status: 401, headers: { 'Cache-Control': 'no-store' } }
  );
  clearSessionCookies(unauthorized);
  return unauthorized;
}
