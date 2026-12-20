import { useTranslation } from 'react-i18next';
import { useCallback, useEffect, useState } from 'react';
import { api } from '../api';
import { type Filament, grams } from '../filaments/types';
import { formatNumber as number } from '../i18n/format';
import {
  formatError,
  jobTitle,
  loadAssignments,
  minutesText,
  type PrinterStatusResponse,
  saveAssignments,
  suggestSpool,
} from './printerStatus';

const interval = 4000;

/** Live view of the printer: progress, temperatures and the filament changer compared with the stock. */
export default function PrinterPanel({
  stock,
  onChanged,
}: {
  stock: Filament[];
  onChanged: () => void;
}) {
  const { t } = useTranslation();
  const [response, setResponse] = useState<PrinterStatusResponse | null>(null);
  const [assigned, setAssigned] = useState(loadAssignments);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');

  const load = useCallback(
    () =>
      api<PrinterStatusResponse>('GET', '/api/printer/status')
        .then(setResponse)
        .catch(() => setResponse(null)),
    [],
  );
  useEffect(() => {
    void load();
    const timer = setInterval(() => void load(), interval);
    return () => clearInterval(timer);
  }, [load]);

  const status = response?.status;
  if (!response?.configured || !response.connected || !status) return null;

  const spools = stock.flatMap((f) => f.spools.map((spool) => ({ filament: f, spool })));
  const label = (f: Filament, grams_: number) => `${f.material} ${f.colorName} (${grams(grams_)})`;
  const temperature = (value: number | null, target: number | null) =>
    value === null ? '–' : `${number(value)} °C${target ? ` / ${number(target)} °C` : ''}`;

  function choose(slot: number, spoolId: string) {
    const next = { ...assigned };
    if (spoolId) next[String(slot)] = spoolId;
    else delete next[String(slot)];
    setAssigned(next);
    saveAssignments(next);
  }

  async function adjust(spoolId: string, weight: number, percent: number) {
    setError('');
    setNotice('');
    const remaining = Math.round((weight * percent) / 100);
    try {
      await api('POST', `/api/filaments/spools/${spoolId}/correction`, {
        remainingGrams: remaining,
        reason: t('printing.panel.reason', { percent }),
      });
      setNotice(t('printing.panel.adjusted', { grams: grams(remaining) }));
      onChanged();
    } catch (e) {
      setError((e as Error).message);
    }
  }

  return (
    <section className="printer-panel" aria-label={t('printing.panel.title')}>
      <h2>{t('printing.panel.title')}</h2>
      <p>
        <strong>
          {t(`printing.panel.state.${status.gcodeState.toUpperCase()}`, status.gcodeState)}
        </strong>
        {status.jobName && ` · ${jobTitle(status.jobName)}`}
        {status.errorCode > 0 &&
          ` · ${t('printing.panel.error', { code: formatError(status.errorCode) })}`}
      </p>
      {status.gcodeState.toUpperCase() !== 'IDLE' && (
        <p>
          <progress aria-label={t('printing.panel.progress')} max={100} value={status.percent} />{' '}
          {status.percent} %
          {status.remainingMinutes !== null &&
            status.remainingMinutes > 0 &&
            ` · ${t('printing.panel.remaining', { time: minutesText(status.remainingMinutes) })}`}
          {status.layer !== null &&
            status.totalLayers !== null &&
            status.totalLayers > 0 &&
            ` · ${t('printing.panel.layer', { layer: status.layer, total: status.totalLayers })}`}
        </p>
      )}
      <dl className="values">
        <dt>{t('printing.panel.nozzle')}</dt>
        <dd>{temperature(status.nozzleTemperature, status.nozzleTarget)}</dd>
        <dt>{t('printing.panel.bed')}</dt>
        <dd>{temperature(status.bedTemperature, status.bedTarget)}</dd>
        {status.speedLevel !== null && (
          <>
            <dt>{t('printing.panel.speed')}</dt>
            <dd>
              {t(`printing.panel.speedLevel.${status.speedLevel}`, String(status.speedLevel))}
            </dd>
          </>
        )}
        {status.wifiSignal && (
          <>
            <dt>{t('printing.panel.wifi')}</dt>
            <dd>{status.wifiSignal}</dd>
          </>
        )}
      </dl>

      {status.trays.length > 0 && (
        <>
          <h3>{t('printing.panel.ams')}</h3>
          {error && (
            <p role="alert" className="error">
              {error}
            </p>
          )}
          {notice && <p role="status">{notice}</p>}
          <div className="table-scroll">
            <table>
              <thead>
                <tr>
                  <th scope="col">{t('printing.panel.slot')}</th>
                  <th scope="col">{t('printing.panel.fill')}</th>
                  <th scope="col">{t('printing.slotSpool')}</th>
                  <th scope="col">{t('printing.panel.compare')}</th>
                </tr>
              </thead>
              <tbody>
                {status.trays.map((tray) => {
                  const chosen = spools.find((s) => s.spool.id === assigned[String(tray.slot)]);
                  const pick = chosen ?? suggestSpool(tray, stock);
                  const known = tray.remainPercent !== null;
                  return (
                    <tr key={tray.slot} className={tray.active ? 'chosen' : undefined}>
                      <td>
                        <span
                          className="swatch small"
                          style={{ background: tray.colorHex || 'transparent' }}
                          aria-hidden="true"
                        />{' '}
                        {tray.slot}: {tray.material || t('printing.unknown')}
                        {tray.active && ` (${t('printing.panel.active')})`}
                      </td>
                      <td>{known ? `${tray.remainPercent} %` : t('printing.panel.unknownFill')}</td>
                      <td>
                        <select
                          aria-label={t('printing.panel.spoolFor', { slot: tray.slot })}
                          value={pick?.spool.id ?? ''}
                          onChange={(e) => choose(tray.slot, e.target.value)}
                        >
                          <option value="">{t('printing.noSpool')}</option>
                          {spools.map((s) => (
                            <option key={s.spool.id} value={s.spool.id}>
                              {label(s.filament, s.spool.remainingGrams)}
                            </option>
                          ))}
                        </select>
                      </td>
                      <td>
                        {pick && known ? (
                          <>
                            {t('printing.panel.printerSays', {
                              grams: grams((pick.spool.weightGrams * tray.remainPercent!) / 100),
                            })}{' '}
                            <button
                              type="button"
                              onClick={() =>
                                void adjust(
                                  pick.spool.id,
                                  pick.spool.weightGrams,
                                  tray.remainPercent!,
                                )
                              }
                            >
                              {t('printing.panel.adjust')}
                            </button>
                          </>
                        ) : (
                          '–'
                        )}
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
          <p>
            <small>{t('printing.panel.amsHint')}</small>
          </p>
        </>
      )}
    </section>
  );
}
