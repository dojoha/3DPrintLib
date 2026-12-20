import { useTranslation } from 'react-i18next';
import { useState } from 'react';
import { api } from '../api';
import { type Filament, grams } from '../filaments/types';
import { formatDateTime } from '../i18n/format';
import { formatError, minutesText } from './printerStatus';
import { describeWarning, type Job, openLinks } from './types';

/** One print job: how to open it, where the filament comes from and what was booked. */
export default function JobCard({
  job,
  stock,
  onChanged,
}: {
  job: Job;
  stock: Filament[];
  onChanged: () => void;
}) {
  const [percent, setPercent] = useState(String(job.progressPercent || 100));
  const { t } = useTranslation();
  const [error, setError] = useState('');
  const booked = job.status === 'Printed' || job.status === 'Aborted';
  const planned = job.slots.some((s) => (s.plannedGrams ?? 0) > 0);

  async function change(action: () => Promise<unknown>) {
    setError('');
    try {
      await action();
    } catch (e) {
      setError((e as Error).message);
    }
    onChanged();
  }

  const spools = stock.flatMap((f) =>
    f.spools.map((s, i) => ({
      id: s.id,
      label: t('printing.spoolLabel', {
        material: f.material,
        color: f.colorName,
        number: i + 1,
        grams: grams(s.remainingGrams),
      }),
    })),
  );
  const links = job.downloadPath ? openLinks(job.downloadPath) : null;

  return (
    <section className="job" aria-label={t('printing.job', { name: job.projectName })}>
      <h3>{job.projectName}</h3>
      <p>
        <strong>{t(`printing.status.${job.status}`)}</strong>
        {job.status === 'Printing' && ` ${job.progressPercent} %`} ·{' '}
        {formatDateTime(job.createdAtUtc)}
        {job.manual && ` · ${t('printing.manual')}`}
        {job.printTimeSeconds !== null &&
          ` · ${t('printing.printTime', { hours: Math.floor(job.printTimeSeconds / 3600), minutes: Math.round((job.printTimeSeconds % 3600) / 60) })}`}
      </p>
      {job.startedAtUtc && job.finishedAtUtc && (
        <p>
          {t('printing.runtime', {
            time: minutesText(
              Math.max(
                1,
                Math.round(
                  (Date.parse(job.finishedAtUtc + 'Z') - Date.parse(job.startedAtUtc + 'Z')) /
                    60000,
                ),
              ),
            ),
          })}
          {job.printTimeSeconds !== null &&
            ` (${t('printing.runtimePlanned', { time: minutesText(Math.round(job.printTimeSeconds / 60)) })})`}
        </p>
      )}
      {(job.errorCode ?? 0) > 0 && (
        <p className="warning">{t('printing.errorCode', { code: formatError(job.errorCode!) })}</p>
      )}
      {job.note && <p>{job.note}</p>}
      {job.warning && <p className="warning">{describeWarning(job.warning)}</p>}
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
      {links && !booked && (
        <p className="toolbar">
          <a href={links.orca}>{t('printing.openInOrca')}</a>
          <a href={links.helper}>{t('printing.openHelper')}</a>
          <a href={job.downloadPath!}>{t('printing.download')}</a>
        </p>
      )}
      {job.slots.length > 0 && (
        <div className="table-scroll">
          <table>
            <thead>
              <tr>
                <th scope="col">{t('printing.slotFilament')}</th>
                <th scope="col">{t('printing.slotSpool')}</th>
                <th scope="col">{t('printing.planned')}</th>
                <th scope="col">{t('printing.booked')}</th>
              </tr>
            </thead>
            <tbody>
              {job.slots.map((slot) => (
                <tr key={slot.slot}>
                  <td>
                    <span
                      className="swatch small"
                      style={{ background: slot.colorHex }}
                      aria-hidden="true"
                    />{' '}
                    {slot.slot}: {slot.material || t('printing.unknown')}
                  </td>
                  <td>
                    <select
                      aria-label={t('printing.spoolFor', { slot: slot.slot })}
                      value={slot.spoolId ?? ''}
                      disabled={booked}
                      onChange={(e) =>
                        void change(() =>
                          api('PUT', `/api/print-jobs/${job.id}/slots/${slot.slot}`, {
                            spoolId: e.target.value || null,
                          }),
                        )
                      }
                    >
                      <option value="">{t('printing.noSpool')}</option>
                      {spools.map((s) => (
                        <option key={s.id} value={s.id}>
                          {s.label}
                        </option>
                      ))}
                    </select>
                  </td>
                  <td>{slot.plannedGrams === null ? '–' : grams(slot.plannedGrams)}</td>
                  <td>{slot.bookedGrams > 0 ? grams(slot.bookedGrams) : '–'}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      <div className="toolbar">
        {!booked && planned && (
          <>
            <label>
              {t('printing.share')}{' '}
              <input
                type="number"
                min={0}
                max={100}
                className="threshold"
                value={percent}
                onChange={(e) => setPercent(e.target.value)}
              />
            </label>
            <button
              type="button"
              onClick={() =>
                void change(() =>
                  api('POST', `/api/print-jobs/${job.id}/book`, { percent: Number(percent) }),
                )
              }
            >
              {t('printing.bookNow')}
            </button>
          </>
        )}
        {booked && !job.manual && (
          <button
            type="button"
            onClick={() => void change(() => api('POST', `/api/print-jobs/${job.id}/revert`))}
          >
            {t('printing.revert')}
          </button>
        )}
        <button
          type="button"
          onClick={() => {
            if (window.confirm(t('printing.confirmDelete'))) {
              void change(() => api('DELETE', `/api/print-jobs/${job.id}`));
            }
          }}
        >
          {t('printing.delete')}
        </button>
      </div>
    </section>
  );
}
