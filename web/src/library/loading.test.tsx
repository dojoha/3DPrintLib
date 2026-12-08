import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router';
import { afterEach, expect, it, vi } from 'vitest';
import LibraryPage from './LibraryPage';

const json = (body: unknown) => new Response(JSON.stringify(body), { status: 200 });

const files = Array.from({ length: 60 }, (_, i) => ({
  id: String(i),
  name: `Modell ${i}`,
  path: `m${i}.stl`,
  format: 'Stl',
  status: 'Available',
  sizeBytes: 1,
  tags: [],
  thumbnailVersion: null,
}));

afterEach(() => vi.unstubAllGlobals());

it('loads the next batch of models and keeps the first one', async () => {
  vi.stubGlobal(
    'fetch',
    vi.fn((path: string) => {
      if (path.startsWith('/api/files?')) {
        const page = Number(new URLSearchParams(path.split('?')[1]).get('page'));
        return Promise.resolve(
          json({ items: files.slice((page - 1) * 50, page * 50), total: files.length }),
        );
      }
      if (path === '/api/library/config') return Promise.resolve(json({}));
      return Promise.resolve(json([]));
    }),
  );
  render(
    <MemoryRouter>
      <LibraryPage />
    </MemoryRouter>,
  );
  expect(await screen.findByText('Modell 49')).toBeInTheDocument();
  expect(screen.queryByText('Modell 50')).not.toBeInTheDocument();

  await userEvent.click(screen.getByRole('button', { name: 'Mehr laden' }));

  expect(await screen.findByText('Modell 59')).toBeInTheDocument();
  expect(screen.getByText('Modell 0')).toBeInTheDocument();
  expect(screen.queryByRole('button', { name: 'Mehr laden' })).not.toBeInTheDocument();
});
