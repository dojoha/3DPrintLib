import { useTranslation } from 'react-i18next';
import { useCallback, useEffect, useState, type ChangeEvent } from 'react';
import { api, authorized, failure } from '../api';
import { formatDateTime } from '../i18n/format';
import { toJpeg, useAuthorizedImage } from '../photo';

interface Photo {
  id: string;
  createdAtUtc: string;
}

function Picture({
  fileId,
  photo,
  onDelete,
}: {
  fileId: string;
  photo: Photo;
  onDelete: () => void;
}) {
  const { t } = useTranslation();
  const url = useAuthorizedImage(`/api/files/${fileId}/photos/${photo.id}`);
  const alt = t('file.photoAlt', { date: formatDateTime(photo.createdAtUtc) });
  return (
    <li>
      {url ? (
        <a href={url} target="_blank" rel="noreferrer">
          <img src={url} alt={alt} />
        </a>
      ) : (
        <span className="gallery-wait" />
      )}
      <button type="button" onClick={onDelete}>
        {t('file.deletePhoto')}
      </button>
    </li>
  );
}

/** Pictures of the finished print. Camera pictures are scaled down in the browser first. */
export default function Photos({ fileId }: { fileId: string }) {
  const { t } = useTranslation();
  const [photos, setPhotos] = useState<Photo[] | null>(null);
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);

  const load = useCallback(() => {
    api<Photo[]>('GET', `/api/files/${fileId}/photos`)
      .then(setPhotos)
      .catch((e: Error) => setError(e.message));
  }, [fileId]);

  useEffect(load, [load]);

  async function add(event: ChangeEvent<HTMLInputElement>) {
    const files = [...(event.target.files ?? [])];
    event.target.value = '';
    setBusy(true);
    setError('');
    try {
      for (const file of files) {
        const response = await authorized(`/api/files/${fileId}/photos`, {
          method: 'POST',
          headers: { 'Content-Type': 'image/jpeg' },
          body: await toJpeg(file, t('file.photoFailed')),
        });
        if (!response.ok) throw await failure(response);
      }
    } catch (e) {
      setError((e as Error).message);
    }
    setBusy(false);
    load();
  }

  async function remove(photo: Photo) {
    if (!window.confirm(t('file.confirmDeletePhoto'))) return;
    try {
      await api('DELETE', `/api/files/${fileId}/photos/${photo.id}`);
      load();
    } catch (e) {
      setError((e as Error).message);
    }
  }

  return (
    <section aria-labelledby="photos" className="photos">
      <h2 id="photos">{t('file.photos')}</h2>
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
      {photos?.length === 0 && <p>{t('file.noPhotos')}</p>}
      {photos && photos.length > 0 && (
        <ul className="gallery">
          {photos.map((photo) => (
            <Picture
              key={photo.id}
              fileId={fileId}
              photo={photo}
              onDelete={() => void remove(photo)}
            />
          ))}
        </ul>
      )}
      <label className="file-button">
        {t('file.addPhoto')}
        <input
          type="file"
          accept="image/*"
          multiple
          disabled={busy}
          onChange={(e) => void add(e)}
        />
      </label>
    </section>
  );
}
