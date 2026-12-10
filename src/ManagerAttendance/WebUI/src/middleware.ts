import { NextRequest, NextResponse } from 'next/server';
import {
  ACCESS_TOKEN_COOKIE,
  LEGACY_AUTH_FLAG_COOKIE,
  LEGACY_AUTH_ROLE_COOKIE,
  REFRESH_TOKEN_COOKIE,
  verifyAccessTokenEdge,
} from '@/lib/jwt-edge';

const MANAGEMENT_ROUTES = ['/attendance-management', '/employees', '/reports'];
const EXECUTIVE_ROUTES = ['/audit-logs'];
const PROTECTED_ROUTES = [
  '/dashboard',
  '/my-attendance',
  '/attendance-management',
  '/employees',
  '/departments',
  '/positions',
  '/shifts',
  '/holidays',
  '/leave',
  '/overtime',
  '/reports',
  '/profile',
  '/audit-logs',
];

function matchesPrefix(pathname: string, prefixes: string[]): boolean {
  return prefixes.some((prefix) => pathname === prefix || pathname.startsWith(`${prefix}/`));
}

function clearAuthCookiesOnResponse(response: NextResponse): void {
  response.cookies.set(ACCESS_TOKEN_COOKIE, '', { httpOnly: true, path: '/', maxAge: 0 });
  response.cookies.set(REFRESH_TOKEN_COOKIE, '', { httpOnly: true, path: '/', maxAge: 0 });
  response.cookies.set(LEGACY_AUTH_FLAG_COOKIE, '', { path: '/', maxAge: 0 });
  response.cookies.set(LEGACY_AUTH_ROLE_COOKIE, '', { path: '/', maxAge: 0 });
}

export async function middleware(request: NextRequest) {
  const { pathname, search } = request.nextUrl;
  const accessToken = request.cookies.get(ACCESS_TOKEN_COOKIE)?.value;
  const refreshToken = request.cookies.get(REFRESH_TOKEN_COOKIE)?.value;

  const verified = await verifyAccessTokenEdge(accessToken);
  const isAuth = verified.valid && (!verified.expired || Boolean(refreshToken));
  const role = verified.role;

  if (pathname === '/login' || pathname.startsWith('/login/')) {
    if (isAuth) {
      return NextResponse.redirect(new URL('/dashboard', request.url));
    }
    return NextResponse.next();
  }

  if (matchesPrefix(pathname, PROTECTED_ROUTES)) {
    if (!isAuth) {
      const loginUrl = new URL('/login', request.url);
      if (pathname !== '/dashboard') {
        loginUrl.searchParams.set('redirect', `${pathname}${search}`);
      }
      const redirectRes = NextResponse.redirect(loginUrl);
      if (accessToken || refreshToken) {
        clearAuthCookiesOnResponse(redirectRes);
      }
      return redirectRes;
    }

    if (matchesPrefix(pathname, EXECUTIVE_ROUTES)) {
      if (role !== 'Admin' && role !== 'Director') {
        return NextResponse.redirect(new URL('/dashboard', request.url));
      }
    }

    if (matchesPrefix(pathname, MANAGEMENT_ROUTES)) {
      if (!['Admin', 'Director', 'HR', 'Manager'].includes(role)) {
        return NextResponse.redirect(new URL('/dashboard', request.url));
      }
    }
  }

  return NextResponse.next();
}

export const config = {
  matcher: [
    '/login',
    '/dashboard/:path*',
    '/my-attendance/:path*',
    '/attendance-management/:path*',
    '/employees/:path*',
    '/departments/:path*',
    '/positions/:path*',
    '/shifts/:path*',
    '/holidays/:path*',
    '/leave/:path*',
    '/overtime/:path*',
    '/reports/:path*',
    '/profile/:path*',
    '/audit-logs/:path*',
  ],
};
