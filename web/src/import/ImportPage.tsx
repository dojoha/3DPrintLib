import { sourceName } from '../library/FolderTree';
import { useTranslation } from 'react-i18next';
import { formatDateTime } from '../i18n/format';
import ImportFolderTree from './ImportFolderTree';
import { describeReason, type Localized } from '../i18n/problem';
import { type KeyboardEvent, useCallback, useEffect, useRef, useState } from 'react';
import { Link } from 'react-router';
import { api } from '../api';
import type { Category } from '../library/types';

type JobState = 'Queued' | 'Running' | 'Completed' | 'Cancelled' | 'Failed';
type Outcome = 'Imported' | 'Duplicate' | 'Skipped' | 'Failed' | 'Removed';

interface Job {
  id: string;
  rootKey: string;
  folder: string;
  dryRun: boolean;
  state: JobState;
  found: number;
  imported: number;
  duplicates: number;
  skipped: number;
  removed: number;
  notice: Localized | null;
  failed: number;
  currentPath: string | null;
  cancelRequested: boolean;
  error: Localized | null;
  entries: { path: string; outcome: Outcome; reason: Localized | null }[];
}

interface Settings {
  maximumDepth: number | null;
  excludeHidden: boolean;
  excludePatterns: string[];
  followSymlinks: boolean;
  categoryId: string | null;
  tags: string[];
  duplicates: 'Skip' | 'Mark';
}

interface Source {
  id: string;
  rootKey: string;
  folder: string;
  settings: Settings;
  rescanEnabled: boolean;
  lastRunUtc: string;
}

type Tab = 'source' | 'options' | 'run' | 'known';
const tabs: Tab[] = ['source', 'options', 'run', 'known'];

const isActive = (job: Job) => job.state === 'Queued' || job.state === 'Running';

const list = (text: string) =>
  text
    .split(',')
    .map((part) => part.trim())
    .filter(Boolean);

export default function ImportPage() {
  const { t } = useTranslation();
  const [roots, setRoots] = useState<{ key: string }[] | null>(null);
  const [categories, setCategories] = useState<Category[]>([]);
  const [root, setRoot] = useState('');
  const [folder, setFolder] = useState('');
  const [job, setJob] = useState<Job | null>(null);
  const [sources, setSources] = useState<Source[]>([]);
  const [error, setError] = useState('');

  const [depth, setDepth] = useState('');
  const [excludeHidden, setExcludeHidden] = useState(true);
  const [patterns, setPatterns] = useState('.git, node_modules');
  const [followSymlinks, setFollowSymlinks] = useState(false);
  const [categoryId, setCategoryId] = useState('');
  const [tags, setTags] = useState('');
  const [duplicates, setDuplicates] = useState<'Skip' | 'Mark'>('Skip');
  const [rescan, setRescan] = useState(false);
  const [tab, setTab] = useState<Tab>('source');
  const tabList = useRef<HTMLDivElement>(null);

  const fail = (e: Error) => setError(e.message);

  const loadSources = useCallback(
    () =>
      api<Source[]>('GET', '/api/import/sources')
        .then(setSources)
        .catch((e: Error) => setError(e.message)),
    [],
  );

  useEffect(() => {
    Promise.all([
      api<{ key: string }[]>('GET', '/api/import/roots'),
      api<Category[]>('GET', '/api/library/categories'),
      api<Job[]>('GET', '/api/import/jobs'),
    ])
      .then(([r, c, jobs]) => {
        setRoots(r);
        setCategories(c);
        setRoot(r[0]?.key ?? '');
        // Coming back to the page shows the running or last import again.
        const latest = jobs[0];
        if (latest) {
          return api<Job>('GET', `/api/import/jobs/${latest.id}`).then((found) => {
            setJob(found);
            if (isActive(found)) setTab('run');
          });
        }
      })
      .catch(fail);
    void loadSources();
  }, [loadSources]);

  // Progress by polling while the job is not finished.
  useEffect(() => {
    if (!job || !isActive(job)) return;
    const timer = setTimeout(() => {
      api<Job>('GET', `/api/import/jobs/${job.id}`)
        .then((next) => {
          setJob(next);
          if (!isActive(next)) void loadSources();
        })
        .catch(fail);
    }, 1000);
    return () => clearTimeout(timer);
  }, [job, loadSources]);

  async function start(body: object) {
    setError('');
    try {
      const started = await api<Job>('POST', '/api/import/jobs', body);
      setJob(started);
      setTab('run');
    } catch (e) {
      fail(e as Error);
    }
  }

  const run = (dryRun: boolean) =>
    start({
      rootKey: root,
      folder,
      dryRun,
      rescan,
      settings: {
        maximumDepth: depth === '' ? null : Number(depth),
        excludeHidden,
        excludePatterns: list(patterns),
        followSymlinks,
        categoryId: categoryId || null,
        tags: list(tags),
        duplicates,
      },
    });

  async function change(action: Promise<unknown>) {
    setError('');
    await action.catch(fail);
    await loadSources();
  }

  const check = (label: string, value: boolean, set: (next: boolean) => void) => (
    <label className="check">
      {label} <input type="checkbox" checked={value} onChange={(e) => set(e.target.checked)} />
    </label>
  );

  // Arrow keys move between the tabs, as in the ARIA tabs pattern.
  function tabKeys(event: KeyboardEvent) {
    const step = { ArrowRight: 1, ArrowLeft: -1 }[event.key];
    const home = event.key === 'Home' ? 0 : event.key === 'End' ? tabs.length - 1 : undefined;
    if (step === undefined && home === undefined) return;
    event.preventDefault();
    const next = tabs[home ?? (tabs.indexOf(tab) + step! + tabs.length) % tabs.length]!;
    setTab(next);
    tabList.current?.querySelector<HTMLElement>(`#import-tab-${next}`)?.focus();
  }

  const panel = (id: Tab) => ({
    id: `import-panel-${id}`,
    role: 'tabpanel',
    'aria-labelledby': `import-tab-${id}`,
    hidden: tab !== id,
  });

  const segments = folder ? folder.split('/') : [];

  return (
    <>
      <h1>{t('import.title')}</h1>
      <p>{t('import.intro')}</p>
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}

      {roots?.length === 0 && <p>{t('import.noRoots')}</p>}

      {root && (
        <div className="folder">
          <div ref={tabList} role="tablist" aria-label={t('import.title')} className="folder-tabs">
            {tabs.map((id) => (
              <button
                key={id}
                id={`import-tab-${id}`}
                type="button"
                role="tab"
                aria-selected={tab === id}
                aria-controls={`import-panel-${id}`}
                tabIndex={tab === id ? 0 : -1}
                onClick={() => setTab(id)}
                onKeyDown={tabKeys}
              >
                {t(`import.tab.${id}`)}
              </button>
            ))}
          </div>
          <div className="folder-sheet">
            <form
              hidden={tab !== 'source' && tab !== 'options'}
              onSubmit={(e) => {
                e.preventDefault();
                void run(true);
              }}
            >
              <div {...panel('source')}>
                <label>
                  {t('import.root')}
                  <select
                    value={root}
                    onChange={(e) => {
                      setRoot(e.target.value);
                      setFolder('');
                    }}
                  >
                    {roots?.map((r) => (
                      <option key={r.key} value={r.key}>
                        {sourceName(r.key)}
                      </option>
                    ))}
                  </select>
                </label>

                <p>
                  {t('import.directory')}{' '}
                  <strong>{[sourceName(root), ...segments].join(' / ')}</strong>
                </p>
                <ImportFolderTree key={root} root={root} selected={folder} onSelect={setFolder} />
              </div>

              <div {...panel('options')}>
                <div className="options">
                  <label>
                    {t('import.depth')}
                    <input
                      type="number"
                      min={0}
                      max={100}
                      value={depth}
                      onChange={(e) => setDepth(e.target.value)}
                    />
                  </label>
                  <label>
                    {t('import.patterns')}
                    <input value={patterns} onChange={(e) => setPatterns(e.target.value)} />
                  </label>
                  {check(t('import.hidden'), excludeHidden, setExcludeHidden)}
                  {check(t('import.symlinks'), followSymlinks, setFollowSymlinks)}
                  <label>
                    {t('import.category')}
                    <select value={categoryId} onChange={(e) => setCategoryId(e.target.value)}>
                      <option value="">{t('common.none')}</option>
                      {categories.map((c) => (
                        <option key={c.id} value={c.id}>
                          {c.name}
                        </option>
                      ))}
                    </select>
                  </label>
                  <label>
                    {t('import.tagsAll')}
                    <input value={tags} onChange={(e) => setTags(e.target.value)} />
                  </label>
                  <label>
                    {t('import.duplicates')}
                    <select
                      value={duplicates}
                      onChange={(e) => setDuplicates(e.target.value as 'Skip' | 'Mark')}
                    >
                      <option value="Skip">{t('import.dupSkip')}</option>
                      <option value="Mark">{t('import.dupMark')}</option>
                    </select>
                  </label>
                  {check(t('import.rescan'), rescan, setRescan)}
                </div>
              </div>

              <div className="toolbar">
                <button type="submit" disabled={job !== null && isActive(job)}>
                  {t('import.preview')}
                </button>
                <button
                  type="button"
                  disabled={job !== null && isActive(job)}
                  onClick={() => void run(false)}
                >
                  {t('import.run')}
                </button>
                {job !== null && isActive(job) && (
                  <button
                    type="button"
                    disabled={job.cancelRequested}
                    onClick={() => void api('DELETE', `/api/import/jobs/${job.id}`).catch(fail)}
                  >
                    {job.cancelRequested ? t('activity.stopping') : t('common.cancel')}
                  </button>
                )}
              </div>
            </form>

            <div {...panel('run')}>
              {job ? (
                <section aria-labelledby="job-title">
                  <h2 id="job-title">
                    {job.dryRun ? t('activity.preview') : t('activity.import')}:{' '}
                    {[sourceName(job.rootKey), job.folder].join(' / ')}
                  </h2>
                  <p role="status">
                    {t(job.dryRun ? 'import.summaryDry' : 'import.summary', {
                      state: t(`import.state.${job.state}`),
                      found: job.found,
                      imported: job.imported,
                      duplicates: job.duplicates,
                      skipped: job.skipped,
                      failed: job.failed,
                      removed: job.removed,
                    })}
                  </p>
                  {job.error && (
                    <p role="alert" className="error">
                      {describeReason(job.error)}
                    </p>
                  )}
                  {job.notice && <p role="status">{describeReason(job.notice)}</p>}
                  {isActive(job) && (
                    <>
                      <progress
                        aria-label={t('import.progress')}
                        max={Math.max(job.found, 1)}
                        value={job.imported + job.duplicates + job.skipped + job.failed}
                      />
                      <p>{job.currentPath}</p>
                      <button
                        type="button"
                        disabled={job.cancelRequested}
                        onClick={() => void api('DELETE', `/api/import/jobs/${job.id}`).catch(fail)}
                      >
                        {job.cancelRequested ? t('activity.stopping') : t('common.cancel')}
                      </button>
                    </>
                  )}
                  {!job.dryRun && job.imported > 0 && !isActive(job) && (
                    <p>
                      <Link to={`/?root=${encodeURIComponent(job.rootKey)}`}>
                        {t('import.toLibrary')}
                      </Link>
                    </p>
                  )}
                  {job.entries?.length > 0 && (
                    <details open={job.failed > 0}>
                      <summary>{t('import.files', { count: job.entries.length })}</summary>
                      {/* Scrolls in its own frame, so that the page does not grow with every file. */}
                      <div
                        className="file-frame"
                        role="region"
                        aria-label={t('import.fileList')}
                        // eslint-disable-next-line jsx-a11y/no-noninteractive-tabindex -- scrollable by keyboard
                        tabIndex={0}
                      >
                        <table>
                          <thead>
                            <tr>
                              <th scope="col">{t('import.path')}</th>
                              <th scope="col">{t('import.result')}</th>
                              <th scope="col">{t('import.reason')}</th>
                            </tr>
                          </thead>
                          <tbody>
                            {job.entries.map((entry) => (
                              <tr key={entry.path}>
                                <td>{entry.path}</td>
                                <td>{t(`import.outcome.${entry.outcome}`)}</td>
                                <td>{describeReason(entry.reason)}</td>
                              </tr>
                            ))}
                          </tbody>
                        </table>
                      </div>
                    </details>
                  )}
                </section>
              ) : (
                <p>{t('import.noRun')}</p>
              )}
            </div>

            <div {...panel('known')}>
              {sources.length > 0 ? (
                <>
                  <h2>{t('import.sources')}</h2>
                  <ul>
                    {sources.map((source) => {
                      const name = [sourceName(source.rootKey), source.folder]
                        .filter(Boolean)
                        .join(' / ');
                      return (
                        <li key={source.id}>
                          <strong>{name}</strong>
                          {t('import.lastRun', { date: formatDateTime(source.lastRunUtc) })}{' '}
                          <label className="check">
                            <input
                              type="checkbox"
                              checked={source.rescanEnabled}
                              aria-label={t('import.rescanAria', { name })}
                              onChange={(e) =>
                                void change(
                                  api('PUT', `/api/import/sources/${source.id}`, {
                                    enabled: e.target.checked,
                                  }),
                                )
                              }
                            />{' '}
                            {t('import.regularly')}
                          </label>{' '}
                          <button
                            type="button"
                            onClick={() =>
                              void start({
                                rootKey: source.rootKey,
                                folder: source.folder,
                                dryRun: false,
                                settings: source.settings,
                              })
                            }
                          >
                            {t('import.again')}
                          </button>{' '}
                          <button
                            type="button"
                            onClick={() =>
                              void change(api('DELETE', `/api/import/sources/${source.id}`))
                            }
                          >
                            {t('import.forget')}
                          </button>
                        </li>
                      );
                    })}
                  </ul>
                </>
              ) : (
                <p>{t('import.noSources')}</p>
              )}
            </div>
          </div>
        </div>
      )}
    </>
  );
}
