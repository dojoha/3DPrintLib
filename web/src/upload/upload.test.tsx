import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, expect, it, vi } from 'vitest';
import UploadDialog from '../library/UploadDialog';
import UploadProvider, { UploadBar } from './UploadProvider';

afterEach(() => vi.unstubAllGlobals());

// jsdom does not implement the modal dialog.
HTMLDialogElement.prototype.showModal = function showModal() {
  this.setAttribute('open', '');
};

it('closes the dialog at once and shows the progress and the duplicates below the menu', async () => {
  const sent: string[] = [];
  vi.stubGlobal(
    'fetch',
    vi.fn((_: string, init?: RequestInit) => {
      const form = init?.body as FormData;
      const name = (form.get('file') as File).name;
      sent.push(`${form.get('folder')}/${name}`);
      const duplicate = name === 'b.stl';
      return Promise.resolve(
        duplicate
          ? new Response(JSON.stringify({ duplicates: [{ path: 'a.stl' }] }), { status: 409 })
          : new Response(JSON.stringify({ file: { id: name, thumbnailVersion: 'v' } }), {
              status: 201,
            }),
      );
    }),
  );
  const onClose = vi.fn();
  render(
    <UploadProvider>
      <UploadBar />
      <UploadDialog
        config={{ maximumUploadMegabytes: 50, previewWarningMegabytes: 50 }}
        initialFolder="Neu"
        onClose={onClose}
      />
    </UploadProvider>,
  );

  await userEvent.upload(
    screen.getByLabelText('Dateien (STL, 3MF, G-Code, OpenSCAD, ZIP, RAR, 7Z)'),
    [
      new File(['1'], 'a.stl'),
      new File(['2'], 'b.stl'),
      new File(['3'], 'c.3mf'),
      new File(['4'], 'notiz.txt'),
    ],
  );
  expect(screen.getByText('3 Dateien ausgewählt:')).toBeInTheDocument();
  await userEvent.click(screen.getByRole('button', { name: 'Hochladen starten' }));

  expect(onClose).toHaveBeenCalled();
  expect(await screen.findByText(/abgeschlossen, 2 gespeichert, 1 Duplikate/)).toBeInTheDocument();
  expect(sent).toEqual(['Neu/a.stl', 'Neu/b.stl', 'Neu/c.3mf']);

  await userEvent.click(screen.getByRole('button', { name: 'Details' }));
  expect(screen.getByText(/gleicher Inhalt wie a.stl/)).toBeInTheDocument();
  await userEvent.click(screen.getByRole('button', { name: 'Schließen' }));
  expect(screen.queryByRole('status')).not.toBeInTheDocument();
});
