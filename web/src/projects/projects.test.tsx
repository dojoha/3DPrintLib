import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router';
import { afterEach, expect, it, vi } from 'vitest';
import ProjectsPage from './ProjectsPage';

afterEach(() => {
  vi.unstubAllGlobals();
  localStorage.clear();
});

it('shows projects like in a file explorer and lists the chosen folder', async () => {
  const requests: string[] = [];
  vi.stubGlobal(
    'fetch',
    vi.fn((path: string) => {
      requests.push(path);
      const body = path.endsWith('/tree')
        ? [{ id: 'p1', name: 'Drache', folders: ['Teile', 'Teile/Flügel'], trashed: 1 }]
        : path === '/api/projects'
          ? [
              {
                id: 'p1',
                name: 'Drache',
                description: '',
                notes: '',
                categoryId: null,
                categoryName: null,
                tags: [],
                links: [],
                coverFileId: null,
                files: 2,
                trashed: 1,
              },
            ]
          : path.includes('/folder')
            ? {
                folder: 'Teile',
                folders: [{ name: 'Flügel', path: 'Teile/Flügel', files: 1, folders: 0 }],
                files: [
                  {
                    id: 'f1',
                    name: 'anleitung.pdf',
                    folder: 'Teile',
                    sizeBytes: 2048,
                    updatedAtUtc: '2026-01-01T00:00:00Z',
                    deletedAtUtc: null,
                    isImage: false,
                    modelId: null,
                    thumbnailVersion: null,
                  },
                ],
              }
            : [];
      return Promise.resolve(new Response(JSON.stringify(body), { status: 200 }));
    }),
  );
  render(
    <MemoryRouter>
      <ProjectsPage />
    </MemoryRouter>,
  );

  await userEvent.click(await screen.findByRole('treeitem', { name: /Drache/ }));
  expect(await screen.findByRole('treeitem', { name: /Teile/ })).toBeInTheDocument();
  expect(screen.getByRole('treeitem', { name: /Papierkorb \(1\)/ })).toBeInTheDocument();
  await userEvent.click(screen.getByRole('treeitem', { name: 'Teile' }));

  expect(await screen.findByText('anleitung.pdf')).toBeInTheDocument();
  expect(screen.getByRole('button', { name: /^Flügel/ })).toBeInTheDocument();
  await vi.waitFor(() => expect(requests.some((r) => r.includes('path=Teile'))).toBe(true));
  expect(screen.getByRole('button', { name: 'Ordner als ZIP' })).toBeInTheDocument();
});

it('adds files from the library to the chosen folder', async () => {
  HTMLDialogElement.prototype.showModal = function showModal() {
    this.setAttribute('open', '');
  };
  const requests: string[] = [];
  const project = {
    id: 'p1',
    name: 'Drache',
    description: '',
    notes: '',
    categoryId: null,
    categoryName: null,
    tags: [],
    links: [],
    coverFileId: null,
    files: 0,
    trashed: 0,
  };
  const model = (id: string, name: string, projectId: string | null) => ({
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
    projectId,
  });
  vi.stubGlobal(
    'fetch',
    vi.fn((path: string, init?: RequestInit) => {
      requests.push(`${init?.method ?? 'GET'} ${path} ${(init?.body as string) ?? ''}`.trim());
      const body = path.endsWith('/library-files')
        ? { added: 1, skipped: 0 }
        : path.endsWith('/tree')
          ? [{ id: 'p1', name: 'Drache', folders: [], trashed: 0 }]
          : path === '/api/projects'
            ? [project]
            : path.includes('/folder')
              ? { folder: '', folders: [], files: [] }
              : path.startsWith('/api/files')
                ? {
                    items: [model('1', 'Halter', null), model('2', 'Teil im Projekt', 'p9')],
                    total: 2,
                  }
                : [];
      return Promise.resolve(new Response(JSON.stringify(body), { status: 200 }));
    }),
  );
  render(
    <MemoryRouter>
      <ProjectsPage />
    </MemoryRouter>,
  );

  await userEvent.click(await screen.findByRole('rowheader', { name: /Drache/ }));
  await userEvent.click(await screen.findByRole('button', { name: 'Aus Bibliothek hinzufügen…' }));
  await userEvent.click(await screen.findByRole('checkbox', { name: 'Halter auswählen' }));
  expect(screen.queryByRole('checkbox', { name: 'Teil im Projekt auswählen' })).toBeNull();
  await userEvent.click(screen.getByRole('button', { name: '1 Datei hinzufügen' }));

  await vi.waitFor(() =>
    expect(requests).toContain('POST /api/projects/p1/library-files {"ids":["1"],"folder":""}'),
  );
  expect(await screen.findByText(/1 Datei zum Projekt hinzugefügt/)).toBeInTheDocument();
});

it('lists the projects in a table with download and delete buttons', async () => {
  const calls: string[] = [];
  let deleted = false;
  const project = {
    id: 'p1',
    name: 'Drache',
    description: '',
    notes: '',
    categoryId: null,
    categoryName: null,
    tags: [],
    links: [],
    coverFileId: null,
    files: 2,
    trashed: 0,
  };
  vi.stubGlobal(
    'fetch',
    vi.fn((path: string, init?: RequestInit) => {
      calls.push(`${init?.method ?? 'GET'} ${path}`);
      if (init?.method === 'DELETE') deleted = true;
      const body = path.endsWith('/tree')
        ? deleted
          ? []
          : [{ id: 'p1', name: 'Drache', folders: [], trashed: 0 }]
        : path === '/api/projects'
          ? deleted
            ? []
            : [project]
          : path.endsWith('/archive')
            ? { path: '/downloads/x.zip' }
            : [];
      return Promise.resolve(new Response(JSON.stringify(body), { status: 200 }));
    }),
  );
  window.confirm = () => true;
  render(
    <MemoryRouter>
      <ProjectsPage />
    </MemoryRouter>,
  );

  const row = (await screen.findByRole('row', { name: /Drache/ })) as HTMLElement;
  expect(row).toHaveTextContent('2');
  await userEvent.click(within(row).getByRole('button', { name: 'Herunterladen (Zip)' }));
  await vi.waitFor(() => expect(calls).toContain('POST /api/projects/p1/archive'));

  await userEvent.click(within(row).getByRole('button', { name: 'Löschen' }));
  await vi.waitFor(() => expect(calls).toContain('DELETE /api/projects/p1'));
  await vi.waitFor(() => expect(screen.queryByRole('row', { name: /Drache/ })).toBeNull());
});

it('deletes several chosen projects at once', async () => {
  const calls: string[] = [];
  const gone = new Set<string>();
  const make = (id: string, name: string) => ({
    id,
    name,
    description: '',
    notes: '',
    categoryId: null,
    categoryName: null,
    tags: [],
    links: [],
    coverFileId: null,
    files: 1,
    trashed: 0,
  });
  const all = [make('p1', 'Drache'), make('p2', 'Burg'), make('p3', 'Schiff')];
  vi.stubGlobal(
    'fetch',
    vi.fn((path: string, init?: RequestInit) => {
      calls.push(`${init?.method ?? 'GET'} ${path}`);
      if (init?.method === 'DELETE') gone.add(path.split('/').pop()!);
      const left = all.filter((p) => !gone.has(p.id));
      const body = path.endsWith('/tree')
        ? left.map((p) => ({ id: p.id, name: p.name, folders: [], trashed: 0 }))
        : path === '/api/projects'
          ? left
          : [];
      return Promise.resolve(new Response(JSON.stringify(body), { status: 200 }));
    }),
  );
  window.confirm = () => true;
  render(
    <MemoryRouter>
      <ProjectsPage />
    </MemoryRouter>,
  );

  const remove = await screen.findByRole('button', { name: /Ausgewählte löschen/ });
  expect(remove).toBeDisabled();
  await userEvent.click(screen.getByRole('checkbox', { name: 'Drache auswählen' }));
  await userEvent.click(screen.getByRole('checkbox', { name: 'Schiff auswählen' }));
  expect(remove).toHaveTextContent('(2)');
  await userEvent.click(remove);

  await vi.waitFor(() => expect(screen.queryByRole('row', { name: /Drache/ })).toBeNull());
  expect(calls).toContain('DELETE /api/projects/p1');
  expect(calls).toContain('DELETE /api/projects/p3');
  expect(calls).not.toContain('DELETE /api/projects/p2');
  expect(screen.getByRole('row', { name: /Burg/ })).toBeInTheDocument();
});
