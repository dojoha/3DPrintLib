import { useCallback, useEffect, useLayoutEffect, useRef, useState } from 'react';
import { Link, useSearchParams } from 'react-router';
import { api } from '../api';
import { Form, Field } from '../components/Form';
import SplitPane from '../components/SplitPane';
import { describeProblem } from '../preview/problem';
import Thumbnail from '../preview/Thumbnail';
import { createThumbnail } from '../preview/thumbnails';
import { type Category, formatNames, formatSize, type LibraryConfig, statusNames } from './types';
import FolderTree, { type Selection, type Source } from './FolderTree';
import LoadMore from './LoadMore';
import UploadDialog from './UploadDialog';
import { lastView, useFiles } from './useFiles';

export default function LibraryPage() {
  // Filters live in the address, so that "back" from a file keeps them.
  const [params, setParams] = useSearchParams();
  const [sources, setSources] = useState<Source[]>([]);
  const [tags, setTags] = useState<string[]>([]);
  const [categories, setCategories] = useState<Category[]>([]);
  const [config, setConfig] = useState<LibraryConfig | null>(null);
  const [error, setError] = useState('');
  const [uploading, setUploading] = useState(false);
  const [thumbnailProblem, setThumbnailProblem] = useState('');
  const [revision, setRevision] = useState(0);
  const [layout, setLayout] = useState(() => localStorage.getItem('layout') ?? 'tiles');

  const root = params.get('root') ?? '';
  const folder = params.get('folder') ?? '';
  const subfolders = params.get('subfolders') === '1';
  const query = new URLSearchParams(params);
  query.delete('subfolders');
  // Like a file manager: a folder shows its own files, the top of the tree shows everything.
  if (root && !subfolders) query.set('direct', 'true');
  const queryString = query.toString();
  const search = params.toString();

  // Set when coming back from a file: load as much as before and scroll there.
  const [restore] = useState(() => (lastView.search === search ? { ...lastView } : null));
  const {
    files,
    total,
    loadedPages,
    hasMore,
    loadMore,
    setFiles,
    error: loadError,
  } = useFiles(queryString, revision, restore?.pages ?? 1);

  const list = useRef<HTMLUListElement>(null);
  const scroller = () => list.current?.closest('.split > div');
  const restored = useRef(false);
  useLayoutEffect(() => {
    if (restored.current || !restore || loadedPages < restore.pages) return;
    restored.current = true;
    const pane = scroller();
    if (pane) pane.scrollTop = restore.scroll;
    if (restore.windowScroll) window.scrollTo(0, restore.windowScroll);
  }, [restore, loadedPages]);

  function remember() {
    Object.assign(lastView, {
      search,
      pages: Math.max(loadedPages, 1),
      scroll: scroller()?.scrollTop ?? 0,
      windowScroll: window.scrollY,
    });
  }

  /** Another folder or filter starts at the top of the list. */
  const toTop = useCallback(() => {
    const pane = scroller();
    if (pane) pane.scrollTop = 0;
  }, []);

  const set = useCallback(
    (name: string, value: string) => {
      toTop();
      setParams(
        (current) => {
          const next = new URLSearchParams(current);
          if (value) next.set(name, value);
          else next.delete(name);
          return next;
        },
        { replace: true },
      );
    },
    [setParams, toTop],
  );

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
  }, [files, limit, uploading, setFiles]);

  function openFolder(selection: Selection) {
    toTop();
    setParams(
      (current) => {
        const next = new URLSearchParams(current);
        for (const name of ['root', 'folder']) next.delete(name);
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

        {(error || loadError) && (
          <p role="alert" className="error">
            {error || loadError}
          </p>
        )}
        <p role="status">{total} Dateien</p>
        {thumbnailProblem && <p>Vorschaubilder konnten nicht erzeugt werden: {thumbnailProblem}</p>}

        <ul ref={list} className={layout === 'tiles' ? 'tiles' : 'list'}>
          {files.map((file) => (
            <li key={file.id}>
              <Link to={`/dateien/${file.id}`} onClick={remember}>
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

        {hasMore && <LoadMore key={files.length} onLoad={loadMore} />}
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
