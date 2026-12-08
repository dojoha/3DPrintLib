import { useState } from 'react';
import { api } from '../api';

/** The access of the helper on the PC. The token is only shown once. */
export default function SlicerToken() {
  const [token, setToken] = useState('');
  const [error, setError] = useState('');

  return (
    <section aria-labelledby="slicer">
      <h2 id="slicer">OrcaSlicer-Anbindung</h2>
      <p>
        Der Helfer auf deinem PC meldet mit diesem Token den Verbrauch. Ein neues Token macht das
        alte ungültig.
      </p>
      <button
        type="button"
        onClick={() =>
          void api<{ token: string }>('POST', '/api/slicer/token')
            .then((result) => setToken(result.token))
            .catch((e: Error) => setError(e.message))
        }
      >
        Neues Token erzeugen
      </button>
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
      {token && (
        <>
          <p>Inhalt für printlib-orca.json (jetzt kopieren, er wird nicht wieder angezeigt):</p>
          <pre className="token">
            {JSON.stringify({ url: window.location.origin, token }, null, 2)}
          </pre>
        </>
      )}
    </section>
  );
}
