import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router';
import { afterEach, expect, it, vi } from 'vitest';
import LibraryPage from './LibraryPage';

afterEach(() => vi.unstubAllGlobals());

const file = (id: string, name: string) => ({
  id,
  name,
  path: `${name}.stl`,
  root: 'library',
  format: 'Stl',
  status: 'Available',
  sizeBytes: 100,
  categoryId: null,
  categoryName: null,
  tags: [],
  thumbnailVersion: 'v',
  createdAtUtc: '2026-01-01T00:00:00Z',
});

it('downloads the selected files together', async () => {
  const requests: string[] = [];
  vi.stubGlobal(
    'fetch',
    vi.fn((path: string, init?: RequestInit) => {
      requests.push(`${init?.method ?? 'GET'} ${path} ${(init?.body as string) ?? ''}`.trim());
      const body = path.startsWith('/api/files/archive')
        ? { path: '/api/files/archive/t/bibliothek.zip', files: 2 }
        : path.startsWith('/api/files')
          ? { items: [file('1', 'Halter'), file('2', 'Vase'), file('3', 'Box')], total: 3 }
          : path.endsWith('/tree')
            ? []
            : path.endsWith('/config')
              ? { maximumUploadMegabytes: 50, previewWarningMegabytes: 50 }
              : [];
      return Promise.resolve(new Response(JSON.stringify(body), { status: 200 }));
    }),
  );
  render(
    <MemoryRouter>
      <LibraryPage />
    </MemoryRouter>,
  );

  await userEvent.click(await screen.findByRole('checkbox', { name: 'Halter auswählen' }));
  await userEvent.click(screen.getByRole('checkbox', { name: 'Vase auswählen' }));
  expect(screen.getByText('2 ausgewählt')).toBeInTheDocument();
  await userEvent.click(screen.getByRole('button', { name: 'Auswahl herunterladen' }));

  await vi.waitFor(() => expect(requests).toContain('POST /api/files/archive {"ids":["1","2"]}'));
  await userEvent.click(screen.getByRole('button', { name: 'Auswahl aufheben' }));
  expect(screen.queryByText('2 ausgewählt')).not.toBeInTheDocument();
});
