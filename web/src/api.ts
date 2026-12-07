export interface User {
  id: string;
  email: string;
  isAdmin: boolean;
  isDisabled: boolean;
}

export interface Session {
  accessToken: string;
  expiresAtUtc: string;
  user: User;
}

export class ApiError extends Error {
  readonly status: number;

  constructor(status: number, message: string) {
    super(message);
    this.status = status;
  }
}

// The access token lives only in memory; the refresh token is an HttpOnly cookie.
let accessToken: string | null = null;
let pendingRefresh: Promise<Session | null> | null = null;
let onSessionLost: () => void = () => {};

export function setSessionLostHandler(handler: () => void) {
  onSessionLost = handler;
}

export function applySession(session: Session | null) {
  accessToken = session?.accessToken ?? null;
}

function send(method: string, path: string, body?: unknown) {
  const headers: Record<string, string> = {};
  if (body !== undefined) headers['Content-Type'] = 'application/json';
  if (accessToken) headers.Authorization = `Bearer ${accessToken}`;
  return fetch(path, {
    method,
    headers,
    body: body === undefined ? undefined : JSON.stringify(body),
  });
}

async function requestNewSession(): Promise<Session | null> {
  let response = await send('POST', '/api/auth/refresh');
  if (response.status === 401) {
    // Another tab may have replaced the cookie just now: try once more with the new one.
    await new Promise((resolve) => setTimeout(resolve, 500));
    response = await send('POST', '/api/auth/refresh');
  }
  const session = response.ok ? ((await response.json()) as Session) : null;
  applySession(session);
  return session;
}

/** Renews the session from the cookie. Parallel callers share one request. */
export function refreshSession() {
  pendingRefresh ??= requestNewSession().finally(() => {
    pendingRefresh = null;
  });
  return pendingRefresh;
}

export async function api<T = void>(method: string, path: string, body?: unknown): Promise<T> {
  let response = await send(method, path, body);

  if (response.status === 401 && accessToken) {
    if (await refreshSession()) {
      response = await send(method, path, body);
    } else {
      onSessionLost();
    }
  }

  if (!response.ok) {
    const problem = (await response.json().catch(() => null)) as { detail?: string } | null;
    const fallback =
      response.status === 429
        ? 'Zu viele Versuche. Bitte warte eine Minute.'
        : `Die Anfrage ist fehlgeschlagen (${response.status}).`;
    throw new ApiError(response.status, problem?.detail ?? fallback);
  }

  const text = await response.text();
  return (text ? JSON.parse(text) : undefined) as T;
}
