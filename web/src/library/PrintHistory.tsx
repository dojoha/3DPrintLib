import { useTranslation } from 'react-i18next';
import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { api } from '../api';
import { grams } from '../filaments/types';
import { formatDateTime } from '../i18n/format';
import { type Job } from '../printing/types';

const today = () => new Date().toISOString().slice(0, 10);

/** The prints of one model: those of the slicer helper and those entered by hand. */
export default function PrintHistory({ fileId }: { fileId: string }) {
  const { t } = useTranslation();
  const [jobs, setJobs] = useState<Job[] | null>(null);
  const [error, setError] = useState('');
  const [succeeded, setSucceeded] = useState(true);
  const [date, setDate] = useState(today);
  const [note, setNote] = useState('');

  const load = useCallback(() => {
    api<Job[]>('GET', `/api/files/${fileId}/prints`)
      .then(setJobs)
      .catch((e: Error) => setError(e.message));
  }, [fileId]);

  useEffect(load, [load]);

  async function log(event: FormEvent) {
    event.preventDefault();
    setError('');
    try {
      await api('POST', `/api/files/${fileId}/prints`, {
        succeeded,
        note,
        date: date || null,
      });
      setNote('');
      setDate(today());
      load();
    } catch (e) {
      setError((e as Error).message);
    }
  }

  async function remove(job: Job) {
    if (!window.confirm(t('file.confirmDeletePrint'))) return;
    setError('');
    try {
      await api('DELETE', `/api/print-jobs/${job.id}`);
      load();
    } catch (e) {
      setError((e as Error).message);
    }
  }

  const printed = (jobs ?? []).filter((j) => j.status === 'Printed');
  const failed = (jobs ?? []).filter((j) => j.status === 'Aborted').length;
  const last = printed
    .map((j) => j.finishedAtUtc ?? j.createdAtUtc)
    .sort()
    .at(-1);

  return (
    <section aria-labelledby="history" className="history">
      <h2 id="history">{t('file.history')}</h2>
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
      {jobs && (
        <p role="status">
          {printed.length > 0
            ? t('file.historySummary', {
                count: printed.length,
                date: new Date(`${last!.replace(/Z$/, '')}Z`).toLocaleDateString(),
              })
            : t('file.neverPrinted')}
          {failed > 0 && ` ${t('file.failedSummary', { count: failed })}`}
        </p>
      )}
      {jobs && jobs.length > 0 && (
        <ul className="history-list">
          {jobs.map((job) => (
            <li key={job.id}>
              <span>
                <strong>{t(`printing.status.${job.status}`)}</strong> ·{' '}
                {formatDateTime(job.finishedAtUtc ?? job.createdAtUtc)}
                {job.manual && ` · ${t('file.manualPrint')}`}
                {job.slots.some((s) => s.bookedGrams > 0) &&
                  ` · ${grams(job.slots.reduce((sum, s) => sum + s.bookedGrams, 0))}`}
              </span>
              {job.note && <span className="note">{job.note}</span>}
              <button type="button" onClick={() => void remove(job)}>
                {t('file.deletePrint')}
              </button>
            </li>
          ))}
        </ul>
      )}

      <form onSubmit={(e) => void log(e)} className="log-print">
        <h3>{t('file.logTitle')}</h3>
        <div className="toolbar">
          <label className="check">
            <input
              type="radio"
              name="result"
              checked={succeeded}
              onChange={() => setSucceeded(true)}
            />{' '}
            {t('file.logWorked')}
          </label>
          <label className="check">
            <input
              type="radio"
              name="result"
              checked={!succeeded}
              onChange={() => setSucceeded(false)}
            />{' '}
            {t('file.logFailed')}
          </label>
          <label>
            {t('file.logDate')}
            <input
              type="date"
              value={date}
              max={today()}
              onChange={(e) => setDate(e.target.value)}
            />
          </label>
        </div>
        <label>
          {t('file.logNote')}
          <input
            type="text"
            maxLength={500}
            value={note}
            onChange={(e) => setNote(e.target.value)}
          />
        </label>
        <button type="submit">{t('file.logSubmit')}</button>
      </form>
    </section>
  );
}
