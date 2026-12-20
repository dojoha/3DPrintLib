import { act, render, screen } from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import DropZone, { collect } from './DropZone';
import UploadProvider, { UploadBar } from './UploadProvider';

afterEach(() => vi.unstubAllGlobals());

const file = (name: string, path: string) =>
  ({
    isFile: true,
    isDirectory: false,
    fullPath: path,
    file: (ok: (f: File) => void) => ok(new File(['x'], name)),
  }) as unknown as FileSystemEntry;

const directory = (path: string, children: FileSystemEntry[]) => {
  let given = false;
  return {
    isFile: false,
    isDirectory: true,
    fullPath: path,
    createReader: () => ({
      readEntries: (ok: (e: FileSystemEntry[]) => void) => {
        ok(given ? [] : children);
        given = true;
      },
    }),
  } as unknown as FileSystemEntry;
};

it('turns dropped folders into target folders and skips other formats', async () => {
  const { found, ignored } = await collect([
    file('top.stl', '/top.stl'),
    directory('/Figuren', [
      file('a.3mf', '/Figuren/a.3mf'),
      directory('/Figuren/Klein', [file('b.stl', '/Figuren/Klein/b.stl')]),
      file('notes.txt', '/Figuren/notes.txt'),
    ]),
  ]);
  expect(found.map((e) => `${e.folder}|${e.file.name}`)).toEqual([
    '|top.stl',
    'Figuren|a.3mf',
    'Figuren/Klein|b.stl',
  ]);
  expect(ignored).toBe(1);
});

it('uploads files dropped on the window to the top level and shows the overlay while dragging', async () => {
  const sent: string[] = [];
  vi.stubGlobal(
    'fetch',
    vi.fn((_: string, init?: RequestInit) => {
      if (init?.method === 'POST') {
        const form = init.body as FormData;
        sent.push(`${form.get('folder')}|${(form.get('file') as File).name}`);
        return Promise.resolve(
          new Response(JSON.stringify({ file: { id: 'x', thumbnailVersion: 'v' } }), {
            status: 201,
          }),
        );
      }
      return Promise.resolve(
        new Response(JSON.stringify({ maximumUploadMegabytes: 50, previewWarningMegabytes: 50 })),
      );
    }),
  );
  render(
    <UploadProvider>
      <UploadBar />
      <DropZone />
    </UploadProvider>,
  );

  const transfer = (items: unknown[]) => ({
    types: ['Files'],
    items: items.map((entry) => ({ webkitGetAsEntry: () => entry })),
  });
  const fire = (type: string, items: unknown[] = []) => {
    const event = new Event(type, { cancelable: true });
    Object.defineProperty(event, 'dataTransfer', { value: transfer(items) });
    act(() => {
      window.dispatchEvent(event);
    });
  };

  fire('dragenter');
  expect(screen.getByText(/hier ablassen/)).toBeInTheDocument();
  fire('drop', [file('Ordner/a.stl', '/Ordner/a.stl')]);
  expect(screen.queryByText(/hier ablassen/)).not.toBeInTheDocument();
  await vi.waitFor(() => expect(sent).toHaveLength(1));
  // Without problems the progress disappears by itself.
  expect(screen.queryByRole('status')).not.toBeInTheDocument();
  expect(sent).toEqual(['Ordner|a.stl']);
});

it('takes archives along with models', async () => {
  const { found, ignored } = await collect([
    file('Figuren.zip', '/Figuren.zip'),
    file('Teile.7Z', '/Ordner/Teile.7Z'),
    file('Bild.png', '/Bild.png'),
  ]);

  expect(found.map((e) => e.file.name)).toEqual(['Figuren.zip', 'Teile.7Z']);
  expect(ignored).toBe(1);
});
