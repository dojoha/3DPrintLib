import { afterEach, describe, expect, it, vi } from 'vitest';
import { api, applySession } from './api';

const json = (status: number, body: unknown) => new Response(JSON.stringify(body), { status });
const user = { id: '1', email: 'a@example.org', isAdmin: false, isDisabled: false };

afterEach(() => {
  applySession(null);
  vi.unstubAllGlobals();
});

describe('api', () => {
  it('refreshes an expired token once for parallel requests and repeats them', async () => {
    applySession({ accessToken: 'old', expiresAtUtc: '', user });
    const fetchMock = vi.fn((path: string, init: RequestInit) => {
      if (path === '/api/auth/refresh') {
        return Promise.resolve(json(200, { accessToken: 'new', expiresAtUtc: '', user }));
      }
      const authorized = (init.headers as Record<string, string>).Authorization === 'Bearer new';
      return Promise.resolve(authorized ? json(200, { ok: true }) : json(401, {}));
    });
    vi.stubGlobal('fetch', fetchMock);

    const results = await Promise.all([api('GET', '/api/a'), api('GET', '/api/b')]);

    expect(results).toEqual([{ ok: true }, { ok: true }]);
    expect(fetchMock.mock.calls.filter(([path]) => path === '/api/auth/refresh')).toHaveLength(1);
  });
});
