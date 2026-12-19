import { useTranslation } from 'react-i18next';
import { useCallback, useEffect, useLayoutEffect, useRef, useState } from 'react';
import { Link, useSearchParams } from 'react-router';
import { useActivity } from '../activity/context';
import { api } from '../api';
import SplitPane from '../components/SplitPane';
import Thumbnail from '../preview/Thumbnail';
import {
  type ArchiveLink,
  type Category,
  fileStatuses,
  formatNames,
  formatSize,
  type LibraryConfig,
  type LibraryFile,
  modelStages,
} from './types';
import AssignDialog from './AssignDialog';
import FolderTree, { type Selection, type Source } from './FolderTree';
import GroupTree, { type Groups, none } from './GroupTree';
import LoadMore from './LoadMore';
import AddToProjectDialog from '../projects/AddToProjectDialog';
import { archiveActive, useUpload } from '../upload/context';
import UploadDialog from './UploadDialog';
import { lastView, useFiles } from './useFiles';

type TreeMode = 'folders' | 'categories' | 'tags';

const treeModes = ['folders', 'categories', 'tags'] as const;

export default function LibraryPage() {
  const { t } = useTranslation();
  // Filters live in the address, so that "back" from a file keeps them.
  const [params, setParams] = useSearchParams();
  const [sources, setSources] = useState<Source[]>([]);
  const [tags, setTags] = useState<string[]>([]);
  const [categories, setCategories] = useState<Category[]>([]);
  const [config, setConfig] = useState<LibraryConfig | null>(null);
  const [error, setError] = useState('');
  const [uploading, setUploading] = useState(false);
  const [selected, setSelected] = useState<Set<string>>(new Set());
  const [downloading, setDownloading] = useState(false);
  const [assigning, setAssigning] = useState(false);
  const [adding, setAdding] = useState(false);
  const [notice, setNotice] = useState('');
  const [revision, setRevision] = useState(0);
  const [treeMode, setTreeMode] = useState<TreeMode>(() => {
    const saved = localStorage.getItem('treeMode');
    return saved === 'categories' || saved === 'tags' ? saved : 'folders';
  });
  const [groups, setGroups] = useState<Groups | null>(null);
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
  // Imports and preview images happen in the background; the list follows them.
  const { changes: backgroundChanges } = useActivity();
  // Files that were uploaded in the meantime show up as well.
  const upload = useUpload().state;
  // Not after every file, but every tenth and at the end.
  // Unpacked archives count as well.
  const stored = upload ? upload.saved + upload.archives.reduce((n, a) => n + a.imported, 0) : 0;
  const busy = upload ? upload.running || upload.archives.some(archiveActive) : false;
  const uploaded = upload ? (busy ? Math.floor(stored / 10) : stored + 1) : 0;
  const changes = backgroundChanges + uploaded;
  const {
    files,
    total,
    loadedPages,
    hasMore,
    loadMore,
    error: loadError,
  } = useFiles(queryString, revision, restore?.pages ?? 1, changes);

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
      api<Groups>('GET', '/api/library/groups'),
    ])
      .then(([f, t, c, config, g]) => {
        setGroups(g);
        setSources(f);
        setTags(t);
        setCategories(c);
        setConfig(config);
      })
      .catch((e: Error) => setError(e.message));
  }, [revision, changes]);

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

  function toggle(id: string) {
    setSelected((current) => {
      const next = new Set(current);
      if (!next.delete(id)) next.add(id);
      return next;
    });
  }

  async function downloadSelected() {
    setDownloading(true);
    try {
      const archive = await api<ArchiveLink>('POST', '/api/files/archive', {
        ids: [...selected],
      });
      const anchor = document.createElement('a');
      anchor.href = archive.path;
      anchor.click();
      setError('');
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setDownloading(false);
    }
  }

  async function deleteSelected() {
    if (!window.confirm(t('library.confirmDelete', { count: selected.size }))) return;
    setNotice('');
    const failed: string[] = [];
    let deleted = 0;
    for (const id of [...selected]) {
      // Only files of the library are removed from the disk; imported ones stay.
      const inLibrary = files.find((f) => f.id === id)?.root === 'library';
      try {
        await api('DELETE', `/api/files/${id}?deleteFile=${inLibrary}`);
        deleted++;
        setSelected((current) => {
          const next = new Set(current);
          next.delete(id);
          return next;
        });
      } catch (e) {
        failed.push((e as Error).message);
      }
    }
    setError(
      failed.length ? t('library.deleteFailed', { count: failed.length, reason: failed[0] }) : '',
    );
    if (deleted) setNotice(t('library.deleted', { count: deleted }));
    setRevision((r) => r + 1);
  }

  /** The entries that belong to the tree: another way of grouping starts without any of them. */
  const treeParams = [
    'root',
    'folder',
    'subfolders',
    'categoryId',
    'tags',
    'withoutCategory',
    'withoutTags',
  ];

  function changeTreeMode(next: TreeMode) {
    localStorage.setItem('treeMode', next);
    setTreeMode(next);
    toTop();
    setParams(
      (current) => {
        const params = new URLSearchParams(current);
        for (const name of treeParams) params.delete(name);
        return params;
      },
      { replace: true },
    );
  }

  function openGroup(id: string) {
    toTop();
    setParams(
      (current) => {
        const next = new URLSearchParams(current);
        for (const name of treeParams) next.delete(name);
        if (id === none) next.set(treeMode === 'tags' ? 'withoutTags' : 'withoutCategory', 'true');
        else if (id) next.set(treeMode === 'tags' ? 'tags' : 'categoryId', id);
        return next;
      },
      { replace: true },
    );
  }

  const groupTree = (() => {
    if (!groups || treeMode === 'folders') return null;
    const byTag = treeMode === 'tags';
    const selectedId = params.get(byTag ? 'withoutTags' : 'withoutCategory')
      ? none
      : (params.get(byTag ? 'tags' : 'categoryId') ?? '');
    return (
      <GroupTree
        key={treeMode}
        label={byTag ? t('library.tags') : t('library.categories')}
        all={groups.categories.reduce((sum, c) => sum + c.files, groups.withoutCategory)}
        groups={
          byTag
            ? groups.tags.map((t) => ({ key: t.name, name: t.name, files: t.files }))
            : groups.categories.map((c) => ({ key: c.id, name: c.name, files: c.files }))
        }
        withoutCount={byTag ? groups.withoutTags : groups.withoutCategory}
        selectedId={selectedId}
        onSelect={openGroup}
      />
    );
  })();

  /** What the user noted about a model: favourite, list of things to print, stage, prints and photos. */
  function badges(file: LibraryFile) {
    return [
      file.isFavorite && `★ ${t('library.favoriteMark')}`,
      file.wantToPrint && t('library.wantToPrintMark'),
      file.stage !== 'None' && t(`library.stages.${file.stage}`),
      file.printCount > 0 && t('library.printedTimes', { count: file.printCount }),
      file.photoCount > 0 && t('library.photos', { count: file.photoCount }),
      file.versionGroupId && (file.versionLabel || t('library.hasVersions')),
    ]
      .filter(Boolean)
      .join(' · ');
  }

  async function groupVersions() {
    setNotice('');
    try {
      await api('POST', '/api/files/versions', { ids: [...selected] });
      setNotice(t('library.versionsGrouped', { count: selected.size }));
      setRevision((r) => r + 1);
    } catch (e) {
      setNotice((e as Error).message);
    }
  }

  function changeLayout(next: string) {
    localStorage.setItem('layout', next);
    setLayout(next);
  }

  const moreFilters = [
    'status',
    'stage',
    'material',
    'maxPrintHours',
    'bedX',
    'bedY',
    'bedZ',
    'favorite',
    'wantToPrint',
    'neverPrinted',
    'subfolders',
  ];
  const activeMore = moreFilters.filter((name) => params.get(name)).length;
  const [moreOpen, setMoreOpen] = useState(activeMore > 0);

  const flag = (name: string, label: string) => (
    <label className="check">
      <input
        type="checkbox"
        checked={params.get(name) === 'true'}
        onChange={(e) => set(name, e.target.checked ? 'true' : '')}
      />{' '}
      {label}
    </label>
  );

  const number = (name: string, label: string, step = '1') => (
    <label>
      {label}
      <input
        type="number"
        min="0"
        step={step}
        className="narrow"
        value={params.get(name) ?? ''}
        onChange={(e) => set(name, e.target.value)}
      />
    </label>
  );

  const select = (name: string, label: string, options: [string, string][]) => (
    <label>
      {label}
      <select value={params.get(name) ?? ''} onChange={(e) => set(name, e.target.value)}>
        <option value="">{t('library.all')}</option>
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
      <h1>{t('library.title')}</h1>
      <SplitPane
        storageKey="treeWidth"
        initial={20}
        side={
          <>
            <div className="toolbar" role="group" aria-label={t('library.groupBy')}>
              {treeModes.map((mode) => (
                <button
                  key={mode}
                  type="button"
                  aria-pressed={treeMode === mode}
                  onClick={() => changeTreeMode(mode)}
                >
                  {t(`library.${mode}`)}
                </button>
              ))}
            </div>
            {groupTree ?? (
              <FolderTree sources={sources} selected={{ root, folder }} onSelect={openFolder} />
            )}
          </>
        }
      >
        <div className="toolbar">
          <button type="button" onClick={() => setUploading(true)}>
            {t('library.upload')}
          </button>
          <span role="group" aria-label={t('library.view')}>
            <button
              type="button"
              aria-pressed={layout === 'tiles'}
              onClick={() => changeLayout('tiles')}
            >
              {t('library.tiles')}
            </button>
            <button
              type="button"
              aria-pressed={layout === 'list'}
              onClick={() => changeLayout('list')}
            >
              {t('library.list')}
            </button>
          </span>
        </div>

        <div className="toolbar" role="group" aria-label={t('library.selection')}>
          <button
            type="button"
            onClick={() => setSelected(new Set([...selected, ...files.map((f) => f.id)]))}
            disabled={files.length === 0}
          >
            {t('library.selectAll')}
          </button>
          <button type="button" onClick={() => setSelected(new Set())} disabled={!selected.size}>
            {t('library.clearSelection')}
          </button>
          <button
            type="button"
            onClick={() => void downloadSelected()}
            disabled={!selected.size || downloading}
          >
            {t('library.downloadSelection')}
          </button>
          <button
            type="button"
            onClick={() => {
              setNotice('');
              setAssigning(true);
            }}
            disabled={!selected.size}
          >
            {t('library.assign')}
          </button>
          <button type="button" onClick={() => void groupVersions()} disabled={selected.size < 2}>
            {t('library.groupVersions')}
          </button>
          <button
            type="button"
            onClick={() => {
              setNotice('');
              setAdding(true);
            }}
            disabled={!selected.size}
          >
            {t('library.addToProject')}
          </button>
          {selected.size > 0 && (
            <button type="button" className="danger" onClick={() => void deleteSelected()}>
              {t('library.delete')}
            </button>
          )}
          <span role="status">
            {selected.size ? t('library.selectedCount', { count: selected.size }) : ''}
          </span>
        </div>

        <div className="filters" role="search">
          <label>
            {t('library.search')}
            <input
              type="search"
              value={params.get('search') ?? ''}
              onChange={(e) => set('search', e.target.value)}
            />
          </label>
          {select(
            'categoryId',
            t('library.category'),
            categories.map((c) => [c.id, c.name]),
          )}
          {select(
            'tags',
            t('library.tag'),
            tags.map((t) => [t, t]),
          )}
          {select('format', t('library.type'), Object.entries(formatNames))}
          <details
            className="more-filters"
            open={moreOpen || undefined}
            onToggle={(e) => setMoreOpen(e.currentTarget.open)}
          >
            <summary>
              {t('library.moreFilters')}
              {activeMore > 0 && ` (${activeMore})`}
            </summary>
            <div className="filters">
              {select(
                'status',
                t('library.status'),
                fileStatuses.map((s) => [s, t(`library.fileStatus.${s}`)]),
              )}
              {select(
                'stage',
                t('library.stage'),
                modelStages.filter((s) => s !== 'None').map((s) => [s, t(`library.stages.${s}`)]),
              )}
              <label>
                {t('library.material')}
                <input
                  type="search"
                  className="narrow"
                  value={params.get('material') ?? ''}
                  onChange={(e) => set('material', e.target.value)}
                />
              </label>
              {number('maxPrintHours', t('library.maxPrintHours'), '0.5')}
              <fieldset className="bed">
                <legend>{t('library.bed')}</legend>
                {number('bedX', 'X')}
                {number('bedY', 'Y')}
                {number('bedZ', 'Z')}
              </fieldset>
              {flag('favorite', t('library.favorite'))}
              {flag('wantToPrint', t('library.wantToPrint'))}
              {flag('neverPrinted', t('library.neverPrinted'))}
              {root && (
                <label className="check">
                  <input
                    type="checkbox"
                    checked={subfolders}
                    onChange={(e) => set('subfolders', e.target.checked ? '1' : '')}
                  />{' '}
                  {t('library.subfolders')}
                </label>
              )}
            </div>
          </details>
        </div>

        {(error || loadError) && (
          <p role="alert" className="error">
            {error || loadError}
          </p>
        )}
        <p role="status">{t('library.files', { count: total })}</p>
        {notice && <p role="status">{notice}</p>}

        <ul ref={list} className={layout === 'tiles' ? 'tiles' : 'list'}>
          {files.map((file) => (
            <li key={file.id} className="pickable">
              <input
                type="checkbox"
                className="pick"
                aria-label={t('library.select', { name: file.name })}
                checked={selected.has(file.id)}
                onChange={() => toggle(file.id)}
              />
              <Link to={`/dateien/${file.id}`} onClick={remember}>
                <Thumbnail id={file.id} version={file.thumbnailVersion} format={file.format} />
                <span>
                  <strong>{file.name}</strong>
                  <small>
                    {formatNames[file.format]} · {formatSize(file.sizeBytes)}
                    {file.categoryName && ` · ${file.categoryName}`}
                    {file.status !== 'Available' && ` · ${t(`library.fileStatus.${file.status}`)}`}
                  </small>
                  {badges(file) && <small className="badges">{badges(file)}</small>}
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

      {assigning && (
        <AssignDialog
          ids={[...selected]}
          paths={files.filter((f) => selected.has(f.id)).map((f) => f.path)}
          categories={categories}
          tags={tags}
          onClose={() => setAssigning(false)}
          onDone={(count) => {
            setAssigning(false);
            setNotice(t('library.changed', { count }));
            setRevision((r) => r + 1);
          }}
        />
      )}

      {adding && (
        <AddToProjectDialog
          ids={[...selected]}
          onClose={() => setAdding(false)}
          onDone={(result) => {
            setAdding(false);
            setSelected(new Set());
            setError('');
            setNotice(
              [
                t('addToProject.added', { count: result.added }),
                result.skipped ? t('addToProject.skipped', { count: result.skipped }) : '',
              ]
                .filter(Boolean)
                .join(' '),
            );
            setRevision((r) => r + 1);
          }}
        />
      )}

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
