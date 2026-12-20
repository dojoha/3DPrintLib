import { useTranslation } from 'react-i18next';
import { type ReactNode, useEffect, useState } from 'react';
import { api } from '../api';
import { formatNumber as number } from '../i18n/format';
import { type Activity, ActivityContext, type ActivityState } from './context';

const interval = 4000;

const done = (job: NonNullable<Activity['import']>) =>
  job.imported + job.duplicates + job.skipped + job.failed;

/** Whether something happened that changes what the library shows. */
function changed(before: Activity | null, now: Activity) {
  if (!before) return false;
  return (
    before.pendingThumbnails !== now.pendingThumbnails ||
    (before.import?.imported ?? -1) !== (now.import?.imported ?? -1)
  );
}

/** Asks the server regularly what runs in the background. */
export default function ActivityProvider({ children }: { children: ReactNode }) {
  const [state, setState] = useState<ActivityState>({ activity: null, changes: 0 });

  useEffect(() => {
    let active = true;
    let timer: ReturnType<typeof setTimeout>;
    const poll = async () => {
      try {
        const activity = await api<Activity>('GET', '/api/activity');
        if (active) {
          setState((current) => ({
            activity,
            changes: current.changes + (changed(current.activity, activity) ? 1 : 0),
          }));
        }
      } catch {
        // Only the status display; the next round tries again.
      }
      if (active) timer = setTimeout(() => void poll(), interval);
    };
    void poll();
    return () => {
      active = false;
      clearTimeout(timer);
    };
  }, []);

  return <ActivityContext.Provider value={state}>{children}</ActivityContext.Provider>;
}

/** The progress of the background work in the overlay; nothing while there is no work. */
export function ActivityBar({ activity }: { activity: Activity | null }) {
  const { t } = useTranslation();
  const job = activity?.import;
  const [asked, setAsked] = useState<string | null>(null);
  const pending = activity?.pendingThumbnails ?? 0;
  if (!job && pending === 0) return null;

  return (
    <div className="activity" role="status">
      {job && (
        <span>
          {job.dryRun ? t('activity.preview') : t('activity.import')}:{' '}
          {job.state === 'Queued' ? (
            t('activity.waiting')
          ) : job.found === 0 ? (
            t('activity.scanning')
          ) : (
            <>
              {t('activity.progress', {
                done: number(done(job)),
                total: number(job.found),
                percent: Math.floor((done(job) / job.found) * 100),
              })}
              <progress
                aria-label={t('activity.importProgress')}
                max={job.found}
                value={done(job)}
              />
              {job.failed > 0 && t('activity.failures', { count: job.failed })}
            </>
          )}{' '}
          {job.cancelRequested || asked === job.id ? (
            t('activity.stopping')
          ) : (
            <button
              type="button"
              onClick={() => {
                setAsked(job.id);
                void api('DELETE', `/api/import/jobs/${job.id}`).catch(() => setAsked(null));
              }}
            >
              {t('common.cancel')}
            </button>
          )}
        </span>
      )}
      {pending > 0 && <span>{t('activity.thumbnails', { count: pending })}</span>}
    </div>
  );
}
