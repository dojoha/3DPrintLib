import { useTranslation } from 'react-i18next';
import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { Link } from 'react-router';
import { api, authorized, failure } from '../api';
import i18n from '../i18n';
import CardMenu from '../components/CardMenu';
import ImageViewer from '../components/ImageViewer';
import SplitPane from '../components/SplitPane';
import Tree, { type TreeNode } from '../components/Tree';
import type { ArchiveLink, Category } from '../library/types';
import { formatSize } from '../library/types';
import { formatNumber as number } from '../i18n/format';
import Thumbnail from '../preview/Thumbnail';
import { type Entry, useUpload } from '../upload/context';
import FilePreview from './FilePreview';
import LibraryPicker from './LibraryPicker';
import ProjectInfo from './ProjectInfo';
import type { FolderListing, Project, ProjectFile, ProjectTreeEntry } from './types';

interface Node extends TreeNode<Node> {
  project?: string;
  folder?: string;
  trash?: boolean;
}

const rootId = 'root';
const parentsOf = (file: File) => (file.webkitRelativePath || '').split('/').slice(0, -1);
const last = (path: string) => path.split('/').at(-1) ?? path;

/** Nested nodes for the folder paths of one project. */
function folderNodes(project: ProjectTreeEntry): Node[] {
  const roots: Node[] = [];
  const byPath = new Map<string, Node>();
  for (const path of [...project.folders].sort((a, b) => a.localeCompare(b, i18n.language))) {
    const node: Node = {
      id: `f:${project.id}:${path}`,
      label: last(path),
      icon: <span aria-hidden="true">📁 </span>,
      project: project.id,
      folder: path,
      children: [],
    };
    byPath.set(path, node);
    const parent = byPath.get(path.split('/').slice(0, -1).join('/'));
    (parent?.children ?? roots).push(node);
  }
  return roots;
}

export default function ProjectsPage() {
  const { t } = useTranslation();
  const [tree, setTree] = useState<ProjectTreeEntry[]>([]);
  const [projects, setProjects] = useState<Project[]>([]);
  const [categories, setCategories] = useState<Category[]>([]);
  const [selected, setSelected] = useState<Node | null>(null);
  const [listing, setListing] = useState<FolderListing | null>(null);
  const [trash, setTrash] = useState<ProjectFile[]>([]);
  const [marked, setMarked] = useState<Set<string>>(new Set());
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const [picking, setPicking] = useState(false);
  const [viewing, setViewing] = useState<ProjectFile | null>(null);
  const files = useRef<HTMLInputElement>(null);
  const directory = useRef<HTMLInputElement>(null);
  const { start, state } = useUpload();
  const uploading = state?.running ?? false;

  const project = projects.find((p) => p.id === selected?.project) ?? null;

  const loadTree = useCallback(async () => {
    const [t, p] = await Promise.all([
      api<ProjectTreeEntry[]>('GET', '/api/projects/tree'),
      api<Project[]>('GET', '/api/projects'),
    ]);
    setTree(t);
    setProjects(p);
  }, []);

  const loadContent = useCallback(async (node: Node | null) => {
    if (!node?.project) return;
    if (node.trash) {
      setTrash(await api<ProjectFile[]>('GET', `/api/projects/${node.project}/trash`));
    } else {
      setListing(
        await api<FolderListing>(
          'GET',
          `/api/projects/${node.project}/folder?path=${encodeURIComponent(node.folder ?? '')}`,
        ),
      );
    }
  }, []);

  const reload = useCallback(async () => {
    try {
      await loadTree();
      await loadContent(selected);
      setError('');
    } catch (e) {
      setError((e as Error).message);
    }
  }, [loadTree, loadContent, selected]);

  useEffect(() => {
    Promise.all([
      api<ProjectTreeEntry[]>('GET', '/api/projects/tree'),
      api<Project[]>('GET', '/api/projects'),
      api<Category[]>('GET', '/api/library/categories'),
    ])
      .then(([t, p, c]) => {
        setTree(t);
        setProjects(p);
        setCategories(c);
      })
      .catch((e: Error) => setError(e.message));
  }, []);

  /** Chooses a node and starts with an empty listing until the content has arrived. */
  const select = useCallback(
    (node: Node | null) => {
      setSelected(node);
      setMarked(new Set());
      setListing(null);
      setTrash([]);
      loadContent(node).catch((e: Error) => setError(e.message));
    },
    [loadContent],
  );

  // Uploads run in the background; the listing follows when they are done.
  const wasRunning = useRef(false);
  useEffect(() => {
    if (wasRunning.current && !uploading) void reload();
    wasRunning.current = uploading;
  }, [uploading, reload]);

  const top: Node = useMemo(
    () => ({
      id: rootId,
      label: i18n.t('projects.title'),
      children: tree.map((p) => ({
        id: `p:${p.id}`,
        label: p.name,
        icon: <span aria-hidden="true">🗂 </span>,
        project: p.id,
        folder: '',
        children: [
          ...folderNodes(p),
          ...(p.trashed > 0
            ? [
                {
                  id: `t:${p.id}`,
                  label: i18n.t('projects.trashNode', { count: p.trashed }),
                  icon: <span aria-hidden="true">🗑 </span>,
                  project: p.id,
                  trash: true,
                  children: [],
                },
              ]
            : []),
        ],
      })),
    }),
    [tree],
  );

  async function run(action: () => Promise<unknown>, done = '') {
    try {
      await action();
      setError('');
      setNotice(done);
      await reload();
    } catch (e) {
      setError((e as Error).message);
    }
  }

  const folder = selected?.folder ?? '';
  const inside = (name: string) => [folder, name].filter(Boolean).join('/');

  function createProject() {
    const name = window.prompt(t('projects.promptName'));
    if (!name?.trim()) return;
    void run(async () => {
      const created = await api<Project>('POST', '/api/projects', { name: name.trim() });
      await loadTree();
      select({
        id: `p:${created.id}`,
        label: created.name,
        project: created.id,
        folder: '',
        children: [],
      });
    });
  }

  function createFolder() {
    const name = window.prompt(t('projects.promptFolder'));
    if (!name?.trim() || !project) return;
    void run(() =>
      api('POST', `/api/projects/${project.id}/folders`, { path: inside(name.trim()) }),
    );
  }

  function chosen(list: FileList | null) {
    if (!project || !list?.length) return;
    // Hidden and system files (.DS_Store, Thumbs.db, …) are not part of a project.
    const usable = [...list].filter(
      (file) => !file.name.startsWith('.') && !/^(thumbs\.db|desktop\.ini)$/i.test(file.name),
    );
    const entries: Entry[] = usable.map((file) => ({
      file,
      folder: [folder, ...parentsOf(file)].filter(Boolean).join('/'),
      projectId: project.id,
    }));
    start(entries, undefined);
  }

  async function download(file: ProjectFile) {
    const response = await authorized(`/api/projects/${project!.id}/files/${file.id}/content`);
    if (!response.ok) throw await failure(response);
    const anchor = document.createElement('a');
    anchor.href = URL.createObjectURL(await response.blob());
    anchor.download = file.name;
    anchor.click();
    URL.revokeObjectURL(anchor.href);
  }

  async function zip(body: { folder?: string; ids?: string[] }, projectId = project!.id) {
    const archive = await api<ArchiveLink>('POST', `/api/projects/${projectId}/archive`, body);
    const anchor = document.createElement('a');
    anchor.href = archive.path;
    anchor.click();
  }

  function deleteProject(target: Project) {
    if (!window.confirm(t('projects.info.confirmDelete', { name: target.name }))) return;
    void run(async () => {
      await api('DELETE', `/api/projects/${target.id}`);
      await loadTree();
    });
  }

  async function deleteMarkedProjects() {
    const chosen = projects.filter((p) => marked.has(p.id));
    if (!window.confirm(t('projects.confirmDeleteMany', { count: chosen.length }))) return;
    const failed: string[] = [];
    for (const target of chosen) {
      try {
        await api('DELETE', `/api/projects/${target.id}`);
      } catch (e) {
        failed.push(`${target.name}: ${(e as Error).message}`);
      }
    }
    setMarked(new Set());
    setError(failed.join(' | '));
    setNotice(failed.length ? '' : t('projects.deletedMany', { count: chosen.length }));
    try {
      await loadTree();
    } catch (e) {
      setError((e as Error).message);
    }
  }

  function renameFile(file: ProjectFile) {
    const name = window.prompt(t('projects.promptRename'), file.name);
    if (name?.trim())
      void run(() =>
        api('PUT', `/api/projects/${project!.id}/files/${file.id}`, { name: name.trim() }),
      );
  }

  function moveFile(file: ProjectFile) {
    const target = window.prompt(t('projects.promptMove'), file.folder);
    if (target !== null)
      void run(() =>
        api('PUT', `/api/projects/${project!.id}/files/${file.id}`, { folder: target.trim() }),
      );
  }

  function renameFolder(path: string) {
    const target = window.prompt(t('projects.promptFolderPath'), path);
    if (target?.trim() && target !== path)
      void run(async () => {
        await api('PUT', `/api/projects/${project!.id}/folders`, { path, newPath: target.trim() });
        if (selected?.folder === path) select({ ...selected, folder: target.trim() });
      });
  }

  function removeFolder(path: string) {
    if (!window.confirm(t('projects.confirmDeleteFolder', { path }))) return;
    void run(() =>
      api('DELETE', `/api/projects/${project!.id}/folders?path=${encodeURIComponent(path)}`),
    );
  }

  function setCover(file: ProjectFile) {
    void run(
      () =>
        api('PUT', `/api/projects/${project!.id}`, {
          ...project,
          tags: project!.tags,
          coverFileId: file.id,
        }),
      t('projects.coverSet'),
    );
  }

  function toggle(id: string) {
    setMarked((current) => {
      const next = new Set(current);
      if (!next.delete(id)) next.add(id);
      return next;
    });
  }

  return (
    <div className="explorer">
      <h1>{t('projects.title')}</h1>
      <SplitPane
        storageKey="projectTreeWidth"
        initial={25}
        side={
          <>
            <div className="toolbar">
              <button type="button" onClick={createProject}>
                {t('projects.newProject')}
              </button>
            </div>
            <Tree
              label={t('projects.title')}
              top={top}
              selectedId={selected?.id ?? rootId}
              openByDefault={(node) =>
                node.id === rootId ||
                (!!selected &&
                  selected.id.includes(node.project ?? '\0') &&
                  node.project !== undefined &&
                  !node.folder)
              }
              onSelect={(node) => select(node.id === rootId ? null : node)}
            />
          </>
        }
      >
        {error && (
          <p role="alert" className="error">
            {error}
          </p>
        )}
        {notice && <p role="status">{notice}</p>}

        {!project && (
          <>
            <p>{projects.length === 0 ? t('projects.empty') : t('projects.choose')}</p>
            {projects.length > 0 && (
              <div className="toolbar">
                <button
                  type="button"
                  className="danger"
                  disabled={projects.every((p) => !marked.has(p.id))}
                  onClick={() => void deleteMarkedProjects()}
                >
                  {t('projects.deleteProjects', {
                    count: projects.filter((p) => marked.has(p.id)).length,
                  })}
                </button>
              </div>
            )}
            {projects.length > 0 && (
              <table className="project-list">
                <thead>
                  <tr>
                    <th scope="col">
                      <input
                        type="checkbox"
                        aria-label={t('projects.selectAll')}
                        checked={projects.every((p) => marked.has(p.id))}
                        onChange={(e) =>
                          setMarked(
                            e.target.checked ? new Set(projects.map((p) => p.id)) : new Set(),
                          )
                        }
                      />
                    </th>
                    <th scope="col">{t('projects.nameCol')}</th>
                    <th scope="col">{t('projects.filesCol')}</th>
                    <th scope="col">
                      <span className="visually-hidden">{t('common.actions')}</span>
                    </th>
                  </tr>
                </thead>
                <tbody>
                  {projects.map((p) => (
                    <tr
                      key={p.id}
                      className="project-row"
                      onClick={() =>
                        select({
                          id: `p:${p.id}`,
                          label: p.name,
                          project: p.id,
                          folder: '',
                          children: [],
                        })
                      }
                    >
                      <td onClick={(e) => e.stopPropagation()}>
                        <input
                          type="checkbox"
                          aria-label={t('library.select', { name: p.name })}
                          checked={marked.has(p.id)}
                          onChange={() => toggle(p.id)}
                        />
                      </td>
                      <th scope="row">
                        <span aria-hidden="true">🗂 </span>
                        {p.name}
                      </th>
                      <td>{number(p.files)}</td>
                      <td className="actions">
                        <button
                          type="button"
                          onClick={(e) => {
                            e.stopPropagation();
                            void zip({}, p.id).catch((err: Error) => setError(err.message));
                          }}
                        >
                          {t('projects.downloadZip')}
                        </button>{' '}
                        <button
                          type="button"
                          className="danger"
                          onClick={(e) => {
                            e.stopPropagation();
                            deleteProject(p);
                          }}
                        >
                          {t('common.delete')}
                        </button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          </>
        )}

        {project && selected?.trash && (
          <>
            <h2>{t('projects.trashTitle', { name: project.name })}</h2>
            <div className="toolbar">
              <button
                type="button"
                disabled={trash.length === 0}
                onClick={() => {
                  if (window.confirm(t('projects.confirmEmptyTrash')))
                    void run(
                      () => api('DELETE', `/api/projects/${project.id}/trash`),
                      t('projects.trashEmptied'),
                    );
                }}
              >
                {t('projects.emptyTrash')}
              </button>
            </div>
            <div className="file-frame">
              <table>
                <thead>
                  <tr>
                    <th>{t('projects.nameCol')}</th>
                    <th>{t('projects.folderCol')}</th>
                    <th>{t('projects.sizeCol')}</th>
                    <th>{t('common.actions')}</th>
                  </tr>
                </thead>
                <tbody>
                  {trash.map((file) => (
                    <tr key={file.id}>
                      <td>{file.name}</td>
                      <td>{file.folder || '–'}</td>
                      <td>{formatSize(file.sizeBytes)}</td>
                      <td>
                        <button
                          type="button"
                          onClick={() =>
                            void run(() =>
                              api('POST', `/api/projects/${project.id}/trash/${file.id}/restore`),
                            )
                          }
                        >
                          {t('projects.restore')}
                        </button>{' '}
                        <button
                          type="button"
                          onClick={() =>
                            void run(() =>
                              api('DELETE', `/api/projects/${project.id}/trash/${file.id}`),
                            )
                          }
                        >
                          {t('projects.purge')}
                        </button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </>
        )}

        {project && !selected?.trash && (
          <>
            <h2>{folder ? `${project.name} / ${folder}` : project.name}</h2>
            {!folder && (
              <ProjectInfo
                project={project}
                categories={categories}
                onSaved={reload}
                onDeleted={() => {
                  select(null);
                  void loadTree();
                }}
              />
            )}
            <div className="toolbar" role="group" aria-label={t('common.actions')}>
              <button type="button" onClick={createFolder}>
                {t('projects.newFolder')}
              </button>
              <button type="button" onClick={() => files.current?.click()}>
                {t('projects.uploadFiles')}
              </button>
              <button type="button" onClick={() => directory.current?.click()}>
                {t('projects.uploadFolder')}
              </button>
              <button type="button" onClick={() => setPicking(true)}>
                {t('projects.addFromLibrary')}
              </button>
              <button
                type="button"
                onClick={() =>
                  void zip(folder ? { folder } : {}).catch((e: Error) => setError(e.message))
                }
              >
                {folder ? t('projects.zipFolder') : t('projects.zipProject')}
              </button>
              <button
                type="button"
                disabled={!marked.size}
                onClick={() =>
                  void zip({ ids: [...marked] }).catch((e: Error) => setError(e.message))
                }
              >
                {t('projects.zipSelection')}
              </button>
              <button
                type="button"
                disabled={!marked.size}
                onClick={() =>
                  void run(async () => {
                    for (const id of marked)
                      await api('DELETE', `/api/projects/${project.id}/files/${id}`);
                  })
                }
              >
                {t('projects.deleteSelection')}
              </button>
              {folder && (
                <>
                  <button type="button" onClick={() => renameFolder(folder)}>
                    {t('projects.renameFolderMove')}
                  </button>
                  <button type="button" onClick={() => removeFolder(folder)}>
                    {t('projects.deleteFolder')}
                  </button>
                </>
              )}
              <input
                ref={files}
                type="file"
                multiple
                hidden
                aria-label={t('projects.chooseFiles')}
                onChange={(e) => {
                  chosen(e.target.files);
                  e.target.value = '';
                }}
              />
              <input
                ref={directory}
                type="file"
                hidden
                aria-label={t('projects.chooseFolder')}
                {...{ webkitdirectory: '' }}
                onChange={(e) => {
                  chosen(e.target.files);
                  e.target.value = '';
                }}
              />
            </div>

            {listing && listing.files.length + listing.folders.length === 0 && (
              <p>{t('projects.folderEmpty')}</p>
            )}
            <ul className="tiles">
              {listing?.folders.map((f) => (
                <li key={f.path} className="pickable">
                  <button
                    type="button"
                    className="card"
                    onClick={() =>
                      select({
                        id: `f:${project.id}:${f.path}`,
                        label: f.name,
                        project: project.id,
                        folder: f.path,
                        children: [],
                      })
                    }
                  >
                    <span className="thumbnail placeholder" aria-hidden="true">
                      📁
                    </span>
                    <span>
                      <strong>{f.name}</strong>
                      <small>
                        {t('library.files', { count: f.files })}
                        {f.folders > 0 && ` · ${t('projects.subfolders', { count: f.folders })}`}
                      </small>
                    </span>
                  </button>
                  <CardMenu
                    label={t('projects.actionsFor', { name: f.name })}
                    items={[
                      { label: t('projects.renameMove'), onSelect: () => renameFolder(f.path) },
                      { label: t('common.delete'), onSelect: () => removeFolder(f.path) },
                    ]}
                  />
                </li>
              ))}
              {listing?.files.map((file) => {
                const content = (
                  <>
                    {file.modelId ? (
                      <Thumbnail id={file.modelId} version={file.thumbnailVersion} />
                    ) : (
                      <FilePreview
                        projectId={project.id}
                        id={file.id}
                        name={file.name}
                        sizeBytes={file.sizeBytes}
                      />
                    )}
                    <span>
                      <strong>{file.name}</strong>
                      <small>{formatSize(file.sizeBytes)}</small>
                    </span>
                  </>
                );
                return (
                  <li key={file.id} className="pickable">
                    <input
                      type="checkbox"
                      className="pick"
                      aria-label={t('library.select', { name: file.name })}
                      checked={marked.has(file.id)}
                      onChange={() => toggle(file.id)}
                    />
                    {file.modelId ? (
                      <Link to={`/dateien/${file.modelId}`}>{content}</Link>
                    ) : file.isImage ? (
                      <button type="button" className="card" onClick={() => setViewing(file)}>
                        {content}
                      </button>
                    ) : (
                      <div className="card">{content}</div>
                    )}
                    <CardMenu
                      label={t('projects.actionsFor', { name: file.name })}
                      items={[
                        {
                          label: t('projects.download'),
                          onSelect: () =>
                            void download(file).catch((e: Error) => setError(e.message)),
                        },
                        { label: t('projects.rename'), onSelect: () => renameFile(file) },
                        { label: t('projects.move'), onSelect: () => moveFile(file) },
                        ...(file.modelId || file.isImage
                          ? [{ label: t('projects.asCover'), onSelect: () => setCover(file) }]
                          : []),
                        {
                          label: t('common.delete'),
                          onSelect: () =>
                            void run(() =>
                              api('DELETE', `/api/projects/${project.id}/files/${file.id}`),
                            ),
                        },
                      ]}
                    />
                  </li>
                );
              })}
            </ul>
          </>
        )}
      </SplitPane>

      {viewing && project && (
        <ImageViewer
          path={`/api/projects/${project.id}/files/${viewing.id}/content`}
          name={viewing.name}
          onClose={() => setViewing(null)}
        />
      )}

      {picking && project && (
        <LibraryPicker
          projectId={project.id}
          folder={folder}
          onClose={() => setPicking(false)}
          onDone={(result) => {
            setPicking(false);
            void run(
              () => Promise.resolve(),
              [
                t('addToProject.added', { count: result.added }),
                result.skipped ? t('addToProject.skipped', { count: result.skipped }) : '',
              ]
                .filter(Boolean)
                .join(' '),
            );
          }}
        />
      )}
    </div>
  );
}
