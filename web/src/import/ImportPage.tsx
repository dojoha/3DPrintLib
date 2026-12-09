import { useCallback, useEffect, useState } from 'react';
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
  notice: string | null;
  failed: number;
  currentPath: string | null;
  error: string | null;
  entries: { path: string; outcome: Outcome; reason: string | null }[];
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

const stateNames: Record<JobState, string> = {
  Queued: 'wartet',
  Running: 'läuft',
  Completed: 'abgeschlossen',
  Cancelled: 'abgebrochen',
  Failed: 'fehlgeschlagen',
};

const outcomeNames: Record<Outcome, string> = {
  Imported: 'neu',
  Duplicate: 'Duplikat',
  Skipped: 'übersprungen',
  Failed: 'Fehler',
  Removed: 'entfernt',
};

const isActive = (job: Job) => job.state === 'Queued' || job.state === 'Running';

const list = (text: string) =>
  text
    .split(',')
    .map((part) => part.trim())
    .filter(Boolean);

export default function ImportPage() {
  const [roots, setRoots] = useState<{ key: string }[] | null>(null);
  const [categories, setCategories] = useState<Category[]>([]);
  const [root, setRoot] = useState('');
  const [folder, setFolder] = useState('');
  const [subfolders, setSubfolders] = useState<string[]>([]);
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
        if (latest) return api<Job>('GET', `/api/import/jobs/${latest.id}`).then(setJob);
      })
      .catch(fail);
    void loadSources();
  }, [loadSources]);

  useEffect(() => {
    if (!root) return;
    let active = true;
    api<string[]>(
      'GET',
      `/api/import/roots/${encodeURIComponent(root)}/folders?path=${encodeURIComponent(folder)}`,
    )
      .then((names) => active && setSubfolders(names))
      .catch(fail);
    return () => {
      active = false;
    };
  }, [root, folder]);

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
      <input type="checkbox" checked={value} onChange={(e) => set(e.target.checked)} /> {label}
    </label>
  );

  const segments = folder ? folder.split('/') : [];

  return (
    <>
      <h1>Verzeichnis-Import</h1>
      <p>
        Dateien werden an ihrem Platz referenziert. Es wird nichts kopiert, verschoben oder
        geändert.
      </p>
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}

      {roots?.length === 0 && (
        <p>
          Für dein Konto ist noch keine Import-Wurzel freigegeben. Ein Admin kann das unter
          „Benutzer“ tun.
        </p>
      )}

      {root && (
        <form
          onSubmit={(e) => {
            e.preventDefault();
            void run(true);
          }}
        >
          <label>
            Import-Wurzel
            <select
              value={root}
              onChange={(e) => {
                setRoot(e.target.value);
                setFolder('');
              }}
            >
              {roots?.map((r) => (
                <option key={r.key}>{r.key}</option>
              ))}
            </select>
          </label>

          <p>
            Verzeichnis: <strong>{[root, ...segments].join(' / ')}</strong>{' '}
            {folder && (
              <button type="button" onClick={() => setFolder(segments.slice(0, -1).join('/'))}>
                Eine Ebene höher
              </button>
            )}
          </p>
          <label>
            Unterordner öffnen
            <select
              value=""
              disabled={subfolders.length === 0}
              onChange={(e) => setFolder([...segments, e.target.value].join('/'))}
            >
              <option value="">{subfolders.length ? 'wählen …' : 'keine Unterordner'}</option>
              {subfolders.map((name) => (
                <option key={name}>{name}</option>
              ))}
            </select>
          </label>

          <details>
            <summary>Optionen</summary>
            <label>
              Rekursionstiefe (leer = unbegrenzt)
              <input
                type="number"
                min={0}
                max={100}
                value={depth}
                onChange={(e) => setDepth(e.target.value)}
              />
            </label>
            <label>
              Ausschlussmuster (durch Komma getrennt, * und ? erlaubt)
              <input value={patterns} onChange={(e) => setPatterns(e.target.value)} />
            </label>
            {check('Versteckte Ordner und Dateien auslassen', excludeHidden, setExcludeHidden)}
            {check(
              'Symbolischen Links folgen (nur innerhalb der Wurzel)',
              followSymlinks,
              setFollowSymlinks,
            )}
            <label>
              Kategorie für alle
              <select value={categoryId} onChange={(e) => setCategoryId(e.target.value)}>
                <option value="">keine</option>
                {categories.map((c) => (
                  <option key={c.id} value={c.id}>
                    {c.name}
                  </option>
                ))}
              </select>
            </label>
            <label>
              Tags für alle (durch Komma getrennt)
              <input value={tags} onChange={(e) => setTags(e.target.value)} />
            </label>
            <label>
              Duplikate
              <select
                value={duplicates}
                onChange={(e) => setDuplicates(e.target.value as 'Skip' | 'Mark')}
              >
                <option value="Skip">überspringen</option>
                <option value="Mark">importieren und mit Tag „Duplikat“ markieren</option>
              </select>
            </label>
            {check('Verzeichnis regelmäßig erneut durchsuchen', rescan, setRescan)}
          </details>

          <div className="toolbar">
            <button type="submit" disabled={job !== null && isActive(job)}>
              Vorschau
            </button>
            <button
              type="button"
              disabled={job !== null && isActive(job)}
              onClick={() => void run(false)}
            >
              Importieren
            </button>
          </div>
        </form>
      )}

      {job && (
        <section aria-labelledby="job-title">
          <h2 id="job-title">
            {job.dryRun ? 'Vorschau' : 'Import'}: {[job.rootKey, job.folder].join(' / ')}
          </h2>
          <p role="status">
            Status: {stateNames[job.state]}. {job.found} gefunden, {job.imported}{' '}
            {job.dryRun ? 'würden importiert' : 'importiert'}, {job.duplicates} Duplikate,{' '}
            {job.skipped} übersprungen, {job.failed} Fehler, {job.removed}{' '}
            {job.dryRun ? 'würden entfernt' : 'entfernt'} (Datei nicht mehr vorhanden).
          </p>
          {job.error && (
            <p role="alert" className="error">
              {job.error}
            </p>
          )}
          {job.notice && <p role="status">{job.notice}</p>}
          {isActive(job) && (
            <>
              <progress
                aria-label="Fortschritt"
                max={Math.max(job.found, 1)}
                value={job.imported + job.duplicates + job.skipped + job.failed}
              />
              <p>{job.currentPath}</p>
              <button
                type="button"
                onClick={() => void api('DELETE', `/api/import/jobs/${job.id}`).catch(fail)}
              >
                Abbrechen
              </button>
            </>
          )}
          {!job.dryRun && job.imported > 0 && !isActive(job) && (
            <p>
              <Link to={`/?root=${encodeURIComponent(job.rootKey)}`}>Zur Bibliothek</Link>
            </p>
          )}
          {job.entries?.length > 0 && (
            <details open={job.failed > 0}>
              <summary>Dateien ({job.entries.length})</summary>
              {/* Scrolls in its own frame, so that the page does not grow with every file. */}
              {/* eslint-disable-next-line jsx-a11y/no-noninteractive-tabindex -- scrollable by keyboard */}
              <div className="file-frame" role="region" aria-label="Dateiliste" tabIndex={0}>
                <table>
                  <thead>
                    <tr>
                      <th scope="col">Pfad</th>
                      <th scope="col">Ergebnis</th>
                      <th scope="col">Grund</th>
                    </tr>
                  </thead>
                  <tbody>
                    {job.entries.map((entry) => (
                      <tr key={entry.path}>
                        <td>{entry.path}</td>
                        <td>{outcomeNames[entry.outcome]}</td>
                        <td>{entry.reason}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </details>
          )}
        </section>
      )}

      {sources.length > 0 && (
        <>
          <h2>Importierte Verzeichnisse</h2>
          <ul>
            {sources.map((source) => {
              const name = [source.rootKey, source.folder].filter(Boolean).join(' / ');
              return (
                <li key={source.id}>
                  <strong>{name}</strong>, zuletzt{' '}
                  {new Date(`${source.lastRunUtc.replace(/Z$/, '')}Z`).toLocaleString('de-DE')}{' '}
                  <label className="check">
                    <input
                      type="checkbox"
                      checked={source.rescanEnabled}
                      aria-label={`${name} regelmäßig erneut durchsuchen`}
                      onChange={(e) =>
                        void change(
                          api('PUT', `/api/import/sources/${source.id}`, {
                            enabled: e.target.checked,
                          }),
                        )
                      }
                    />{' '}
                    regelmäßig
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
                    Jetzt erneut
                  </button>{' '}
                  <button
                    type="button"
                    onClick={() => void change(api('DELETE', `/api/import/sources/${source.id}`))}
                  >
                    Vergessen
                  </button>
                </li>
              );
            })}
          </ul>
        </>
      )}
    </>
  );
}
