import { useTranslation } from 'react-i18next';
import { useCallback, useEffect, useState } from 'react';
import { api } from '../api';
import type { Stock } from '../filaments/types';
import { formatDateTime } from '../i18n/format';
import PrintForm, { type PrintValues, emptyValues } from './PrintForm';
import { type PrintEntry, duration, gramsText, money, toRequest } from './printTypes';
import type { LibraryFile } from './types';

/** The prints of one model with their consumption; entered by hand or reported by the printer. */
export default function PrintHistory({ fileId }: { fileId: string }) {
  const { t } = useTranslation();
  const [jobs, setJobs] = useState<PrintEntry[] | null>(null);
  const [stock, setStock] = useState<Stock | null>(null);
  const [gcode, setGcode] = useState<{ id: string; path: string }[]>([]);
  const [editing, setEditing] = useState<string | null>(null);
  const [error, setError] = useState('');

  const load = useCallback(() => {
    api<PrintEntry[]>('GET', `/api/files/${fileId}/prints`)
      .then(setJobs)
      .catch((e: Error) => setError(e.message));
  }, [fileId]);

  useEffect(load, [load]);
  useEffect(() => {
    api<Stock>('GET', '/api/filaments')
      .then(setStock)
      .catch(() => setStock({ lowStockGrams: 0, filaments: [] }));
    api<LibraryFile[]>('GET', `/api/files/${fileId}/related`)
      .then((files) =>
        setGcode(
          files.filter((f) => f.format === 'Gcode').map((f) => ({ id: f.id, path: f.path })),
        ),
      )
      .catch(() => setGcode([]));
  }, [fileId]);

  async function log(values: PrintValues) {
    setError('');
    await api('POST', `/api/files/${fileId}/prints`, {
      succeeded: values.succeeded,
      note: values.note,
      date: values.date || null,
      copies: values.copies,
      wastePercent: values.wastePercent,
      lines: values.lines.map(toRequest),
    });
    load();
    // The stock changed with the booking.
    setStock(await api<Stock>('GET', '/api/filaments'));
  }

  async function change(job: PrintEntry, values: PrintValues) {
    await api('PUT', `/api/prints/${job.id}`, {
      succeeded: values.succeeded,
      note: values.note,
      copies: values.copies,
      wastePercent: values.wastePercent,
      lines: values.lines.map(toRequest),
    });
    setEditing(null);
    load();
    setStock(await api<Stock>('GET', '/api/filaments'));
  }

  async function remove(job: PrintEntry) {
    if (!window.confirm(t('file.confirmDeletePrint'))) return;
    setError('');
    try {
      await api('DELETE', `/api/prints/${job.id}`);
      load();
      setStock(await api<Stock>('GET', '/api/filaments'));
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
  const filaments = stock?.filaments ?? [];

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
                <strong>{t(`file.printStatus.${job.status}`)}</strong> ·{' '}
                {formatDateTime(job.finishedAtUtc ?? job.createdAtUtc)}
                {job.source === 'Printer' && ` · ${t('usage.fromPrinter')}`}
                {job.printTimeSeconds ? ` · ${duration(job.printTimeSeconds)}` : ''}
              </span>
              {job.lines.length > 0 && (
                <span className="note">
                  {job.copies > 1 && `${job.copies} × · `}
                  {gramsText(job.totalGrams)}
                  {job.totalCost !== null && ` · ${money(job.totalCost)}`}
                  {' · '}
                  {job.lines
                    .map(
                      (l) =>
                        `${l.material || t('usage.slot', { slot: l.slot })} ${gramsText(l.totalGrams)}`,
                    )
                    .join(', ')}
                </span>
              )}
              {job.lines.some((l) => !l.spoolId && l.perCopyGrams > 0) && (
                <span className="note">{t('usage.unbooked')}</span>
              )}
              {job.note && <span className="note">{job.note}</span>}
              {editing === job.id ? (
                <PrintForm
                  initial={{
                    succeeded: job.status === 'Printed',
                    date: '',
                    note: job.note,
                    copies: job.copies,
                    wastePercent: job.wastePercent,
                    lines: job.lines.map(toRequest),
                  }}
                  withDate={false}
                  submitLabel={t('common.save')}
                  stock={filaments}
                  gcodeFiles={gcode}
                  onSubmit={(values) => change(job, values)}
                  onCancel={() => setEditing(null)}
                />
              ) : (
                <>
                  <button type="button" onClick={() => setEditing(job.id)}>
                    {t('usage.edit')}
                  </button>
                  <button type="button" onClick={() => void remove(job)}>
                    {t('file.deletePrint')}
                  </button>
                </>
              )}
            </li>
          ))}
        </ul>
      )}

      <h3>{t('file.logTitle')}</h3>
      <PrintForm
        key={jobs?.length ?? 0}
        initial={emptyValues()}
        withDate
        submitLabel={t('file.logSubmit')}
        stock={filaments}
        gcodeFiles={gcode}
        onSubmit={log}
      />
    </section>
  );
}
