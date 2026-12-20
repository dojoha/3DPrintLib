import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { ActivityBar } from '../activity/ActivityProvider';
import { activityVisible, useActivity } from '../activity/context';
import { uploadVisible, useUpload } from '../upload/context';
import { UploadBar } from '../upload/UploadProvider';

/**
 * Progress of import and upload in the lower right corner. It appears when work starts,
 * can be folded while it runs, and disappears again when everything is done.
 */
export default function ProgressOverlay() {
  const { t } = useTranslation();
  const { activity } = useActivity();
  const { state } = useUpload();
  const visible = activityVisible(activity) || uploadVisible(state);
  const [folded, setFolded] = useState(false);

  // Work that starts later is shown unfolded again.
  const [wasVisible, setWasVisible] = useState(visible);
  if (visible !== wasVisible) {
    setWasVisible(visible);
    if (!visible) setFolded(false);
  }

  if (!visible) return null;
  return (
    <aside className="progress-overlay" aria-label={t('overlay.title')}>
      <button
        type="button"
        className="overlay-toggle"
        aria-expanded={!folded}
        onClick={() => setFolded(!folded)}
      >
        {t('overlay.title')} {folded ? '▴' : '▾'}
        <span className="visually-hidden">
          {' '}
          {folded ? t('overlay.expand') : t('overlay.collapse')}
        </span>
      </button>
      <div hidden={folded}>
        <ActivityBar activity={activity} />
        <UploadBar />
      </div>
    </aside>
  );
}
