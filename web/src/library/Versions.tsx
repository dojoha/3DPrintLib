import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { api } from '../api';
import { type LibraryFile } from './types';

/** The versions of one part ("Halter v1, v2"): a group of files that belong together. */
export default function Versions({
  file,
  onChanged,
}: {
  file: LibraryFile;
  onChanged: () => void;
}) {
  const { t } = useTranslation();
  const [members, setMembers] = useState<LibraryFile[]>([]);
  const [label, setLabel] = useState(file.versionLabel);
  const [error, setError] = useState('');

  const load = useCallback(() => {
    api<LibraryFile[]>('GET', `/api/files/${file.id}/versions`)
      .then(setMembers)
      .catch(() => setMembers([]));
  }, [file.id]);

  useEffect(load, [load, file.versionGroupId]);

  if (members.length === 0) return null;

  async function save(event: FormEvent) {
    event.preventDefault();
    setError('');
    try {
      await api('PUT', `/api/files/${file.id}/version`, { label });
      load();
    } catch (e) {
      setError((e as Error).message);
    }
  }

  async function leave() {
    setError('');
    try {
      await api('DELETE', `/api/files/${file.id}/version`);
      setMembers([]);
      onChanged();
    } catch (e) {
      setError((e as Error).message);
    }
  }

  return (
    <section className="versions">
      <h3>{t('file.versions')}</h3>
      <ul>
        {members.map((m) => (
          <li key={m.id}>
            {m.id === file.id ? (
              <strong aria-current="true">{m.versionLabel || m.name}</strong>
            ) : (
              <Link to={`/dateien/${m.id}`}>{m.versionLabel || m.name}</Link>
            )}
            {m.versionLabel && <small> · {m.name}</small>}
          </li>
        ))}
      </ul>
      <form onSubmit={(e) => void save(e)} className="toolbar">
        <label>
          {t('file.versionLabel')}{' '}
          <input value={label} maxLength={50} onChange={(e) => setLabel(e.target.value)} />
        </label>
        <button type="submit">{t('common.save')}</button>
        <button type="button" onClick={() => void leave()}>
          {t('file.leaveVersions')}
        </button>
      </form>
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
    </section>
  );
}
