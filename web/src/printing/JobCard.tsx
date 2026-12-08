import { useState } from 'react';
import { api } from '../api';
import { type Filament, grams } from '../filaments/types';
import { type Job, openLinks, statusNames } from './types';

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
      label: `${f.material} ${f.colorName}, Spule ${i + 1} (${grams(s.remainingGrams)})`,
    })),
  );
  const links = job.downloadPath ? openLinks(job.downloadPath) : null;

  return (
    <section className="job" aria-label={`Druckjob ${job.projectName}`}>
      <h3>{job.projectName}</h3>
      <p>
        <strong>{statusNames[job.status]}</strong>
        {job.status === 'Printing' && ` ${job.progressPercent} %`} ·{' '}
        {new Date(`${job.createdAtUtc.replace(/Z$/, '')}Z`).toLocaleString('de-DE')}
        {job.printTimeSeconds !== null &&
          ` · Druckzeit ${Math.floor(job.printTimeSeconds / 3600)} h ${Math.round((job.printTimeSeconds % 3600) / 60)} min`}
      </p>
      {job.warning && <p className="warning">{job.warning}</p>}
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
      {links && !booked && (
        <p className="toolbar">
          <a href={links.orca}>In OrcaSlicer öffnen</a>
          <a href={links.helper}>über den PrintLib-Helfer öffnen</a>
          <a href={job.downloadPath!}>herunterladen</a>
        </p>
      )}
      {job.slots.length > 0 && (
        <div className="table-scroll">
          <table>
            <thead>
              <tr>
                <th scope="col">Filament im Projekt</th>
                <th scope="col">Spule aus dem Bestand</th>
                <th scope="col">Geplant</th>
                <th scope="col">Gebucht</th>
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
                    {slot.slot}: {slot.material || 'unbekannt'}
                  </td>
                  <td>
                    <select
                      aria-label={`Spule für Filament ${slot.slot}`}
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
                      <option value="">keine</option>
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
              Verbrauchter Anteil in %{' '}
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
              Jetzt abbuchen
            </button>
          </>
        )}
        {booked && (
          <button
            type="button"
            onClick={() => void change(() => api('POST', `/api/print-jobs/${job.id}/revert`))}
          >
            Buchung zurücknehmen
          </button>
        )}
        <button
          type="button"
          onClick={() => {
            if (window.confirm('Den Druckjob löschen? Der Bestand bleibt, wie er ist.')) {
              void change(() => api('DELETE', `/api/print-jobs/${job.id}`));
            }
          }}
        >
          Job löschen
        </button>
      </div>
    </section>
  );
}
