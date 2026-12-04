import { NextRequest, NextResponse } from 'next/server';
import { AUTH_COOKIE_FLAG, AUTH_COOKIE_ROLE } from '@/lib/auth-storage';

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

export function middleware(request: NextRequest) {
  const { pathname, search } = request.nextUrl;
  const isAuth = request.cookies.get(AUTH_COOKIE_FLAG)?.value === '1';
  const role = decodeURIComponent(request.cookies.get(AUTH_COOKIE_ROLE)?.value || '');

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
      return NextResponse.redirect(loginUrl);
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
