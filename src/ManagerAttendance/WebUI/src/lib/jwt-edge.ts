export const ACCESS_TOKEN_COOKIE = 'ma_access_token';
export const REFRESH_TOKEN_COOKIE = 'ma_refresh_token';
export const LEGACY_AUTH_FLAG_COOKIE = 'ma_auth';
export const LEGACY_AUTH_ROLE_COOKIE = 'ma_role';

export interface EdgeVerifiedJwt {
  valid: boolean;
  expired: boolean;
  role: string;
  roles: string[];
  userId?: string;
  email?: string;
}

function base64UrlToUint8Array(base64Url: string): Uint8Array {
  const padded = base64Url.replace(/-/g, '+').replace(/_/g, '/').padEnd(Math.ceil(base64Url.length / 4) * 4, '=');
  const binary = atob(padded);
  const bytes = new Uint8Array(binary.length);
  for (let i = 0; i < binary.length; i++) {
    bytes[i] = binary.charCodeAt(i);
  }
  return bytes;
}

function decodeBase64UrlJson<T>(segment: string): T | null {
  try {
    const bytes = base64UrlToUint8Array(segment);
    const json = new TextDecoder().decode(bytes);
    return JSON.parse(json) as T;
  } catch {
    return null;
  }
}

function toArrayBuffer(bytes: Uint8Array): ArrayBuffer {
  const copy = new Uint8Array(bytes.byteLength);
  copy.set(bytes);
  return copy.buffer;
}

async function verifyHs256Signature(signingInput: string, signatureSegment: string, secret: string): Promise<boolean> {
  try {
    const keyBytes = new TextEncoder().encode(secret);
    const cryptoKey = await crypto.subtle.importKey(
      'raw',
      toArrayBuffer(keyBytes),
      { name: 'HMAC', hash: 'SHA-256' },
      false,
      ['verify']
    );

    const dataBytes = new TextEncoder().encode(signingInput);
    const signatureBytes = base64UrlToUint8Array(signatureSegment);

    return await crypto.subtle.verify(
      'HMAC',
      cryptoKey,
      toArrayBuffer(signatureBytes),
      toArrayBuffer(dataBytes)
    );
  } catch {
    return false;
  }
}

function extractRoles(payload: Record<string, unknown>): string[] {
  const rawRole =
    payload.role ??
    payload.roles ??
    payload['http://schemas.microsoft.com/ws/2008/06/identity/claims/role'];

  if (Array.isArray(rawRole)) {
    return rawRole.filter((item): item is string => typeof item === 'string' && item.length > 0);
  }

  if (typeof rawRole === 'string' && rawRole.length > 0) {
    return [rawRole];
  }

  return [];
}

function extractStringClaim(payload: Record<string, unknown>, keys: string[]): string | undefined {
  for (const key of keys) {
    const val = payload[key];
    if (typeof val === 'string' && val.length > 0) {
      return val;
    }
  }
  return undefined;
}

export async function verifyAccessTokenEdge(token?: string | null): Promise<EdgeVerifiedJwt> {
  const invalid: EdgeVerifiedJwt = {
    valid: false,
    expired: true,
    role: '',
    roles: [],
  };

  if (!token) {
    return invalid;
  }

  const parts = token.split('.');
  if (parts.length !== 3) {
    return invalid;
  }

  const [headerSeg, payloadSeg, sigSeg] = parts;
  const header = decodeBase64UrlJson<{ alg?: string }>(headerSeg);
  const payload = decodeBase64UrlJson<Record<string, unknown>>(payloadSeg);

  if (!header || !payload || header.alg !== 'HS256') {
    return invalid;
  }

  const jwtSecret = process.env.JWT_SECRET;
  if (jwtSecret && jwtSecret.length > 0) {
    const sigOk = await verifyHs256Signature(`${headerSeg}.${payloadSeg}`, sigSeg, jwtSecret);
    if (!sigOk) {
      return invalid;
    }
  } else if (process.env.NODE_ENV === 'production') {
    // Fail closed in production if JWT_SECRET is missing on the WebUI server
    return invalid;
  }

  const exp = typeof payload.exp === 'number' ? payload.exp : Number(payload.exp);
  if (!Number.isFinite(exp)) {
    return invalid;
  }

  const nowSeconds = Math.floor(Date.now() / 1000);
  const expired = exp <= nowSeconds;
  const roles = extractRoles(payload);

  return {
    valid: true,
    expired,
    role: roles[0] || '',
    roles,
    userId: extractStringClaim(payload, ['nameid', 'sub', 'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier']),
    email: extractStringClaim(payload, ['email', 'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress']),
  };
}
