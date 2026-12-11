import { NextRequest, NextResponse } from 'next/server';
import { ACCESS_TOKEN_COOKIE } from '@/lib/jwt-edge';
import { forwardClientIpHeaders, getServerApiBaseUrl } from '@/lib/server-auth';

type RouteContext = {
  params: Promise<{ path: string[] }>;
};

function isSafePathSegments(segments: string[]): boolean {
  if (!segments || segments.length === 0) return false;
  return segments.every(
    (seg) =>
      seg.length > 0 &&
      seg !== '.' &&
      seg !== '..' &&
      !seg.includes('..') &&
      !seg.includes('\\') &&
      !seg.includes('://')
  );
}

async function handleProxy(request: NextRequest, context: RouteContext): Promise<NextResponse> {
  const { path } = await context.params;
  if (!isSafePathSegments(path)) {
    return NextResponse.json(
      { success: false, message: 'Invalid proxy path.', data: null },
      { status: 400 }
    );
  }

  const targetUrl = `${getServerApiBaseUrl()}/${path.map(encodeURIComponent).join('/')}${request.nextUrl.search}`;
  const accessToken = request.cookies.get(ACCESS_TOKEN_COOKIE)?.value;

  const headers = new Headers();
  const contentType = request.headers.get('content-type');
  if (contentType) {
    headers.set('content-type', contentType);
  }
  const accept = request.headers.get('accept');
  if (accept) {
    headers.set('accept', accept);
  }
  if (accessToken) {
    headers.set('authorization', `Bearer ${accessToken}`);
  }
  const ipHeaders = forwardClientIpHeaders(request);
  for (const [k, v] of Object.entries(ipHeaders)) {
    headers.set(k, v);
  }

  const method = request.method.toUpperCase();
  let body: ArrayBuffer | undefined;
  if (method !== 'GET' && method !== 'HEAD') {
    const raw = await request.arrayBuffer();
    if (raw.byteLength > 0) {
      body = raw;
    }
  }

  let backendRes: Response;
  try {
    backendRes = await fetch(targetUrl, {
      method,
      headers,
      body,
      cache: 'no-store',
    });
  } catch {
    return NextResponse.json(
      { success: false, message: 'Không thể kết nối tới máy chủ API.', data: null },
      { status: 502, headers: { 'Cache-Control': 'no-store' } }
    );
  }

  const responseHeaders = new Headers();
  const resContentType = backendRes.headers.get('content-type');
  if (resContentType) {
    responseHeaders.set('content-type', resContentType);
  }
  const contentDisposition = backendRes.headers.get('content-disposition');
  if (contentDisposition) {
    responseHeaders.set('content-disposition', contentDisposition);
  }
  responseHeaders.set('cache-control', 'no-store');

  const responseBuffer = await backendRes.arrayBuffer();
  return new NextResponse(responseBuffer, {
    status: backendRes.status,
    headers: responseHeaders,
  });
}

export async function GET(request: NextRequest, context: RouteContext) {
  return handleProxy(request, context);
}

export async function POST(request: NextRequest, context: RouteContext) {
  return handleProxy(request, context);
}

export async function PUT(request: NextRequest, context: RouteContext) {
  return handleProxy(request, context);
}

export async function PATCH(request: NextRequest, context: RouteContext) {
  return handleProxy(request, context);
}

export async function DELETE(request: NextRequest, context: RouteContext) {
  return handleProxy(request, context);
}
