import { useTranslation } from 'react-i18next';
import { type ReactNode, useState } from 'react';
import { Link } from 'react-router';
import { api } from '../api';
import type { Stock } from '../filaments/types';
import JobCard from './JobCard';
import { type Job, type JobList, openLinks } from './types';

/** Creates the print job, starts the slicer and shows the assignment of the spools. */
export default function OpenInOrca({
  fileId,
  orca = true,
  leading,
  trailing,
}: {
  fileId: string;
  /** Show the OrcaSlicer button (3MF projects only). */
  orca?: boolean;
  /** Buttons before the OrcaSlicer button. */
  leading?: ReactNode;
  /** Buttons aligned to the right of the same row. */
  trailing?: ReactNode;
}) {
  const { t } = useTranslation();
  const [job, setJob] = useState<Job | null>(null);
  const [stock, setStock] = useState<Stock | null>(null);
  const [error, setError] = useState('');

  async function open() {
    setError('');
    try {
      const created = await api<Job>('POST', `/api/files/${fileId}/print-jobs`);
      setStock(await api<Stock>('GET', '/api/filaments'));
      setJob(created);
      window.location.assign(openLinks(created.downloadPath!).orca);
    } catch (e) {
      setError((e as Error).message);
    }
  }

  async function reload() {
    const [list, filaments] = await Promise.all([
      api<JobList>('GET', '/api/print-jobs'),
      api<Stock>('GET', '/api/filaments'),
    ]);
    setStock(filaments);
    setJob(list.jobs.find((j) => j.id === job?.id) ?? null);
  }

  return (
    <>
      <div className="toolbar">
        {leading}
        {orca && (
          <>
            <button type="button" onClick={() => void open()}>
              {t('printing.openInOrca')}
            </button>
            <Link to="/drucke">{t('printing.allPrints')}</Link>
          </>
        )}
        {trailing && <div className="toolbar-end">{trailing}</div>}
      </div>
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
      {job && <JobCard job={job} stock={stock?.filaments ?? []} onChanged={() => void reload()} />}
    </>
  );
}
