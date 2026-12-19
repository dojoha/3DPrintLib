import { useTranslation } from 'react-i18next';
import i18n from '../i18n';
import { authorized, failure } from '../api';
import { toJpeg, useAuthorizedImage } from '../photo';

export async function uploadPhoto(spoolId: string, file: File) {
  const blob = await toJpeg(file, i18n.t('filaments.photoFailed'));
  const response = await authorized(`/api/filaments/spools/${spoolId}/photo`, {
    method: 'PUT',
    headers: { 'Content-Type': 'image/jpeg' },
    body: blob,
  });
  if (!response.ok) throw await failure(response);
}

/** The photo on a card, which is a link already. */
export function CardPhoto({ id, version }: { id: string; version: string }) {
  const url = useAuthorizedImage(`/api/filaments/spools/${id}/photo?v=${version}`);
  return url ? (
    <img className="card-picture" src={url} alt="" />
  ) : (
    <span className="card-picture" />
  );
}

export default function SpoolPhoto({ id, version }: { id: string; version: string }) {
  const { t } = useTranslation();
  const url = useAuthorizedImage(`/api/filaments/spools/${id}/photo?v=${version}`);
  return url ? (
    <a href={url} target="_blank" rel="noreferrer">
      <img className="spool-photo" src={url} alt={t('filaments.photoAlt')} />
    </a>
  ) : null;
}
