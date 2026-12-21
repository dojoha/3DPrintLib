import { useTranslation } from 'react-i18next';
import { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router';
import { api } from '../api';
import { formatNumber } from '../i18n/format';
import { formatDateTime } from '../i18n/format';
import { type PrintEntry, gramsText, money } from '../library/printTypes';
import type { LibraryFile } from '../library/types';

interface Report {
  total: { grams: number; cost: number; prints: number };
  files: { fileId: string | null; name: string; grams: number; cost: number; prints: number }[];
  spools: {
    spoolId: string | null;
    material: string;
    colorHex: string;
    grams: number;
    cost: number;
  }[];
  months: { month: string; grams: number; cost: number; prints: number }[];
}

const isoDay = (date: Date) => date.toISOString().slice(0, 10);

/** Consumption and cost per model, spool and month; prints of the printer that belong to no model yet. */
export default function UsagePage() {
  const { t } = useTranslation();
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const [report, setReport] = useState<Report | null>(null);
  const [unassigned, setUnassigned] = useState<PrintEntry[]>([]);
  const [printer, setPrinter] = useState<{ configured: boolean; connected: boolean } | null>(null);
  const [error, setError] = useState('');

  const load = useCallback(() => {
    const query = new URLSearchParams();
    if (from) query.set('from', from);
    if (to) query.set('to', to);
    api<Report>('GET', `/api/prints/usage?${query.toString()}`)
      .then(setReport)
      .catch((e: Error) => setError(e.message));
  }, [from, to]);

  useEffect(load, [load]);
  useEffect(() => {
    api<PrintEntry[]>('GET', '/api/prints/unassigned')
      .then(setUnassigned)
      .catch(() => setUnassigned([]));
    api<{ configured: boolean; connected: boolean }>('GET', '/api/prints/printer')
      .then(setPrinter)
      .catch(() => setPrinter(null));
  }, []);

  const period = (start: Date | null) => {
    setFrom(start ? isoDay(start) : '');
    setTo('');
  };
  const now = new Date();

  return (
    <>
      <h1>{t('usage.pageTitle')}</h1>
      {printer && (
        <p role="status">
          {printer.configured
            ? printer.connected
              ? t('usage.printerConnected')
              : t('usage.printerOffline')
            : t('usage.printerNone')}
        </p>
      )}
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}

      <div className="toolbar">
        <label>
          {t('usage.from')}
          <input type="date" value={from} onChange={(e) => setFrom(e.target.value)} />
        </label>
        <label>
          {t('usage.to')}
          <input type="date" value={to} onChange={(e) => setTo(e.target.value)} />
        </label>
        <button
          type="button"
          onClick={() => period(new Date(now.getFullYear(), now.getMonth(), 1))}
        >
          {t('usage.thisMonth')}
        </button>
        <button type="button" onClick={() => period(new Date(now.getFullYear(), 0, 2))}>
          {t('usage.thisYear')}
        </button>
        <button type="button" onClick={() => period(null)}>
          {t('usage.all')}
        </button>
      </div>

      {report && (
        <>
          <p role="status">
            {t('usage.total', {
              prints: report.total.prints,
              grams: gramsText(report.total.grams),
              cost: money(report.total.cost),
            })}
          </p>
          <h2>{t('usage.byModel')}</h2>
          <table>
            <thead>
              <tr>
                <th>{t('usage.model')}</th>
                <th>{t('usage.prints')}</th>
                <th>{t('usage.gramsColumn')}</th>
                <th>{t('usage.cost')}</th>
              </tr>
            </thead>
            <tbody>
              {report.files.map((f) => (
                <tr key={f.fileId ?? f.name}>
                  <td>{f.fileId ? <Link to={`/dateien/${f.fileId}`}>{f.name}</Link> : f.name}</td>
                  <td>{formatNumber(f.prints)}</td>
                  <td>{gramsText(f.grams)}</td>
                  <td>{money(f.cost)}</td>
                </tr>
              ))}
            </tbody>
          </table>
          <h2>{t('usage.bySpool')}</h2>
          <table>
            <thead>
              <tr>
                <th>{t('usage.filament')}</th>
                <th>{t('usage.gramsColumn')}</th>
                <th>{t('usage.cost')}</th>
              </tr>
            </thead>
            <tbody>
              {report.spools.map((s) => (
                <tr key={`${s.spoolId ?? ''}-${s.material}-${s.colorHex}`}>
                  <td>
                    {s.colorHex && (
                      <span
                        className="swatch small"
                        style={{ background: s.colorHex }}
                        aria-hidden
                      />
                    )}{' '}
                    {s.material || t('usage.unknown')}
                    {!s.spoolId && ` (${t('usage.noSpool')})`}
                  </td>
                  <td>{gramsText(s.grams)}</td>
                  <td>{money(s.cost)}</td>
                </tr>
              ))}
            </tbody>
          </table>
          <h2>{t('usage.byMonth')}</h2>
          <table>
            <thead>
              <tr>
                <th>{t('usage.month')}</th>
                <th>{t('usage.prints')}</th>
                <th>{t('usage.gramsColumn')}</th>
                <th>{t('usage.cost')}</th>
              </tr>
            </thead>
            <tbody>
              {report.months.map((m) => (
                <tr key={m.month}>
                  <td>{m.month}</td>
                  <td>{formatNumber(m.prints)}</td>
                  <td>{gramsText(m.grams)}</td>
                  <td>{money(m.cost)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </>
      )}

      {unassigned.length > 0 && (
        <>
          <h2>{t('usage.unassigned')}</h2>
          <p>{t('usage.unassignedHint')}</p>
          <ul className="history-list">
            {unassigned.map((job) => (
              <Unassigned
                key={job.id}
                job={job}
                onDone={() => {
                  setUnassigned((list) => list.filter((j) => j.id !== job.id));
                  load();
                }}
              />
            ))}
          </ul>
        </>
      )}
    </>
  );
}

function Unassigned({ job, onDone }: { job: PrintEntry; onDone: () => void }) {
  const { t } = useTranslation();
  const [search, setSearch] = useState(job.name);
  const [results, setResults] = useState<LibraryFile[]>([]);
  const [choice, setChoice] = useState('');
  const [error, setError] = useState('');

  async function find() {
    setError('');
    try {
      const list = await api<{ items: LibraryFile[] }>(
        'GET',
        `/api/files?search=${encodeURIComponent(search)}&pageSize=20`,
      );
      setResults(list.items.filter((f) => f.format !== 'Gcode'));
      setChoice('');
    } catch (e) {
      setError((e as Error).message);
    }
  }

  async function assign() {
    try {
      await api('PUT', `/api/prints/${job.id}/file`, { fileId: choice });
      onDone();
    } catch (e) {
      setError((e as Error).message);
    }
  }

  return (
    <li>
      <span>
        <strong>{job.name}</strong> · {formatDateTime(job.finishedAtUtc ?? job.createdAtUtc)} ·{' '}
        {gramsText(job.totalGrams)}
      </span>
      <label>
        {t('usage.findModel')}
        <input type="search" value={search} onChange={(e) => setSearch(e.target.value)} />
      </label>
      <button type="button" onClick={() => void find()}>
        {t('common.search')}
      </button>
      {results.length > 0 && (
        <>
          <select
            aria-label={t('usage.chooseModel')}
            value={choice}
            onChange={(e) => setChoice(e.target.value)}
          >
            <option value="">{t('usage.chooseModel')}</option>
            {results.map((f) => (
              <option key={f.id} value={f.id}>
                {f.name} ({f.path})
              </option>
            ))}
          </select>
          <button type="button" disabled={!choice} onClick={() => void assign()}>
            {t('usage.assign')}
          </button>
        </>
      )}
      {error && <span role="alert">{error}</span>}
    </li>
  );
}
