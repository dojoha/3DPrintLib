import { useTranslation } from 'react-i18next';
import { type ReactNode, useCallback, useMemo, useRef, useState } from 'react';
import { formatNumber } from '../i18n/format';
import { type Entry, type Problem, UploadContext, type UploadState, useUpload } from './context';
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
              problems:
                outcome.kind === 'saved'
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
                outcome.kind === 'saved'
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

  const dismiss = useCallback(() => setState((current) => (current?.running ? current : null)), []);
  const value = useMemo(() => ({ state, start, keep, dismiss }), [state, start, keep, dismiss]);
  return <UploadContext.Provider value={value}>{children}</UploadContext.Provider>;
}

const number = formatNumber;

const name = ({ entry }: Problem) => [entry.folder, entry.file.name].filter(Boolean).join('/');

/** The progress below the navigation, like the one of the import. */
export function UploadBar() {
  const { t } = useTranslation();
  const { state, keep, dismiss } = useUpload();
  const [open, setOpen] = useState(false);
  if (!state) return null;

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
      {state.problems.length > 0 && (
        <button type="button" aria-expanded={open} onClick={() => setOpen(!open)}>
          {t('upload.details')}
        </button>
      )}
      {!state.running && (
        <button type="button" onClick={dismiss}>
          {t('upload.close')}
        </button>
      )}
      {open && state.problems.length > 0 && (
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
        </div>
      )}
    </div>
  );
}
