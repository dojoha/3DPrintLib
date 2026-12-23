import { useTranslation } from 'react-i18next';
import { useEffect, useRef, useState } from 'react';
import { api } from '../api';
import type { LibraryConfig } from '../library/types';
import { type Entry, useUpload } from './context';
import { isArchive } from './send';

const supported = /\.(stl|3mf|gcode|scad)$/i;

const readFile = (entry: FileSystemFileEntry) =>
  new Promise<File>((resolve, reject) => entry.file(resolve, reject));

/** A directory hands out its entries in batches; an empty batch ends it. */
async function readAll(directory: FileSystemDirectoryEntry): Promise<FileSystemEntry[]> {
  const reader = directory.createReader();
  const all: FileSystemEntry[] = [];
  for (;;) {
    const batch = await new Promise<FileSystemEntry[]>((resolve, reject) =>
      reader.readEntries(resolve, reject),
    );
    if (batch.length === 0) return all;
    all.push(...batch);
  }
}

/** Walks dropped files and folders; the folder structure becomes the target folder. */
export async function collect(entries: FileSystemEntry[]) {
  const found: Entry[] = [];
  let ignored = 0;

  async function walk(entry: FileSystemEntry): Promise<void> {
    if (entry.isDirectory) {
      for (const child of await readAll(entry as FileSystemDirectoryEntry)) await walk(child);
      return;
    }
    const file = await readFile(entry as FileSystemFileEntry);
    if (!supported.test(file.name) && !isArchive(file.name)) {
      ignored += 1;
      return;
    }
    const parents = entry.fullPath.replace(/^\/+/, '').split('/').slice(0, -1);
    found.push({ file, folder: parents.join('/') });
  }

  for (const entry of entries) await walk(entry);
  return { found, ignored };
}

const hasFiles = (event: DragEvent) => event.dataTransfer?.types.includes('Files') ?? false;

/**
 * Files and folders dropped anywhere on the window are uploaded to the top level of the library.
 * The progress shows in the upload bar below the menu.
 */
export default function DropZone() {
  const { t } = useTranslation();
  const { start } = useUpload();
  const [dragging, setDragging] = useState(false);
  const [notice, setNotice] = useState('');
  const depth = useRef(0);
  const limit = useRef<number | undefined>(undefined);
  const startRef = useRef(start);

  useEffect(() => {
    startRef.current = start;
  }, [start]);

  useEffect(() => {
    function enter(event: DragEvent) {
      if (!hasFiles(event)) return;
      event.preventDefault();
      depth.current += 1;
      setDragging(true);
      // The limit is only needed when the upload starts; fetch it once.
      if (limit.current === undefined) {
        api<LibraryConfig>('GET', '/api/library/config')
          .then((config) => (limit.current = config.maximumUploadMegabytes))
          .catch(() => undefined);
      }
    }
    function over(event: DragEvent) {
      if (hasFiles(event)) event.preventDefault();
    }
    function leave(event: DragEvent) {
      if (!hasFiles(event)) return;
      depth.current = Math.max(0, depth.current - 1);
      if (depth.current === 0) setDragging(false);
    }
    function drop(event: DragEvent) {
      if (!hasFiles(event)) return;
      event.preventDefault();
      depth.current = 0;
      setDragging(false);
      // The items are only readable during the event itself.
      const items = [...(event.dataTransfer?.items ?? [])];
      const entries = items
        .map((item) => item.webkitGetAsEntry())
        .filter((entry): entry is FileSystemEntry => entry !== null);
      void collect(entries)
        .then(({ found, ignored }) => {
          startRef.current(found, limit.current);
          setNotice(ignored > 0 ? t('upload.dropIgnored', { count: ignored }) : '');
        })
        .catch(() => setNotice(t('upload.dropFailed')));
    }
    window.addEventListener('dragenter', enter);
    window.addEventListener('dragover', over);
    window.addEventListener('dragleave', leave);
    window.addEventListener('drop', drop);
    return () => {
      window.removeEventListener('dragenter', enter);
      window.removeEventListener('dragover', over);
      window.removeEventListener('dragleave', leave);
      window.removeEventListener('drop', drop);
    };
  }, [t]);

  return (
    <>
      {dragging && (
        <div className="drop-overlay" aria-hidden="true">
          <p>{t('upload.dropHere')}</p>
        </div>
      )}
      {notice && (
        <p role="status" className="drop-notice">
          {notice}{' '}
          <button type="button" onClick={() => setNotice('')}>
            {t('upload.close')}
          </button>
        </p>
      )}
    </>
  );
}
