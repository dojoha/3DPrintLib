import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router';
import { afterEach, describe, expect, it, vi } from 'vitest';
import App from './App';
import { AuthContext, type AuthState } from './auth/context';

function renderApp(state: Partial<AuthState>, path = '/') {
  return render(
    <MemoryRouter initialEntries={[path]}>
      <AuthContext.Provider value={{ user: null, signIn: vi.fn(), signOut: vi.fn(), ...state }}>
        <App />
      </AuthContext.Provider>
    </MemoryRouter>,
  );
}

const json = (status: number, body: unknown) => new Response(JSON.stringify(body), { status });

afterEach(() => vi.unstubAllGlobals());

describe('App', () => {
  it('shows the login form and hides registration when it is disabled', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(json(200, { registrationEnabled: false })));

    renderApp({}, '/benutzer');

    expect(screen.getByRole('heading', { name: 'Anmelden' })).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Neues Konto anlegen' })).not.toBeInTheDocument();
  });

  it('announces a failed login', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn((path: string) =>
        Promise.resolve(
          path === '/api/auth/login'
            ? json(401, { detail: 'Anmeldung fehlgeschlagen.' })
            : json(200, { registrationEnabled: false }),
        ),
      ),
    );
    renderApp({});

    await userEvent.type(screen.getByLabelText('E-Mail'), 'a@example.org');
    await userEvent.type(screen.getByLabelText('Passwort'), 'wrong-password');
    await userEvent.click(screen.getByRole('button', { name: 'Anmelden' }));

    expect(await screen.findByRole('alert')).toHaveTextContent('Anmeldung fehlgeschlagen.');
  });

  it('offers user management to admins only', () => {
    const user = { id: '1', email: 'a@example.org', isAdmin: false, isDisabled: false };

    renderApp({ user }, '/benutzer');

    expect(screen.queryByRole('link', { name: 'Benutzer' })).not.toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'Seite nicht gefunden' })).toBeInTheDocument();
  });
});
