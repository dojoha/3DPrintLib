import i18n from './i18n';
import { translateCode } from './i18n/problem';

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
  headers['Accept-Language'] = i18n.language;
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
  const response = await authorized(path, {
    method,
    headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  if (!response.ok) throw await failure(response);
  const text = await response.text();
  return (text ? JSON.parse(text) : undefined) as T;
}

/** Sends a request and renews the session once if the token has expired. */
export async function authorized(path: string, init: RequestInit = {}): Promise<Response> {
  const run = () => {
    const headers = new Headers(init.headers);
    headers.set('Accept-Language', i18n.language);
    if (accessToken) headers.set('Authorization', `Bearer ${accessToken}`);
    return fetch(path, { ...init, headers });
  };
  let response = await run();
  if (response.status === 401 && accessToken) {
    if (await refreshSession()) {
      response = await run();
    } else {
      onSessionLost();
    }
  }
  return response;
}

export async function failure(response: Response): Promise<ApiError> {
  const problem = (await response.json().catch(() => null)) as {
    detail?: string;
    code?: string;
    args?: Record<string, unknown>;
  } | null;
  // The server names the reason; its German text is only the fallback for codes this client does not know.
  const known = problem?.code ? translateCode(problem.code, problem.args) : null;
  const fallback =
    response.status === 429
      ? i18n.t('errors.tooManyRequests')
      : i18n.t('errors.requestFailed', { status: response.status });
  return new ApiError(response.status, known ?? problem?.detail ?? fallback);
}
