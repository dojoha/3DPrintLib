import { useTranslation } from 'react-i18next';
import { useCallback, useEffect, useState } from 'react';
import { api } from '../api';
import type { Stock } from '../filaments/types';
import JobCard from './JobCard';
import PrinterPanel from './PrinterPanel';
import type { JobList } from './types';

/** Asks once for the permission to show a message when a print ends. */
function NotificationSwitch() {
  const { t } = useTranslation();
  const [permission, setPermission] = useState(
    typeof Notification === 'undefined' ? 'unsupported' : Notification.permission,
  );
  if (permission === 'unsupported') return null;
  if (permission === 'granted') return <p>{t('printing.notifyOn')}</p>;
  if (permission === 'denied') return <p>{t('printing.notifyDenied')}</p>;
  return (
    <p>
      <button
        type="button"
        onClick={() => void Notification.requestPermission().then(setPermission)}
      >
        {t('printing.notifyEnable')}
      </button>
    </p>
  );
}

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
      {list?.printerConnected && <NotificationSwitch />}
      <PrinterPanel stock={stock?.filaments ?? []} onChanged={load} />
      {list?.jobs.length === 0 && <p>{t('printing.noPrints')}</p>}
      {list?.jobs.map((job) => (
        <JobCard key={job.id} job={job} stock={stock?.filaments ?? []} onChanged={load} />
      ))}
    </>
  );
}
