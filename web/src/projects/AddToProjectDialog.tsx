import { useTranslation } from 'react-i18next';
import { useEffect, useRef, useState } from 'react';
import { api } from '../api';
import type { Project, ProjectTreeEntry } from './types';

export interface Added {
  added: number;
  skipped: number;
}

/** Takes the selected library files into a project of the user's choice. */
export default function AddToProjectDialog({
  ids,
  onClose,
  onDone,
}: {
  ids: string[];
  onClose: () => void;
  onDone: (result: Added) => void;
}) {
  const dialog = useRef<HTMLDialogElement>(null);
  const { t } = useTranslation();
  const [projects, setProjects] = useState<Project[] | null>(null);
  const [folders, setFolders] = useState<Map<string, string[]>>(new Map());
  const [project, setProject] = useState('');
  const [folder, setFolder] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');

  useEffect(() => {
    dialog.current?.showModal?.();
    Promise.all([
      api<Project[]>('GET', '/api/projects'),
      api<ProjectTreeEntry[]>('GET', '/api/projects/tree'),
    ])
      .then(([list, tree]) => {
        setProjects(list);
        setFolders(new Map(tree.map((p) => [p.id, p.folders])));
        setProject(list[0]?.id ?? '');
      })
      .catch((e: Error) => setError(e.message));
  }, []);

  async function add() {
    setBusy(true);
    setError('');
    try {
      onDone(await api<Added>('POST', `/api/projects/${project}/library-files`, { ids, folder }));
    } catch (e) {
      setError((e as Error).message);
      setBusy(false);
    }
  }

  return (
    <dialog ref={dialog} aria-labelledby="add-project-title" onClose={onClose}>
      <h2 id="add-project-title">{t('addToProject.title')}</h2>
      <p>{t('assign.selected', { count: ids.length })}</p>
      {projects?.length === 0 ? (
        <p>{t('addToProject.noProjects')}</p>
      ) : (
        <>
          <div className="field">
            <label htmlFor="add-project">{t('addToProject.project')}</label>
            <select
              id="add-project"
              value={project}
              onChange={(e) => {
                setProject(e.target.value);
                setFolder('');
              }}
            >
              {projects?.map((p) => (
                <option key={p.id} value={p.id}>
                  {p.name}
                </option>
              ))}
            </select>
          </div>
          <div className="field">
            <label htmlFor="add-folder">{t('addToProject.folder')}</label>
            <select id="add-folder" value={folder} onChange={(e) => setFolder(e.target.value)}>
              <option value="">{t('addToProject.top')}</option>
              {(folders.get(project) ?? []).map((f) => (
                <option key={f} value={f}>
                  {f}
                </option>
              ))}
            </select>
            <small>{t('addToProject.hint')}</small>
          </div>
        </>
      )}
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
      <div className="toolbar">
        <button type="button" disabled={busy || !project} onClick={() => void add()}>
          {t('addToProject.submit')}
        </button>
        <button type="button" disabled={busy} onClick={onClose}>
          {t('common.cancel')}
        </button>
      </div>
    </dialog>
  );
}
