import { useTranslation } from 'react-i18next';
import { type ChangeEvent, useEffect, useRef, useState } from 'react';
import { type Entry, useUpload } from '../upload/context';
import type { LibraryConfig } from './types';

/** The folders above a file of a folder upload; empty for single files. */
const parentsOf = (file: File) => (file.webkitRelativePath || '').split('/').slice(0, -1);

const supported = /\.(stl|3mf|gcode|scad|zip|rar|7z)$/i;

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
  const { t } = useTranslation();
  const { start } = useUpload();
  const [folder, setFolder] = useState(initialFolder);
  const [files, setFiles] = useState<File[]>([]);
  const [ignored, setIgnored] = useState(0);

  useEffect(() => {
    dialog.current?.showModal?.();
  }, []);

  function choose(event: ChangeEvent<HTMLInputElement>) {
    const chosen = [...(event.target.files ?? [])];
    const usable = chosen.filter((f) => supported.test(f.name));
    setIgnored(chosen.length - usable.length);
    setFiles(usable);
    event.target.value = '';
  }

  /** The upload goes on in the background; the dialog is no longer needed. */
  function begin() {
    const entries: Entry[] = files.map((file) => {
      // For folder uploads the browser provides the path relative to the chosen folder.
      const parents = parentsOf(file);
      return { file, folder: [folder, ...parents].filter(Boolean).join('/') };
    });
    start(entries, config?.maximumUploadMegabytes);
    onClose();
  }

  const path = (file: File) => [folder, ...parentsOf(file), file.name].filter(Boolean).join('/');

  return (
    <dialog ref={dialog} aria-labelledby="upload-title" onClose={onClose}>
      <h2 id="upload-title">{t('uploadDialog.title')}</h2>
      <div className="field">
        <label htmlFor="upload-folder">{t('uploadDialog.target')}</label>
        <input id="upload-folder" value={folder} onChange={(e) => setFolder(e.target.value)} />
      </div>
      <div className="field">
        <label htmlFor="upload-files">{t('uploadDialog.files')}</label>
        <input
          id="upload-files"
          type="file"
          multiple
          accept=".stl,.3mf,.gcode,.scad,.zip,.rar,.7z"
          onChange={choose}
        />
      </div>
      <div className="field">
        <label htmlFor="upload-directory">{t('uploadDialog.orFolder')}</label>
        <input
          id="upload-directory"
          type="file"
          // Not part of the typed attributes, but supported by all current browsers.
          {...{ webkitdirectory: '' }}
          onChange={choose}
        />
      </div>
      {ignored > 0 && <p>{t('uploadDialog.ignored', { count: ignored })}</p>}
      {files.length > 0 && (
        <>
          <p>{t('uploadDialog.chosen', { count: files.length })}</p>
          <div className="file-frame">
            <ul>
              {files.map((file, index) => (
                <li key={`${path(file)}/${index}`}>{path(file)}</li>
              ))}
            </ul>
          </div>
        </>
      )}
      <div className="toolbar">
        <button type="button" disabled={files.length === 0} onClick={begin}>
          {t('uploadDialog.start')}
        </button>
        <button type="button" onClick={onClose}>
          {t('common.cancel')}
        </button>
      </div>
    </dialog>
  );
}
