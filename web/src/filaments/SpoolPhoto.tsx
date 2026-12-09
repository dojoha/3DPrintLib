import { useTranslation } from 'react-i18next';
import { useEffect, useState } from 'react';
import i18n from '../i18n';
import { authorized, failure } from '../api';

const maximumEdge = 1280;

/** Scales a camera picture down, so that only a small JPEG is uploaded. */
export async function uploadPhoto(spoolId: string, file: File) {
  const image = await createImageBitmap(file);
  const scale = Math.min(1, maximumEdge / Math.max(image.width, image.height));
  const canvas = document.createElement('canvas');
  canvas.width = Math.round(image.width * scale);
  canvas.height = Math.round(image.height * scale);
  canvas.getContext('2d')!.drawImage(image, 0, 0, canvas.width, canvas.height);
  const blob = await new Promise<Blob | null>((resolve) =>
    canvas.toBlob(resolve, 'image/jpeg', 0.85),
  );
  if (!blob) throw new Error(i18n.t('filaments.photoFailed'));
  const response = await authorized(`/api/filaments/spools/${spoolId}/photo`, {
    method: 'PUT',
    headers: { 'Content-Type': 'image/jpeg' },
    body: blob,
  });
  if (!response.ok) throw await failure(response);
}

/** The photo needs the access token, so it is loaded by hand. */
function usePhoto(id: string, version: string) {
  const [url, setUrl] = useState('');

  useEffect(() => {
    let objectUrl = '';
    let active = true;
    authorized(`/api/filaments/spools/${id}/photo?v=${version}`)
      .then(async (response) => {
        if (!response.ok || !active) return;
        objectUrl = URL.createObjectURL(await response.blob());
        setUrl(objectUrl);
      })
      .catch(() => undefined);
    return () => {
      active = false;
      if (objectUrl) URL.revokeObjectURL(objectUrl);
    };
  }, [id, version]);

  return url;
}

/** The photo on a card, which is a link already. */
export function CardPhoto({ id, version }: { id: string; version: string }) {
  const url = usePhoto(id, version);
  return url ? (
    <img className="card-picture" src={url} alt="" />
  ) : (
    <span className="card-picture" />
  );
}

export default function SpoolPhoto({ id, version }: { id: string; version: string }) {
  const { t } = useTranslation();
  const url = usePhoto(id, version);
  return url ? (
    <a href={url} target="_blank" rel="noreferrer">
      <img className="spool-photo" src={url} alt={t('filaments.photoAlt')} />
    </a>
  ) : null;
}
