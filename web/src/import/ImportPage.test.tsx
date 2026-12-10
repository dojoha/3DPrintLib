import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router';
import { afterEach, describe, expect, it, vi } from 'vitest';
import ImportPage from './ImportPage';

const json = (body: unknown) => new Response(JSON.stringify(body), { status: 200 });

afterEach(() => vi.unstubAllGlobals());

function stubServer(roots: { key: string }[]) {
  const posted: unknown[] = [];
  const job = {
    id: '1',
    rootKey: 'daten',
    folder: '',
    dryRun: true,
    state: 'Completed',
    found: 2,
    imported: 1,
    duplicates: 1,
    skipped: 0,
    failed: 0,
    entries: [{ path: 'a.stl', outcome: 'Imported', reason: null }],
  };
  vi.stubGlobal(
    'fetch',
    vi.fn((path: string, init?: RequestInit) => {
      if (init?.method === 'POST') {
        posted.push(JSON.parse(init.body as string));
        return Promise.resolve(json(job));
      }
      if (path === '/api/import/roots') return Promise.resolve(json(roots));
      return Promise.resolve(json([]));
    }),
  );
  return posted;
}

const renderPage = () =>
  render(
    <MemoryRouter>
      <ImportPage />
    </MemoryRouter>,
  );

describe('ImportPage', () => {
  it('explains that an administrator has to grant a root', async () => {
    stubServer([]);

    renderPage();

    expect(await screen.findByText(/noch kein Modell-Verzeichnis freigegeben/)).toBeInTheDocument();
  });

  it('starts a preview as a dry run and shows the result', async () => {
    const posted = stubServer([{ key: 'daten' }]);
    renderPage();

    await userEvent.click(await screen.findByRole('button', { name: 'Vorschau' }));

    expect(await screen.findByText(/2 gefunden, 1 würden importiert/)).toBeInTheDocument();
    expect(posted).toMatchObject([{ rootKey: 'daten', dryRun: true }]);
    expect(screen.getByRole('tab', { name: 'Lauf' })).toHaveAttribute('aria-selected', 'true');
  });
});

describe('ImportPage folder tree', () => {
  it('loads the subfolders when a folder is opened and imports the chosen one', async () => {
    const requests: string[] = [];
    const posted: unknown[] = [];
    vi.stubGlobal(
      'fetch',
      vi.fn((path: string, init?: RequestInit) => {
        requests.push(path);
        if (init?.method === 'POST') {
          posted.push(JSON.parse(init.body as string));
          return Promise.resolve(
            json({
              id: '1',
              rootKey: 'daten',
              folder: 'Drachen',
              dryRun: true,
              state: 'Completed',
              found: 0,
              imported: 0,
              duplicates: 0,
              skipped: 0,
              failed: 0,
              removed: 0,
              entries: [],
            }),
          );
        }
        if (path === '/api/import/roots') return Promise.resolve(json([{ key: 'daten' }]));
        if (path.includes('/folders?path=Drachen')) return Promise.resolve(json(['Klein']));
        if (path.includes('/folders?path=')) return Promise.resolve(json(['Drachen', 'Vasen']));
        return Promise.resolve(json([]));
      }),
    );
    renderPage();

    await userEvent.click(await screen.findByRole('treeitem', { name: /Drachen/ }));

    expect(await screen.findByRole('treeitem', { name: /Klein/ })).toBeInTheDocument();
    expect(requests).toContain('/api/import/roots/daten/folders?path=Drachen');
    await userEvent.click(screen.getByRole('button', { name: 'Vorschau' }));
    await vi.waitFor(() => expect(posted).toMatchObject([{ rootKey: 'daten', folder: 'Drachen' }]));
  });
});
