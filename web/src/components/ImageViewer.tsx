import { useTranslation } from 'react-i18next';
import { useEffect, useId, useRef, useState } from 'react';
import { useAuthorizedImage } from '../photo';

const steps = [0.1, 0.25, 0.5, 0.75, 1, 1.5, 2, 3, 4, 6, 8];

interface Props {
  /** Address of the picture in the API (needs the session). */
  path: string;
  /** Shown as title and used as name of the download. */
  name: string;
  onClose: () => void;
}

/** A picture in an overlay: zoom in and out, fit to the window, original size, download. */
export default function ImageViewer({ path, name, onClose }: Props) {
  const { t } = useTranslation();
  const url = useAuthorizedImage(path);
  const dialog = useRef<HTMLDialogElement>(null);
  const image = useRef<HTMLImageElement>(null);
  const id = useId();
  // "fit" shows the whole picture; a number is the factor of the original size.
  const [scale, setScale] = useState<number | 'fit'>('fit');
  const [fitted, setFitted] = useState(1);
  const [natural, setNatural] = useState<{ width: number; height: number } | null>(null);
  const shown = scale === 'fit' ? fitted : scale;

  function zoom(direction: 1 | -1) {
    const next =
      direction > 0
        ? steps.find((s) => s > shown + 0.001)
        : [...steps].reverse().find((s) => s < shown - 0.001);
    if (next) setScale(next);
  }

  useEffect(() => {
    const element = dialog.current!;
    // The test environment has no showModal.
    if (element.showModal) element.showModal();
    else element.setAttribute('open', '');
  }, []);

  // Keys: + and - zoom, 0 fits the window, 1 shows the original size.
  const zoomRef = useRef(zoom);
  useEffect(() => {
    zoomRef.current = zoom;
  });
  useEffect(() => {
    const element = dialog.current!;
    const actions: Record<string, () => void> = {
      '+': () => zoomRef.current(1),
      '=': () => zoomRef.current(1),
      '-': () => zoomRef.current(-1),
      '0': () => setScale('fit'),
      '1': () => setScale(1),
    };
    const onKey = (event: KeyboardEvent) => {
      const action = actions[event.key];
      if (action) {
        event.preventDefault();
        action();
      }
    };
    element.addEventListener('keydown', onKey);
    return () => element.removeEventListener('keydown', onKey);
  }, []);

  // The factor of the fitted picture follows the size of the window.
  useEffect(() => {
    const element = image.current;
    if (!element || scale !== 'fit' || !natural) return;
    const measure = () => setFitted(element.clientWidth / natural.width);
    measure();
    if (typeof ResizeObserver === 'undefined') return;
    const observer = new ResizeObserver(measure);
    observer.observe(element);
    return () => observer.disconnect();
  }, [scale, natural, url]);

  function download() {
    const anchor = document.createElement('a');
    anchor.href = url;
    anchor.download = name;
    anchor.click();
  }

  const style =
    scale === 'fit' || !natural
      ? undefined
      : { width: natural.width * scale, height: natural.height * scale };

  return (
    <dialog ref={dialog} className="viewer" aria-labelledby={id} onClose={onClose}>
      <header className="viewer-bar">
        <h2 id={id}>{name}</h2>
        <div className="toolbar">
          <button type="button" onClick={() => zoom(-1)} aria-label={t('imageViewer.zoomOut')}>
            −
          </button>
          <output aria-label={t('imageViewer.zoom')}>{Math.round(shown * 100)} %</output>
          <button type="button" onClick={() => zoom(1)} aria-label={t('imageViewer.zoomIn')}>
            +
          </button>
          <button type="button" aria-pressed={scale === 'fit'} onClick={() => setScale('fit')}>
            {t('imageViewer.fit')}
          </button>
          <button type="button" aria-pressed={scale === 1} onClick={() => setScale(1)}>
            {t('imageViewer.original')}
          </button>
          <button type="button" onClick={download} disabled={!url}>
            {t('imageViewer.download')}
          </button>
          <button type="button" onClick={onClose}>
            {t('common.close')}
          </button>
        </div>
      </header>
      <div className="viewer-stage">
        {url ? (
          <img
            ref={image}
            src={url}
            alt={name}
            style={style}
            className={scale === 'fit' ? 'fit' : undefined}
            onLoad={(event) =>
              setNatural({
                width: event.currentTarget.naturalWidth,
                height: event.currentTarget.naturalHeight,
              })
            }
          />
        ) : (
          <p role="status">{t('imageViewer.loading')}</p>
        )}
      </div>
    </dialog>
  );
}
