import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useParams } from 'react-router';
import { api } from '../api';
import { formatNames, formatSize, type ModelFormat } from './types';

interface Shared {
  name: string;
  description: string;
  format: ModelFormat;
  sizeBytes: number;
  fileName: string;
  tags: string[];
  dimensions: { x: number; y: number; z: number } | null;
  printSettings: { material: string | null; layerHeightMm: number | null };
  author: string;
  sourceUrl: string;
  license: string;
  hasThumbnail: boolean;
}

/** A model that somebody shared by link: readable without an account, with a download. */
export default function SharedPage() {
  const { t } = useTranslation();
  const { token = '' } = useParams();
  const [model, setModel] = useState<Shared | null>(null);
  const [gone, setGone] = useState(false);
  const base = `/api/public/${encodeURIComponent(token)}`;

  useEffect(() => {
    api<Shared>('GET', base)
      .then(setModel)
      .catch(() => setGone(true));
  }, [base]);

  if (gone) return <p role="alert">{t('share.gone')}</p>;
  if (!model) return <p role="status">{t('common.loading')}</p>;

  return (
    <article className="shared">
      <h1>{model.name}</h1>
      {model.hasThumbnail && <img src={`${base}/thumbnail`} alt="" className="shared-thumb" />}
      {model.description && <p>{model.description}</p>}
      <dl>
        <dt>{t('file.typeSize')}</dt>
        <dd>
          {formatNames[model.format]}, {formatSize(model.sizeBytes)}
        </dd>
        {model.dimensions && (
          <>
            <dt>{t('file.dimensions')}</dt>
            <dd>
              {model.dimensions.x} × {model.dimensions.y} × {model.dimensions.z} mm
            </dd>
          </>
        )}
        {model.printSettings.material && (
          <>
            <dt>{t('file.material')}</dt>
            <dd>{model.printSettings.material}</dd>
          </>
        )}
        {model.author && (
          <>
            <dt>{t('file.author')}</dt>
            <dd>{model.author}</dd>
          </>
        )}
        {model.license && (
          <>
            <dt>{t('file.license')}</dt>
            <dd>{model.license}</dd>
          </>
        )}
        {model.sourceUrl && (
          <>
            <dt>{t('file.source')}</dt>
            <dd>
              <a href={model.sourceUrl} target="_blank" rel="noreferrer noopener">
                {model.sourceUrl}
              </a>
            </dd>
          </>
        )}
        {model.tags.length > 0 && (
          <>
            <dt>{t('file.tags')}</dt>
            <dd>{model.tags.join(', ')}</dd>
          </>
        )}
      </dl>
      <a className="button" href={`${base}/content`} download={model.fileName}>
        {t('share.download', { name: model.fileName })}
      </a>
    </article>
  );
}
