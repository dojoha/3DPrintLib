import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { api } from '../api';
import { qrPath } from '../qr';
import { grams, type Stock } from './types';

/** Where a scan of the label leads: the spool in the stock list. */
const address = (filamentId: string, spoolId: string) =>
  `${window.location.origin}/filamente?sorte=${filamentId}&spule=${spoolId}`;

function Code({ text, label }: { text: string; label: string }) {
  const { path, size } = qrPath(text);
  return (
    <svg viewBox={`0 0 ${size} ${size}`} role="img" aria-label={label} className="qr">
      <rect width={size} height={size} fill="#fff" />
      <path d={path} fill="#000" />
    </svg>
  );
}

/** Labels with a QR code for the spools; they are printed and stuck on. */
export default function SpoolLabels() {
  const { t } = useTranslation();
  const [stock, setStock] = useState<Stock | null>(null);
  const [error, setError] = useState('');
  const [skipped, setSkipped] = useState<Set<string>>(new Set());

  useEffect(() => {
    api<Stock>('GET', '/api/filaments')
      .then(setStock)
      .catch((e: Error) => setError(e.message));
  }, []);

  const spools = (stock?.filaments ?? []).flatMap((f) =>
    f.spools.map((spool, index) => ({ filament: f, spool, number: index + 1 })),
  );
  const chosen = spools.filter(({ spool }) => !skipped.has(spool.id));

  function toggle(id: string) {
    setSkipped((current) => {
      const next = new Set(current);
      if (!next.delete(id)) next.add(id);
      return next;
    });
  }

  return (
    <div className="labels">
      <div className="no-print">
        <h1>{t('labels.title')}</h1>
        <p>
          <Link to="/filamente">{t('labels.back')}</Link>
        </p>
        <p>{t('labels.hint')}</p>
        {error && (
          <p role="alert" className="error">
            {error}
          </p>
        )}
        <div className="toolbar">
          <button type="button" onClick={() => setSkipped(new Set())}>
            {t('labels.all')}
          </button>
          <button type="button" onClick={() => setSkipped(new Set(spools.map((s) => s.spool.id)))}>
            {t('labels.none')}
          </button>
          <button type="button" disabled={chosen.length === 0} onClick={() => window.print()}>
            {t('labels.print', { count: chosen.length })}
          </button>
        </div>
        <ul className="label-choice">
          {spools.map(({ filament, spool, number }) => (
            <li key={spool.id}>
              <label>
                <input
                  type="checkbox"
                  checked={!skipped.has(spool.id)}
                  onChange={() => toggle(spool.id)}
                />{' '}
                {filament.material} {filament.colorName} · {t('filaments.spool', { number })}
              </label>
            </li>
          ))}
        </ul>
      </div>
      <ul className="label-sheet">
        {chosen.map(({ filament, spool, number }) => (
          <li key={spool.id}>
            <Code
              text={address(filament.id, spool.id)}
              label={`${filament.material} ${filament.colorName}`}
            />
            <div>
              <strong>{filament.material}</strong>
              <br />
              {filament.colorName}
              <br />
              <small>
                {[spool.manufacturer, t('filaments.spool', { number }), grams(spool.weightGrams)]
                  .filter(Boolean)
                  .join(' · ')}
              </small>
            </div>
          </li>
        ))}
      </ul>
    </div>
  );
}
