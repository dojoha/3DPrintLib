import { useTranslation } from 'react-i18next';
import { type ReactNode, useEffect, useState } from 'react';
import { api } from '../api';
import { formatNumber as number } from '../i18n/format';
import { jobTitle, minutesText } from '../printing/printerStatus';
import { showPrinterEvent } from '../printing/notify';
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
    // The first answer only sets the mark: a print that ended earlier is no news.
    let seen: string | null | undefined;
    const poll = async () => {
      try {
        const activity = await api<Activity>('GET', '/api/activity');
        const latest = activity.printerEvent;
        if (seen !== undefined && latest && latest.atUtc !== seen) showPrinterEvent(latest);
        seen = latest?.atUtc ?? null;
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
  const printer = activity?.printer;
  if (!job && pending === 0 && !printer) return null;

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
      {printer && (
        <span>
          {t('activity.printer')}: {jobTitle(printer.jobName) || '…'} {printer.percent} %
          <progress aria-label={t('activity.printerProgress')} max={100} value={printer.percent} />
          {printer.remainingMinutes !== null &&
            printer.remainingMinutes > 0 &&
            t('activity.printerRemaining', { time: minutesText(printer.remainingMinutes) })}
        </span>
      )}
      {pending > 0 && <span>{t('activity.thumbnails', { count: pending })}</span>}
    </div>
  );
}
