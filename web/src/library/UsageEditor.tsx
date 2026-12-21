import { useTranslation } from 'react-i18next';
import type { Filament } from '../filaments/types';
import { type UsageLine, newLine } from './printTypes';

/** The filaments of a print: spool, grams of one piece and waste in grams. */
export default function UsageEditor({
  lines,
  stock,
  onChange,
}: {
  lines: UsageLine[];
  stock: Filament[];
  onChange: (lines: UsageLine[]) => void;
}) {
  const { t } = useTranslation();
  const set = (index: number, patch: Partial<UsageLine>) =>
    onChange(lines.map((line, i) => (i === index ? { ...line, ...patch } : line)));

  return (
    <fieldset className="usage-editor">
      <legend>{t('usage.title')}</legend>
      {lines.map((line, index) => (
        <div className="usage-line" key={line.slot}>
          <span className="usage-slot">
            {line.colorHex && (
              <span className="swatch small" style={{ background: line.colorHex }} aria-hidden />
            )}{' '}
            {t('usage.slot', { slot: line.slot })}
            {line.material && ` · ${line.material}`}
            {line.deviates && (
              <strong title={t('usage.deviatesHint')}> ⚠ {t('usage.deviates')}</strong>
            )}
          </span>
          <label>
            {t('usage.spool')}
            <select
              value={line.spoolId ?? ''}
              onChange={(e) => set(index, { spoolId: e.target.value || null })}
            >
              <option value="">{t('usage.noSpool')}</option>
              {stock.map((f) =>
                f.spools.map((s) => (
                  <option key={s.id} value={s.id}>
                    {f.material} · {f.colorName} · {Math.round(s.remainingGrams)} g
                    {s.manufacturer && ` · ${s.manufacturer}`}
                  </option>
                )),
              )}
            </select>
          </label>
          <label>
            {t('usage.grams')}
            <input
              type="number"
              min={0}
              step="any"
              value={line.perCopyGrams}
              onChange={(e) => set(index, { perCopyGrams: Number(e.target.value) })}
            />
          </label>
          <label>
            {t('usage.extra')}
            <input
              type="number"
              min={0}
              step="any"
              value={line.extraGrams}
              onChange={(e) => set(index, { extraGrams: Number(e.target.value) })}
            />
          </label>
          <button type="button" onClick={() => onChange(lines.filter((_, i) => i !== index))}>
            {t('usage.remove')}
          </button>
        </div>
      ))}
      <button
        type="button"
        onClick={() => onChange([...lines, newLine(Math.max(0, ...lines.map((l) => l.slot)) + 1)])}
        disabled={lines.length >= 16}
      >
        {t('usage.add')}
      </button>
    </fieldset>
  );
}
