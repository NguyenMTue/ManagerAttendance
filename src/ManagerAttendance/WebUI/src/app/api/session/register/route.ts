import { NextRequest } from 'next/server';
import { handleAuthCookieForward } from '@/lib/server-auth';

export async function POST(request: NextRequest) {
  return handleAuthCookieForward(request, '/auth/register');
}
