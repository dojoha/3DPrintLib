import { render, screen, within } from '@testing-library/react';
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

it('assigns a category and tags to the selected files', async () => {
  HTMLDialogElement.prototype.showModal = function showModal() {
    this.setAttribute('open', '');
  };
  const requests: string[] = [];
  vi.stubGlobal(
    'fetch',
    vi.fn((path: string, init?: RequestInit) => {
      requests.push(`${init?.method ?? 'GET'} ${path} ${(init?.body as string) ?? ''}`.trim());
      const body = path.startsWith('/api/files/assign')
        ? { files: 2 }
        : path.startsWith('/api/files')
          ? { items: [file('1', 'Halter'), file('2', 'Vase')], total: 2 }
          : path.endsWith('/categories')
            ? [{ id: 'c1', name: 'Haushalt' }]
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
  await userEvent.click(screen.getByRole('button', { name: 'Kategorie / Tags zuweisen' }));
  const dialog = within(await screen.findByRole('dialog', { name: /zuweisen/ }));
  await userEvent.selectOptions(dialog.getByLabelText('Kategorie'), 'Haushalt');
  await userEvent.type(dialog.getByLabelText(/Tags hinzufügen/), 'Wand, Halter');
  await userEvent.click(dialog.getByRole('button', { name: 'Zuweisen' }));

  await vi.waitFor(() =>
    expect(requests).toContain(
      'POST /api/files/assign {"ids":["1","2"],"setCategory":true,"categoryId":"c1","addTags":["Wand","Halter"]}',
    ),
  );
  expect(await screen.findByText('2 Dateien geändert.')).toBeInTheDocument();
});

it('deletes the selected files after a confirmation', async () => {
  const requests: string[] = [];
  vi.stubGlobal(
    'confirm',
    vi.fn(() => true),
  );
  vi.stubGlobal(
    'fetch',
    vi.fn((path: string, init?: RequestInit) => {
      requests.push(`${init?.method ?? 'GET'} ${path}`);
      const body = path.startsWith('/api/files')
        ? { items: [file('1', 'Halter'), { ...file('2', 'Vase'), root: 'import' }], total: 2 }
        : path.endsWith('/tree')
          ? []
          : path.endsWith('/config')
            ? { maximumUploadMegabytes: 50, previewWarningMegabytes: 50 }
            : [];
      return Promise.resolve(
        new Response(init?.method === 'DELETE' ? null : JSON.stringify(body), {
          status: init?.method === 'DELETE' ? 204 : 200,
        }),
      );
    }),
  );
  render(
    <MemoryRouter>
      <LibraryPage />
    </MemoryRouter>,
  );

  expect(screen.queryByRole('button', { name: 'Löschen' })).not.toBeInTheDocument();
  await userEvent.click(await screen.findByRole('checkbox', { name: 'Halter auswählen' }));
  await userEvent.click(screen.getByRole('checkbox', { name: 'Vase auswählen' }));
  await userEvent.click(screen.getByRole('button', { name: 'Löschen' }));

  await vi.waitFor(() => expect(screen.getByText('2 Dateien gelöscht.')).toBeInTheDocument());
  expect(requests).toContain('DELETE /api/files/1?deleteFile=true');
  expect(requests).toContain('DELETE /api/files/2?deleteFile=false');
});

it('adds the selected files to a project', async () => {
  HTMLDialogElement.prototype.showModal = function showModal() {
    this.setAttribute('open', '');
  };
  const requests: string[] = [];
  const project = { id: 'p1', name: 'Drache' };
  vi.stubGlobal(
    'fetch',
    vi.fn((path: string, init?: RequestInit) => {
      requests.push(`${init?.method ?? 'GET'} ${path} ${(init?.body as string) ?? ''}`.trim());
      const body = path.endsWith('/library-files')
        ? { added: 1, skipped: 1 }
        : path === '/api/projects/tree'
          ? [{ ...project, folders: ['Teile'], trashed: 0 }]
          : path === '/api/projects'
            ? [project]
            : path.startsWith('/api/files')
              ? { items: [file('1', 'Halter'), file('2', 'Vase')], total: 2 }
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
  await userEvent.click(screen.getByRole('button', { name: 'Zu Projekt hinzufügen…' }));
  await userEvent.selectOptions(await screen.findByLabelText('Ordner im Projekt'), 'Teile');
  await userEvent.click(screen.getByRole('button', { name: 'Hinzufügen' }));

  await vi.waitFor(() =>
    expect(requests).toContain(
      'POST /api/projects/p1/library-files {"ids":["1","2"],"folder":"Teile"}',
    ),
  );
  expect(await screen.findByText(/1 Datei zum Projekt hinzugefügt/)).toBeInTheDocument();
  expect(screen.getByText(/1 übersprungen/)).toBeInTheDocument();
});

it('keeps the extra filters in a closed section until one of them is used', async () => {
  vi.stubGlobal(
    'fetch',
    vi.fn((path: string) =>
      Promise.resolve(
        new Response(JSON.stringify(path.startsWith('/api/files') ? { items: [], total: 0 } : []), {
          status: 200,
        }),
      ),
    ),
  );
  const view = (search: string) => (
    <MemoryRouter initialEntries={[`/${search}`]}>
      <LibraryPage />
    </MemoryRouter>
  );

  const { unmount } = render(view(''));
  expect(screen.getByRole('searchbox', { name: 'Suche' })).toBeVisible();
  expect(screen.getByText('Weitere Filter').closest('details')).not.toHaveAttribute('open');
  unmount();

  render(view('?favorite=true'));
  expect(screen.getByText('Weitere Filter (1)').closest('details')).toHaveAttribute('open');
});
