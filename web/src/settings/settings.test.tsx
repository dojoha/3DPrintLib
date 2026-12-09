import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router';
import { afterEach, expect, it, vi } from 'vitest';
import SettingsPage from './SettingsPage';

afterEach(() => vi.unstubAllGlobals());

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
  render(
    <MemoryRouter initialEntries={['/einstellungen']}>
      <SettingsPage />
    </MemoryRouter>,
  );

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
