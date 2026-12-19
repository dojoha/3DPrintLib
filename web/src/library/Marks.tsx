import { useTranslation } from 'react-i18next';
import { useState } from 'react';
import { api } from '../api';
import { type FileDetail, type LibraryFile, type ModelStage, modelStages } from './types';

/** Stage, favourite and the list of things to print. Every change is saved at once. */
export default function Marks({
  file,
  onChanged,
}: {
  file: LibraryFile;
  onChanged: (detail: FileDetail) => void;
}) {
  const { t } = useTranslation();
  const [error, setError] = useState('');

  async function save(change: Partial<Pick<LibraryFile, 'stage' | 'isFavorite' | 'wantToPrint'>>) {
    setError('');
    try {
      onChanged(
        await api<FileDetail>('PUT', `/api/files/${file.id}/marks`, {
          stage: file.stage,
          isFavorite: file.isFavorite,
          wantToPrint: file.wantToPrint,
          ...change,
        }),
      );
    } catch (e) {
      setError((e as Error).message);
    }
  }

  return (
    <div className="marks" role="group" aria-label={t('file.marks')}>
      <label>
        {t('file.stage')}
        <select
          value={file.stage}
          onChange={(e) => void save({ stage: e.target.value as ModelStage })}
        >
          {modelStages.map((stage) => (
            <option key={stage} value={stage}>
              {t(`library.stages.${stage}`)}
            </option>
          ))}
        </select>
      </label>
      <label className="check">
        <input
          type="checkbox"
          checked={file.isFavorite}
          onChange={(e) => void save({ isFavorite: e.target.checked })}
        />{' '}
        {t('file.favorite')}
      </label>
      <label className="check">
        <input
          type="checkbox"
          checked={file.wantToPrint}
          onChange={(e) => void save({ wantToPrint: e.target.checked })}
        />{' '}
        {t('file.wantToPrint')}
      </label>
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
    </div>
  );
}
