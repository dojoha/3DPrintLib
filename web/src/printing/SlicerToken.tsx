import { useTranslation } from 'react-i18next';
import { useState } from 'react';
import { api } from '../api';

/** The access of the helper on the PC. The token is only shown once. */
export default function SlicerToken() {
  const { t } = useTranslation();
  const [token, setToken] = useState('');
  const [error, setError] = useState('');

  return (
    <section aria-labelledby="slicer">
      <h2 id="slicer">{t('slicer.title')}</h2>
      <p>{t('slicer.intro')}</p>
      <button
        type="button"
        onClick={() =>
          void api<{ token: string }>('POST', '/api/slicer/token')
            .then((result) => setToken(result.token))
            .catch((e: Error) => setError(e.message))
        }
      >
        {t('slicer.newToken')}
      </button>
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
      {token && (
        <>
          <p>{t('slicer.copyHint')}</p>
          <pre className="token">
            {JSON.stringify({ url: window.location.origin, token }, null, 2)}
          </pre>
        </>
      )}
    </section>
  );
}
