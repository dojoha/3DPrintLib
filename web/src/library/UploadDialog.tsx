import { type ChangeEvent, useEffect, useRef, useState } from 'react';
import { authorized, failure } from '../api';
import { describeProblem } from '../preview/problem';
import { createThumbnail } from '../preview/thumbnails';
import type { LibraryConfig, LibraryFile } from './types';

interface Item {
  file: File;
  folder: string;
  state: 'waiting' | 'running' | 'done' | 'duplicate' | 'failed';
  message: string;
}

const supported = /\.(stl|3mf)$/i;

function describe(file: File, targetFolder: string): Item {
  // For folder uploads the browser provides the path relative to the chosen folder.
  const parents = file.webkitRelativePath.split('/').slice(0, -1);
  const folder = [targetFolder, ...parents].filter(Boolean).join('/');
  return { file, folder, state: 'waiting', message: 'wartet' };
}

export default function UploadDialog({
  config,
  initialFolder,
  onClose,
}: {
  config: LibraryConfig | null;
  initialFolder: string;
  onClose: () => void;
}) {
  const dialog = useRef<HTMLDialogElement>(null);
  const [folder, setFolder] = useState(initialFolder);
  const [items, setItems] = useState<Item[]>([]);
  const [ignored, setIgnored] = useState(0);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    dialog.current?.showModal?.();
  }, []);

  function choose(event: ChangeEvent<HTMLInputElement>) {
    const files = [...(event.target.files ?? [])];
    const usable = files.filter((f) => supported.test(f.name));
    setIgnored(files.length - usable.length);
    setItems(usable.map((f) => describe(f, folder)));
    event.target.value = '';
  }

  async function send(item: Item, allowDuplicate: boolean): Promise<Partial<Item>> {
    const limit = config?.maximumUploadMegabytes;
    if (limit && item.file.size > limit * 1024 * 1024) {
      return { state: 'failed', message: `größer als ${limit} MB` };
    }
    const form = new FormData();
    form.set('file', item.file);
    form.set('folder', item.folder);
    form.set('allowDuplicate', String(allowDuplicate));
    const response = await authorized('/api/files', { method: 'POST', body: form });
    if (response.status === 409) {
      const body = (await response.clone().json()) as {
        duplicates?: { path: string }[];
        detail?: string;
      };
      if (body.duplicates) {
        const paths = body.duplicates.map((d) => d.path).join(', ');
        return { state: 'duplicate', message: `gleicher Inhalt wie ${paths}` };
      }
    }
    if (!response.ok) throw await failure(response);
    const { file } = (await response.json()) as { file: LibraryFile };
    // A missing thumbnail is created now; if that fails, the detail page tries again.
    if (!file.thumbnailVersion) {
      try {
        await createThumbnail(file);
      } catch (error) {
        return {
          state: 'done',
          message: `gespeichert, ohne Vorschaubild: ${describeProblem(error)}`,
        };
      }
    }
    return { state: 'done', message: 'gespeichert' };
  }

  async function upload(index: number, item: Item, allowDuplicate: boolean) {
    const patch = (values: Partial<Item>) =>
      setItems((current) => current.map((c, i) => (i === index ? { ...c, ...values } : c)));
    patch({ state: 'running', message: 'wird hochgeladen' });
    try {
      patch(await send(item, allowDuplicate));
    } catch (error) {
      patch({ state: 'failed', message: (error as Error).message });
    }
  }

  async function run(task: () => Promise<void>) {
    setBusy(true);
    await task();
    setBusy(false);
  }

  const uploadAll = () =>
    run(async () => {
      for (const [index, item] of items.entries()) {
        if (item.state === 'waiting') await upload(index, item, false);
      }
    });

  return (
    <dialog ref={dialog} aria-labelledby="upload-title" onClose={onClose}>
      <h2 id="upload-title">Hochladen</h2>
      <div className="field">
        <label htmlFor="upload-folder">Zielordner (leer = oberste Ebene)</label>
        <input
          id="upload-folder"
          value={folder}
          disabled={busy || items.length > 0}
          onChange={(e) => setFolder(e.target.value)}
        />
      </div>
      <div className="field">
        <label htmlFor="upload-files">Dateien (STL, 3MF)</label>
        <input
          id="upload-files"
          type="file"
          multiple
          accept=".stl,.3mf"
          disabled={busy}
          onChange={choose}
        />
      </div>
      <div className="field">
        <label htmlFor="upload-directory">oder ein ganzer Ordner</label>
        <input
          id="upload-directory"
          type="file"
          // Not part of the typed attributes, but supported by all current browsers.
          {...{ webkitdirectory: '' }}
          disabled={busy}
          onChange={choose}
        />
      </div>
      {ignored > 0 && <p>{ignored} Dateien mit anderem Format werden ausgelassen.</p>}
      <ul aria-live="polite">
        {items.map((item, index) => (
          <li key={`${item.folder}/${item.file.name}/${index}`}>
            {[item.folder, item.file.name].filter(Boolean).join('/')}: {item.message}{' '}
            {item.state === 'duplicate' && (
              <button
                type="button"
                disabled={busy}
                onClick={() => void run(() => upload(index, item, true))}
              >
                Trotzdem speichern
              </button>
            )}
          </li>
        ))}
      </ul>
      <div className="toolbar">
        <button
          type="button"
          disabled={busy || !items.some((i) => i.state === 'waiting')}
          onClick={() => void uploadAll()}
        >
          Hochladen starten
        </button>
        <button type="button" disabled={busy} onClick={onClose}>
          Schließen
        </button>
      </div>
    </dialog>
  );
}
