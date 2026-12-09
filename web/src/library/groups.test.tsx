import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router';
import { afterEach, expect, it, vi } from 'vitest';
import LibraryPage from './LibraryPage';

afterEach(() => {
  vi.unstubAllGlobals();
  localStorage.clear();
});

it('groups the tree by tag and shows the files without tag under "Keine"', async () => {
  const requests: string[] = [];
  vi.stubGlobal(
    'fetch',
    vi.fn((path: string) => {
      requests.push(path);
      const body = path.startsWith('/api/files')
        ? { items: [], total: 0 }
        : path.endsWith('/groups')
          ? {
              categories: [{ id: 'c1', name: 'Haushalt', files: 2 }],
              withoutCategory: 1,
              tags: [
                { name: 'Wand', files: 2 },
                { name: 'Halter', files: 1 },
              ],
              withoutTags: 1,
            }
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

  await userEvent.click(await screen.findByRole('button', { name: 'Tags' }));
  expect(await screen.findByRole('treeitem', { name: 'Wand (2)' })).toBeInTheDocument();
  expect(screen.getByRole('treeitem', { name: 'Alle Dateien (3)' })).toBeInTheDocument();
  await userEvent.click(screen.getByRole('treeitem', { name: 'Keine (1)' }));

  await vi.waitFor(() => expect(requests.some((r) => r.includes('withoutTags=true'))).toBe(true));
  await userEvent.click(screen.getByRole('button', { name: 'Kategorien' }));
  await userEvent.click(await screen.findByRole('treeitem', { name: 'Haushalt (2)' }));

  await vi.waitFor(() => expect(requests.some((r) => r.includes('categoryId=c1'))).toBe(true));
});
