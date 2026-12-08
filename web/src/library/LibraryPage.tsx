import { useCallback, useEffect, useState } from 'react';
import { Link, useSearchParams } from 'react-router';
import { api } from '../api';
import { Form, Field } from '../components/Form';
import SplitPane from '../components/SplitPane';
import { describeProblem } from '../preview/problem';
import Thumbnail from '../preview/Thumbnail';
import { createThumbnail } from '../preview/thumbnails';
import {
  type Category,
  formatNames,
  formatSize,
  type LibraryConfig,
  type LibraryFile,
  statusNames,
} from './types';
import FolderTree, { type Selection, type Source } from './FolderTree';
import UploadDialog from './UploadDialog';

const pageSize = 48;

export default function LibraryPage() {
  // Filters live in the address, so that "back" from a file keeps them.
  const [params, setParams] = useSearchParams();
  const [files, setFiles] = useState<LibraryFile[]>([]);
  const [total, setTotal] = useState(0);
  const [sources, setSources] = useState<Source[]>([]);
  const [tags, setTags] = useState<string[]>([]);
  const [categories, setCategories] = useState<Category[]>([]);
  const [config, setConfig] = useState<LibraryConfig | null>(null);
  const [error, setError] = useState('');
  const [uploading, setUploading] = useState(false);
  const [thumbnailProblem, setThumbnailProblem] = useState('');
  const [revision, setRevision] = useState(0);
  const [layout, setLayout] = useState(() => localStorage.getItem('layout') ?? 'tiles');

  const page = Number(params.get('page') ?? '1');
  const root = params.get('root') ?? '';
  const folder = params.get('folder') ?? '';
  const subfolders = params.get('subfolders') === '1';
  const query = new URLSearchParams(params);
  query.delete('subfolders');
  // Like a file manager: a folder shows its own files, the top of the tree shows everything.
  if (root && !subfolders) query.set('direct', 'true');
  query.set('pageSize', String(pageSize));
  const queryString = query.toString();

  const set = useCallback(
    (name: string, value: string) =>
      setParams(
        (current) => {
          const next = new URLSearchParams(current);
          if (value) next.set(name, value);
          else next.delete(name);
          if (name !== 'page') next.delete('page');
          return next;
        },
        { replace: true },
      ),
    [setParams],
  );

  useEffect(() => {
    let active = true;
    // A short delay, so that typing does not send one request per key.
    const timer = setTimeout(() => {
      api<{ items: LibraryFile[]; total: number }>('GET', `/api/files?${queryString}`)
        .then((result) => {
          if (!active) return;
          setFiles(result.items);
          setTotal(result.total);
          setError('');
        })
        .catch((e: Error) => active && setError(e.message));
    }, 250);
    return () => {
      active = false;
      clearTimeout(timer);
    };
  }, [queryString, revision]);

  useEffect(() => {
    Promise.all([
      api<Source[]>('GET', '/api/library/tree'),
      api<string[]>('GET', '/api/library/tags'),
      api<Category[]>('GET', '/api/library/categories'),
      api<LibraryConfig>('GET', '/api/library/config'),
    ])
      .then(([f, t, c, config]) => {
        setSources(f);
        setTags(t);
        setCategories(c);
        setConfig(config);
      })
      .catch((e: Error) => setError(e.message));
  }, [revision]);

  // Renders missing preview images of the shown files, one after the other. Large files are
  // left to the detail page, where loading them is confirmed first.
  const limit = (config?.previewWarningMegabytes ?? 0) * 1024 * 1024;
  useEffect(() => {
    // The upload dialog creates the thumbnails of its own files.
    if (uploading) return;
    for (const file of files) {
      if (file.thumbnailVersion || file.status === 'Missing' || file.sizeBytes > limit) continue;
      createThumbnail(file)
        .then((version) =>
          setFiles((current) =>
            current.map((f) => (f.id === file.id ? { ...f, thumbnailVersion: version } : f)),
          ),
        )
        .catch((e: unknown) => setThumbnailProblem(describeProblem(e)));
    }
  }, [files, limit, uploading]);

  function openFolder(selection: Selection) {
    setParams(
      (current) => {
        const next = new URLSearchParams(current);
        for (const name of ['root', 'folder', 'page']) next.delete(name);
        if (selection.root) next.set('root', selection.root);
        if (selection.folder) next.set('folder', selection.folder);
        return next;
      },
      { replace: true },
    );
  }

  function changeLayout(next: string) {
    localStorage.setItem('layout', next);
    setLayout(next);
  }

  async function removeCategory(id: string) {
    const name = categories.find((c) => c.id === id)?.name;
    if (!window.confirm(`Kategorie "${name}" löschen? Die Dateien bleiben erhalten.`)) return;
    await api('DELETE', `/api/library/categories/${id}`);
    set('categoryId', '');
    setRevision((r) => r + 1);
  }

  const select = (name: string, label: string, options: [string, string][]) => (
    <label>
      {label}
      <select value={params.get(name) ?? ''} onChange={(e) => set(name, e.target.value)}>
        <option value="">alle</option>
        {options.map(([value, text]) => (
          <option key={value} value={value}>
            {text}
          </option>
        ))}
      </select>
    </label>
  );

  return (
    <div className="explorer">
      <h1>Bibliothek</h1>
      <SplitPane
        storageKey="treeWidth"
        initial={20}
        side={<FolderTree sources={sources} selected={{ root, folder }} onSelect={openFolder} />}
      >
        <div className="toolbar">
          <button type="button" onClick={() => setUploading(true)}>
            Hochladen
          </button>
          <span role="group" aria-label="Darstellung">
            <button
              type="button"
              aria-pressed={layout === 'tiles'}
              onClick={() => changeLayout('tiles')}
            >
              Kacheln
            </button>
            <button
              type="button"
              aria-pressed={layout === 'list'}
              onClick={() => changeLayout('list')}
            >
              Liste
            </button>
          </span>
        </div>

        <div className="filters" role="search">
          <label>
            Suche
            <input
              type="search"
              value={params.get('search') ?? ''}
              onChange={(e) => set('search', e.target.value)}
            />
          </label>
          {select(
            'categoryId',
            'Kategorie',
            categories.map((c) => [c.id, c.name]),
          )}
          {select(
            'tags',
            'Tag',
            tags.map((t) => [t, t]),
          )}
          {select('format', 'Dateityp', Object.entries(formatNames))}
          {select('status', 'Status', Object.entries(statusNames))}
          {root && (
            <label className="check">
              <input
                type="checkbox"
                checked={subfolders}
                onChange={(e) => set('subfolders', e.target.checked ? '1' : '')}
              />{' '}
              Unterordner einbeziehen
            </label>
          )}
        </div>

        <details>
          <summary>Kategorien verwalten</summary>
          <ul>
            {categories.map((category) => (
              <li key={category.id}>
                {category.name}{' '}
                <button type="button" onClick={() => void removeCategory(category.id)}>
                  Löschen
                </button>
              </li>
            ))}
          </ul>
          <Form
            submitLabel="Kategorie anlegen"
            onSubmit={async (data, form) => {
              await api('POST', '/api/library/categories', data);
              form.reset();
              setRevision((r) => r + 1);
            }}
          >
            <Field label="Name der Kategorie" name="name" maxLength={100} />
          </Form>
        </details>

        {error && (
          <p role="alert" className="error">
            {error}
          </p>
        )}
        <p role="status">{total} Dateien</p>
        {thumbnailProblem && <p>Vorschaubilder konnten nicht erzeugt werden: {thumbnailProblem}</p>}

        <ul className={layout === 'tiles' ? 'tiles' : 'list'}>
          {files.map((file) => (
            <li key={file.id}>
              <Link to={`/dateien/${file.id}`}>
                <Thumbnail id={file.id} version={file.thumbnailVersion} />
                <span>
                  <strong>{file.name}</strong>
                  <small>
                    {formatNames[file.format]} · {formatSize(file.sizeBytes)}
                    {file.categoryName && ` · ${file.categoryName}`}
                    {file.status !== 'Available' && ` · ${statusNames[file.status]}`}
                  </small>
                  {layout === 'list' && (
                    <small>
                      {file.path}
                      {file.tags.length > 0 && ` · ${file.tags.join(', ')}`}
                    </small>
                  )}
                </span>
              </Link>
            </li>
          ))}
        </ul>

        {total > pageSize && (
          <nav aria-label="Seiten" className="toolbar">
            <button
              type="button"
              disabled={page <= 1}
              onClick={() => set('page', String(page - 1))}
            >
              Zurück
            </button>
            <span>
              Seite {page} von {Math.ceil(total / pageSize)}
            </span>
            <button
              type="button"
              disabled={page * pageSize >= total}
              onClick={() => set('page', String(page + 1))}
            >
              Weiter
            </button>
          </nav>
        )}
      </SplitPane>

      {uploading && (
        <UploadDialog
          config={config}
          initialFolder={root === 'library' ? folder : ''}
          onClose={() => {
            setUploading(false);
            setRevision((r) => r + 1);
          }}
        />
      )}
    </div>
  );
}
