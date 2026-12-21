import { useTranslation } from 'react-i18next';
import { useId, useState, type FormEvent } from 'react';
import { api } from '../api';
import type { Filament } from '../filaments/types';
import { type UsageLine } from './printTypes';
import UsageEditor from './UsageEditor';

export interface PrintValues {
  succeeded: boolean;
  date: string;
  note: string;
  copies: number;
  wastePercent: number;
  lines: UsageLine[];
}

interface GcodeUsage {
  lines: UsageLine[];
  printSeconds: number | null;
  layers: number | null;
  hasFooter: boolean;
}

const today = () => new Date().toISOString().slice(0, 10);

export const emptyValues = (): PrintValues => ({
  succeeded: true,
  date: today(),
  note: '',
  copies: 1,
  wastePercent: 0,
  lines: [],
});

/** Form for a print: result, date, pieces, waste and the filaments; for a new entry and for changing one. */
export default function PrintForm({
  initial,
  withDate,
  submitLabel,
  stock,
  gcodeFiles,
  onSubmit,
  onCancel,
}: {
  initial: PrintValues;
  withDate: boolean;
  submitLabel: string;
  stock: Filament[];
  /** G-code files next to the model; their consumption can be taken over. */
  gcodeFiles: { id: string; path: string }[];
  onSubmit: (values: PrintValues) => Promise<void>;
  onCancel?: () => void;
}) {
  const { t } = useTranslation();
  const group = useId();
  const [values, setValues] = useState(initial);
  const [source, setSource] = useState('');
  const [message, setMessage] = useState('');
  const set = (patch: Partial<PrintValues>) => setValues((v) => ({ ...v, ...patch }));

  async function load() {
    setMessage('');
    try {
      const usage = await api<GcodeUsage>('GET', `/api/files/${source}/gcode-usage`);
      set({ lines: usage.lines });
      setMessage(usage.hasFooter ? '' : t('usage.noFooter'));
    } catch (e) {
      setMessage((e as Error).message);
    }
  }

  async function submit(event: FormEvent) {
    event.preventDefault();
    setMessage('');
    try {
      await onSubmit(values);
    } catch (e) {
      setMessage((e as Error).message);
    }
  }

  return (
    <form onSubmit={(e) => void submit(e)} className="log-print">
      <div className="toolbar">
        <label className="check">
          <input
            type="radio"
            name={`result-${group}`}
            checked={values.succeeded}
            onChange={() => set({ succeeded: true })}
          />{' '}
          {t('file.logWorked')}
        </label>
        <label className="check">
          <input
            type="radio"
            name={`result-${group}`}
            checked={!values.succeeded}
            onChange={() => set({ succeeded: false })}
          />{' '}
          {t('file.logFailed')}
        </label>
        {withDate && (
          <label>
            {t('file.logDate')}
            <input
              type="date"
              value={values.date}
              max={today()}
              onChange={(e) => set({ date: e.target.value })}
            />
          </label>
        )}
        <label>
          {t('usage.copies')}
          <input
            type="number"
            min={1}
            max={1000}
            value={values.copies}
            onChange={(e) => set({ copies: Math.max(1, Number(e.target.value) || 1) })}
          />
        </label>
        <label>
          {t('usage.waste')}
          <input
            type="number"
            min={0}
            max={100}
            step="any"
            value={values.wastePercent}
            onChange={(e) => set({ wastePercent: Number(e.target.value) })}
          />
        </label>
      </div>
      {gcodeFiles.length > 0 && (
        <div className="toolbar">
          <label>
            {t('usage.fromGcode')}
            <select value={source} onChange={(e) => setSource(e.target.value)}>
              <option value="">{t('usage.chooseGcode')}</option>
              {gcodeFiles.map((f) => (
                <option key={f.id} value={f.id}>
                  {f.path}
                </option>
              ))}
            </select>
          </label>
          <button type="button" disabled={!source} onClick={() => void load()}>
            {t('usage.load')}
          </button>
        </div>
      )}
      <UsageEditor lines={values.lines} stock={stock} onChange={(lines) => set({ lines })} />
      <label>
        {t('file.logNote')}
        <input
          type="text"
          maxLength={500}
          value={values.note}
          onChange={(e) => set({ note: e.target.value })}
        />
      </label>
      {message && <p role="alert">{message}</p>}
      <div className="form-actions">
        <button type="submit">{submitLabel}</button>
        {onCancel && (
          <button type="button" onClick={onCancel}>
            {t('common.cancel')}
          </button>
        )}
      </div>
    </form>
  );
}
