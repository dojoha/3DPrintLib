import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router';
import { afterEach, expect, it, vi } from 'vitest';
import { AuthContext, type AuthState } from '../auth/context';
import SettingsPage from './SettingsPage';

afterEach(() => vi.unstubAllGlobals());

const signedIn = (isAdmin: boolean): AuthState => ({
  user: { id: 'u1', email: 'a@example.org', isAdmin, isDisabled: false },
  signIn: () => undefined,
  signOut: () => Promise.resolve(),
});

function renderPage(isAdmin: boolean) {
  return render(
    <AuthContext.Provider value={signedIn(isAdmin)}>
      <MemoryRouter initialEntries={['/einstellungen']}>
        <SettingsPage />
      </MemoryRouter>
    </AuthContext.Provider>,
  );
}

it('switches between the tabs and renames a tag', async () => {
  const requests: string[] = [];
  vi.stubGlobal(
    'fetch',
    vi.fn((path: string, init?: RequestInit) => {
      requests.push(`${init?.method ?? 'GET'} ${path} ${(init?.body as string) ?? ''}`.trim());
      const body = path.endsWith('/usage')
        ? [{ name: 'Werkzeug', files: 3 }]
        : path.endsWith('/categories')
          ? [{ id: 'c1', name: 'Haushalt' }]
          : {};
      return Promise.resolve(new Response(JSON.stringify(body), { status: 200 }));
    }),
  );
  renderPage(true);

  expect(await screen.findByText('Haushalt')).toBeInTheDocument();
  expect(screen.getByRole('tab', { name: 'Kategorien' })).toHaveAttribute('aria-selected', 'true');

  await userEvent.click(screen.getByRole('tab', { name: 'Tags' }));
  expect(await screen.findByText(/Werkzeug/)).toBeInTheDocument();
  await userEvent.click(screen.getByRole('button', { name: 'Umbenennen' }));
  const input = screen.getByLabelText('Neuer Name für Werkzeug');
  await userEvent.clear(input);
  await userEvent.type(input, 'Werkstatt');
  await userEvent.click(screen.getByRole('button', { name: 'Speichern' }));

  await vi.waitFor(() =>
    expect(requests).toContain('PUT /api/library/tags {"name":"Werkzeug","newName":"Werkstatt"}'),
  );
});

it('shows the printer tab to administrators only', () => {
  vi.stubGlobal(
    'fetch',
    vi.fn(() => Promise.resolve(new Response('[]', { status: 200 }))),
  );
  const { unmount } = renderPage(true);
  expect(screen.getByRole('tab', { name: 'Drucker' })).toBeInTheDocument();
  unmount();

  renderPage(false);
  expect(screen.queryByRole('tab', { name: 'Drucker' })).not.toBeInTheDocument();
});
