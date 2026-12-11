import { useTranslation } from 'react-i18next';
import { useEffect, useRef, useState } from 'react';
import { api } from '../api';
import type { LibraryFile } from '../library/types';
import { formatNames, formatSize } from '../library/types';
import Thumbnail from '../preview/Thumbnail';
import type { Added } from './AddToProjectDialog';

/** Lets the user pick models of the library and takes them into the project. */
export default function LibraryPicker({
  projectId,
  folder,
  onClose,
  onDone,
}: {
  projectId: string;
  folder: string;
  onClose: () => void;
  onDone: (result: Added) => void;
}) {
  const dialog = useRef<HTMLDialogElement>(null);
  const { t } = useTranslation();
  const [search, setSearch] = useState('');
  const [files, setFiles] = useState<LibraryFile[] | null>(null);
  const [chosen, setChosen] = useState<Set<string>>(new Set());
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');

  useEffect(() => {
    dialog.current?.showModal?.();
  }, []);

  useEffect(() => {
    let active = true;
    const timer = setTimeout(() => {
      api<{ items: LibraryFile[] }>(
        'GET',
        `/api/files?search=${encodeURIComponent(search)}&pageSize=100`,
      )
        .then((result) => active && setFiles(result.items.filter((f) => !f.projectId)))
        .catch((e: Error) => active && setError(e.message));
    }, 250);
    return () => {
      active = false;
      clearTimeout(timer);
    };
  }, [search]);

  function toggle(id: string) {
    setChosen((current) => {
      const next = new Set(current);
      if (!next.delete(id)) next.add(id);
      return next;
    });
  }

  async function add() {
    setBusy(true);
    setError('');
    try {
      onDone(
        await api<Added>('POST', `/api/projects/${projectId}/library-files`, {
          ids: [...chosen],
          folder,
        }),
      );
    } catch (e) {
      setError((e as Error).message);
      setBusy(false);
    }
  }

  return (
    <dialog ref={dialog} aria-labelledby="picker-title" onClose={onClose} className="picker">
      <h2 id="picker-title">{t('picker.title')}</h2>
      <div className="field">
        <label htmlFor="picker-search">{t('library.search')}</label>
        <input
          id="picker-search"
          type="search"
          value={search}
          onChange={(e) => setSearch(e.target.value)}
        />
        <small>{t('addToProject.hint')}</small>
      </div>
      {files?.length === 0 && <p>{t('picker.none')}</p>}
      <ul className="list">
        {files?.map((file) => (
          <li key={file.id} className="pickable">
            <label className="card">
              <input
                type="checkbox"
                className="pick"
                aria-label={t('library.select', { name: file.name })}
                checked={chosen.has(file.id)}
                onChange={() => toggle(file.id)}
              />
              <Thumbnail id={file.id} version={file.thumbnailVersion} format={file.format} />
              <span>
                <strong>{file.name}</strong>
                <small>
                  {formatNames[file.format]} · {formatSize(file.sizeBytes)}
                </small>
              </span>
            </label>
          </li>
        ))}
      </ul>
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
      <div className="toolbar">
        <button type="button" disabled={busy || !chosen.size} onClick={() => void add()}>
          {t('picker.submit', { count: chosen.size })}
        </button>
        <button type="button" disabled={busy} onClick={onClose}>
          {t('common.cancel')}
        </button>
      </div>
    </dialog>
  );
}
