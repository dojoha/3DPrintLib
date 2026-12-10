import { act, render, screen } from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import { useUpload } from './context';
import UploadProvider, { UploadBar } from './UploadProvider';

afterEach(() => vi.unstubAllGlobals());

const job = (state: string, extra: object = {}) => ({
  id: 'j1',
  archiveName: 'Drachen.zip',
  state,
  target: 'Unknown',
  targetName: null,
  projectId: null,
  found: 0,
  imported: 0,
  duplicates: 0,
  skipped: 0,
  failed: 0,
  error: null,
  entries: [],
  ...extra,
});

function Starter({ file }: { file: File }) {
  const { start } = useUpload();
  return (
    <button type="button" onClick={() => start([{ file, folder: '' }], undefined)}>
      go
    </button>
  );
}

it('hands an archive to the server and follows the unpacking until it is done', async () => {
  const answers = [
    job('Running', { target: 'Folder', targetName: 'Drachen', found: 4, imported: 1 }),
    job('Completed', {
      target: 'Folder',
      targetName: 'Drachen',
      found: 4,
      imported: 3,
      duplicates: 1,
      entries: [
        {
          path: 'kopf.stl',
          outcome: 'Duplicate',
          reason: { code: 'duplicateSkipped', args: { path: 'alt.stl' } },
        },
      ],
    }),
  ];
  const posted: string[] = [];
  vi.stubGlobal(
    'fetch',
    vi.fn((url: string, init?: RequestInit) => {
      if (init?.method === 'POST') {
        posted.push(url + ':' + ((init.body as FormData).get('file') as File).name);
        return Promise.resolve(new Response(JSON.stringify(job('Queued')), { status: 202 }));
      }
      return Promise.resolve(new Response(JSON.stringify(answers.shift() ?? answers[0])));
    }),
  );
  render(
    <UploadProvider>
      <UploadBar />
      <Starter file={new File(['x'], 'Drachen.zip')} />
    </UploadProvider>,
  );

  await act(async () => screen.getByRole('button', { name: 'go' }).click());

  expect(posted).toEqual(['/api/archives:Drachen.zip']);
  expect(await screen.findByText(/wird entpackt \(1 von 4\)/, {}, { timeout: 4000 })).toBeVisible();
  expect(
    await screen.findByText(/3 Dateien in den Ordner „Drachen“ übernommen/, {}, { timeout: 4000 }),
  ).toBeVisible();
  expect(screen.getByRole('button', { name: 'Schließen' })).toBeVisible();
});

it('shows why an archive could not be unpacked', async () => {
  vi.stubGlobal(
    'fetch',
    vi.fn((_: string, init?: RequestInit) =>
      Promise.resolve(
        new Response(
          JSON.stringify(
            init?.method === 'POST'
              ? job('Queued')
              : job('Failed', { error: { code: 'archiveEncrypted', args: {} } }),
          ),
          { status: init?.method === 'POST' ? 202 : 200 },
        ),
      ),
    ),
  );
  render(
    <UploadProvider>
      <UploadBar />
      <Starter file={new File(['x'], 'Drachen.zip')} />
    </UploadProvider>,
  );

  await act(async () => screen.getByRole('button', { name: 'go' }).click());

  expect(
    await screen.findByText(/Das Archiv ist passwortgeschützt/, {}, { timeout: 4000 }),
  ).toBeVisible();
});
