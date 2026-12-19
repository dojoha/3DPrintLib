import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { api } from '../api';
import { formatNames, formatSize, type LibraryFile } from './types';

/** Files next to the model with the same name, such as its G-code. */
export default function Related({ fileId }: { fileId: string }) {
  const { t } = useTranslation();
  const [files, setFiles] = useState<LibraryFile[]>([]);

  useEffect(() => {
    let current = true;
    api<LibraryFile[]>('GET', `/api/files/${fileId}/related`)
      .then((list) => current && setFiles(list))
      .catch(() => current && setFiles([]));
    return () => {
      current = false;
    };
  }, [fileId]);

  if (files.length === 0) return null;
  return (
    <section className="related">
      <h3>{t('file.related')}</h3>
      <ul>
        {files.map((f) => (
          <li key={f.id}>
            <Link to={`/dateien/${f.id}`}>{f.path}</Link> · {formatNames[f.format]} ·{' '}
            {formatSize(f.sizeBytes)}
          </li>
        ))}
      </ul>
    </section>
  );
}
