import { useTranslation } from 'react-i18next';
import { useCallback, useEffect, useState } from 'react';
import { api } from '../api';
import type { Stock } from '../filaments/types';
import JobCard from './JobCard';
import type { JobList } from './types';

export default function PrintsPage() {
  const { t } = useTranslation();
  const [list, setList] = useState<JobList | null>(null);
  const [stock, setStock] = useState<Stock | null>(null);
  const [error, setError] = useState('');

  const load = useCallback(
    () =>
      Promise.all([api<JobList>('GET', '/api/print-jobs'), api<Stock>('GET', '/api/filaments')])
        .then(([jobs, filaments]) => {
          setList(jobs);
          setStock(filaments);
          setError('');
        })
        .catch((e: Error) => setError(e.message)),
    [],
  );

  // The printer and the slicer change jobs without this page knowing.
  useEffect(() => {
    void load();
    const timer = setInterval(() => void load(), 10_000);
    return () => clearInterval(timer);
  }, [load]);

  return (
    <>
      <h1>{t('printing.title')}</h1>
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
      {list && (
        <p role="status">
          {t('printing.printer')}{' '}
          {!list.printerConfigured
            ? t('printing.printerNone')
            : list.printerConnected
              ? t('printing.printerConnected')
              : t('printing.printerUnreachable')}
        </p>
      )}
      {list?.jobs.length === 0 && <p>{t('printing.noPrints')}</p>}
      {list?.jobs.map((job) => (
        <JobCard key={job.id} job={job} stock={stock?.filaments ?? []} onChanged={load} />
      ))}
    </>
  );
}
