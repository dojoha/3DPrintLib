import type { TFunction } from 'i18next';
import { useTranslation } from 'react-i18next';
import { type ReactNode, useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { api } from '../api';
import { describeReason } from '../i18n/problem';
import { formatNumber } from '../i18n/format';
import {
  type ArchiveProgress,
  type Entry,
  type Problem,
  UploadContext,
  type UploadState,
  archiveActive,
  useUpload,
} from './context';
import { send } from './send';

/**
 * Uploads in the background, so that the dialog can close and the user goes on working.
 * Files are sent one after the other; a second start adds to the running queue.
 */
export default function UploadProvider({ children }: { children: ReactNode }) {
  const [state, setState] = useState<UploadState | null>(null);
  const queue = useRef<Entry[]>([]);
  const running = useRef(false);
  const limit = useRef<number | undefined>(undefined);

  const work = useCallback(async () => {
    if (running.current) return;
    running.current = true;
    for (let entry = queue.current.shift(); entry; entry = queue.current.shift()) {
      const outcome = await send(entry, false, limit.current);
      setState((current) =>
        current
          ? {
              ...current,
              done: current.done + 1,
              saved: current.saved + (outcome.kind === 'saved' ? 1 : 0),
              archives:
                outcome.kind === 'archive' ? [...current.archives, outcome.job] : current.archives,
              problems:
                outcome.kind === 'saved' || outcome.kind === 'archive'
                  ? current.problems
                  : [...current.problems, { entry, kind: outcome.kind, message: outcome.message }],
            }
          : current,
      );
    }
    running.current = false;
    setState((current) => (current ? { ...current, running: false } : current));
  }, []);

  const start = useCallback(
    (entries: Entry[], maximumMegabytes: number | undefined) => {
      if (entries.length === 0) return;
      limit.current = maximumMegabytes;
      queue.current.push(...entries);
      setState((current) => ({
        total: (current?.running ? current.total : 0) + entries.length,
        done: current?.running ? current.done : 0,
        saved: current?.running ? current.saved : 0,
        running: true,
        problems: current?.running ? current.problems : [],
        archives: current?.archives ?? [],
      }));
      void work();
    },
    [work],
  );

  const keep = useCallback((problem: Problem) => {
    setState((current) =>
      current ? { ...current, problems: current.problems.filter((p) => p !== problem) } : current,
    );
    void send(problem.entry, true, limit.current).then((outcome) =>
      setState((current) =>
        current
          ? {
              ...current,
              saved: current.saved + (outcome.kind === 'saved' ? 1 : 0),
              problems:
                outcome.kind === 'saved' || outcome.kind === 'archive'
                  ? current.problems
                  : [
                      ...current.problems,
                      { ...problem, kind: outcome.kind, message: outcome.message },
                    ],
            }
          : current,
      ),
    );
  }, []);

  // The server unpacks archives after they were received; ask until they are finished.
  const latest = useRef(state);
  useEffect(() => {
    latest.current = state;
  }, [state]);
  const waiting = state?.archives.some(archiveActive) ?? false;
  useEffect(() => {
    if (!waiting) return;
    const timer = setInterval(() => {
      const active = latest.current?.archives.filter(archiveActive) ?? [];
      void Promise.all(
        active.map((a) =>
          api<ArchiveProgress>('GET', `/api/archives/jobs/${a.id}`).catch(() => null),
        ),
      ).then((fresh) =>
        setState((current) =>
          current
            ? {
                ...current,
                archives: current.archives.map((a) => fresh.find((f) => f?.id === a.id) ?? a),
              }
            : current,
        ),
      );
    }, 1000);
    return () => clearInterval(timer);
  }, [waiting]);

  const dismiss = useCallback(
    () =>
      setState((current) =>
        current?.running || current?.archives.some(archiveActive) ? current : null,
      ),
    [],
  );
  const value = useMemo(() => ({ state, start, keep, dismiss }), [state, start, keep, dismiss]);
  return <UploadContext.Provider value={value}>{children}</UploadContext.Provider>;
}

const number = formatNumber;

/** Archives list the files that were not taken over, once they are finished. */
const hasDetails = (archive: ArchiveProgress) =>
  !archiveActive(archive) && archive.entries.some((e) => e.outcome !== 'Imported');

function describeArchive(archive: ArchiveProgress, t: TFunction) {
  const name = archive.name;
  if (archive.state === 'Failed') {
    return t('upload.archiveFailed', { name, reason: describeReason(archive.error) });
  }
  if (archive.state === 'Queued' || archive.target === 'Unknown') {
    return t('upload.archiveQueued', { name });
  }
  const done = archive.imported + archive.duplicates + archive.skipped + archive.failed;
  if (archive.state === 'Running') {
    return t('upload.archiveRunning', {
      name,
      done: number(done),
      found: number(archive.found),
    });
  }
  return (
    t(archive.target === 'Project' ? 'upload.archiveProject' : 'upload.archiveFolder', {
      name,
      target: archive.targetName,
      count: archive.imported,
    }) +
    (archive.duplicates > 0 ? t('upload.duplicates', { count: archive.duplicates }) : '') +
    (archive.failed > 0 ? t('upload.errors', { count: archive.failed }) : '')
  );
}

const name = ({ entry }: Problem) => [entry.folder, entry.file.name].filter(Boolean).join('/');

/** The progress below the navigation, like the one of the import. */
export function UploadBar() {
  const { t } = useTranslation();
  const { state, keep, dismiss } = useUpload();
  const [open, setOpen] = useState(false);
  if (!state) return null;

  const unpacking = state.archives.some(archiveActive);
  const duplicates = state.problems.filter((p) => p.kind === 'duplicate').length;
  const failed = state.problems.length - duplicates;
  return (
    <div className="activity upload-status" role="status">
      <span>
        {t('upload.title')}:{' '}
        {state.running ? (
          <>
            {number(state.done)} von {number(state.total)} (
            {Math.floor((state.done / state.total) * 100)} %)
            <progress aria-label={t('upload.progressAria')} max={state.total} value={state.done} />
          </>
        ) : (
          t('upload.finished', { count: state.saved })
        )}
        {duplicates > 0 && t('upload.duplicates', { count: duplicates })}
        {failed > 0 && t('upload.errors', { count: failed })}
      </span>
      {(state.problems.length > 0 || state.archives.some(hasDetails)) && (
        <button type="button" aria-expanded={open} onClick={() => setOpen(!open)}>
          {t('upload.details')}
        </button>
      )}
      {state.archives.length > 0 && (
        <ul className="archive-status">
          {state.archives.map((archive) => (
            <li key={archive.id}>{describeArchive(archive, t)}</li>
          ))}
        </ul>
      )}
      {!state.running && !unpacking && (
        <button type="button" onClick={dismiss}>
          {t('upload.close')}
        </button>
      )}
      {open && (state.problems.length > 0 || state.archives.some(hasDetails)) && (
        <div className="file-frame upload-problems">
          <ul>
            {state.problems.map((problem) => (
              <li key={`${name(problem)}-${problem.message}`}>
                {name(problem)}: {problem.message}{' '}
                {problem.kind === 'duplicate' && (
                  <button type="button" onClick={() => keep(problem)}>
                    {t('upload.keepAnyway')}
                  </button>
                )}
              </li>
            ))}
          </ul>
          {state.archives.filter(hasDetails).map((archive) => (
            <div key={archive.id}>
              <strong>{archive.name}</strong>
              <ul>
                {archive.entries
                  .filter((e) => e.outcome !== 'Imported')
                  .map((entry) => (
                    <li key={`${entry.path}-${entry.outcome}`}>
                      {entry.path}: {describeReason(entry.reason)}
                    </li>
                  ))}
              </ul>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}
