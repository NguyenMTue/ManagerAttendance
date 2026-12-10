import { NextRequest, NextResponse } from 'next/server';
import { ACCESS_TOKEN_COOKIE, REFRESH_TOKEN_COOKIE } from '@/lib/jwt-edge';
import { clearSessionCookies, forwardClientIpHeaders, getServerApiBaseUrl } from '@/lib/server-auth';

export async function POST(request: NextRequest) {
  const accessToken = request.cookies.get(ACCESS_TOKEN_COOKIE)?.value;
  const refreshToken = request.cookies.get(REFRESH_TOKEN_COOKIE)?.value;

  if (accessToken) {
    try {
      await fetch(`${getServerApiBaseUrl()}/auth/logout`, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          Authorization: `Bearer ${accessToken}`,
          ...forwardClientIpHeaders(request),
        },
        body: JSON.stringify({
          refreshToken: refreshToken ?? null,
          revokeAll: !refreshToken,
        }),
        cache: 'no-store',
      });
    } catch {
      // Ignore upstream errors when clearing local session cookies
    }
  }

  const response = NextResponse.json(
    { success: true, message: 'Logged out successfully.', data: { loggedOut: true } },
    { status: 200, headers: { 'Cache-Control': 'no-store' } }
  );

  clearSessionCookies(response);
  return response;
}
