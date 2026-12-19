import { useCallback, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api } from '../api';
import { formatDateTime } from '../i18n/format';

interface ShareInfo {
  id: string;
  createdAtUtc: string;
  expiresAtUtc: string | null;
}

/** Links for reading one model without an account. A new link is shown once; the server keeps only a hash. */
export default function Share({ fileId }: { fileId: string }) {
  const { t } = useTranslation();
  const [shares, setShares] = useState<ShareInfo[]>([]);
  const [days, setDays] = useState('30');
  const [created, setCreated] = useState('');
  const [copied, setCopied] = useState(false);
  const [error, setError] = useState('');

  const load = useCallback(() => {
    api<ShareInfo[]>('GET', `/api/files/${fileId}/shares`)
      .then(setShares)
      .catch((e: Error) => setError(e.message));
  }, [fileId]);

  useEffect(load, [load]);

  async function create() {
    setError('');
    setCopied(false);
    try {
      const result = await api<{ path: string }>('POST', `/api/files/${fileId}/shares`, {
        expiresInDays: days === '' ? null : Number(days),
      });
      setCreated(`${window.location.origin}${result.path}`);
      load();
    } catch (e) {
      setError((e as Error).message);
    }
  }

  async function revoke(id: string) {
    if (!window.confirm(t('share.confirmRevoke'))) return;
    setError('');
    try {
      await api('DELETE', `/api/files/${fileId}/shares/${id}`);
      setCreated('');
      load();
    } catch (e) {
      setError((e as Error).message);
    }
  }

  async function copy() {
    try {
      await navigator.clipboard.writeText(created);
      setCopied(true);
    } catch {
      setCopied(false);
    }
  }

  return (
    <section className="share">
      <h3>{t('share.title')}</h3>
      <p>
        <small>{t('share.hint')}</small>
      </p>
      <div className="toolbar">
        <label>
          {t('share.validFor')}{' '}
          <select value={days} onChange={(e) => setDays(e.target.value)}>
            <option value="1">{t('share.days', { count: 1 })}</option>
            <option value="7">{t('share.days', { count: 7 })}</option>
            <option value="30">{t('share.days', { count: 30 })}</option>
            <option value="365">{t('share.days', { count: 365 })}</option>
            <option value="">{t('share.unlimited')}</option>
          </select>
        </label>
        <button type="button" onClick={() => void create()}>
          {t('share.create')}
        </button>
      </div>
      {created && (
        <p role="status">
          <input readOnly value={created} aria-label={t('share.link')} className="share-link" />{' '}
          <button type="button" onClick={() => void copy()}>
            {copied ? t('share.copied') : t('share.copy')}
          </button>
          <br />
          <small>{t('share.once')}</small>
        </p>
      )}
      {shares.length > 0 && (
        <ul>
          {shares.map((s) => (
            <li key={s.id}>
              {t('share.since', { date: formatDateTime(s.createdAtUtc) })}
              {' · '}
              {s.expiresAtUtc
                ? t('share.until', { date: formatDateTime(s.expiresAtUtc) })
                : t('share.unlimited')}{' '}
              <button type="button" onClick={() => void revoke(s.id)}>
                {t('share.revoke')}
              </button>
            </li>
          ))}
        </ul>
      )}
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
    </section>
  );
}
