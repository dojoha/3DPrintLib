import { useEffect, useRef, useState } from 'react';
import { authorized, failure } from '../api';
import { formatSize, type LibraryFile } from '../library/types';
import { describeProblem } from './problem';
import type { View, Viewer } from './scene';

const views: [View, string][] = [
  ['iso', 'Schräg'],
  ['front', 'Vorne'],
  ['side', 'Seite'],
  ['top', 'Oben'],
];

export default function ModelViewer({
  file,
  warningMegabytes,
  onReady,
}: {
  file: Pick<LibraryFile, 'id' | 'name' | 'format' | 'sizeBytes'>;
  warningMegabytes: number;
  /** Called once the model is shown, which proves that the browser can render it. */
  onReady?: () => void;
}) {
  const container = useRef<HTMLDivElement>(null);
  const viewer = useRef<Viewer | null>(null);
  const [confirmed, setConfirmed] = useState(false);
  // The outcome belongs to one file; for any other one the viewer is still loading.
  const [outcome, setOutcome] = useState<{
    id: string;
    state: 'ready' | 'error';
    reason?: string;
  } | null>(null);
  const state = outcome?.id === file.id ? outcome.state : 'loading';
  const tooLarge = file.sizeBytes > warningMegabytes * 1024 * 1024 && !confirmed;
  const { id, format } = file;
  const ready = useRef(onReady);
  useEffect(() => {
    ready.current = onReady;
  });

  useEffect(() => {
    if (tooLarge) return;
    const abort = new AbortController();
    (async () => {
      const response = await authorized(`/api/files/${id}/content`, { signal: abort.signal });
      if (!response.ok) throw await failure(response);
      const data = await response.arrayBuffer();
      const { createViewer } = await import('./scene');
      if (abort.signal.aborted) return;
      viewer.current = createViewer(container.current!, data, format);
      setOutcome({ id, state: 'ready' });
      ready.current?.();
    })().catch((error: unknown) => {
      if (!abort.signal.aborted) {
        setOutcome({ id, state: 'error', reason: describeProblem(error) });
      }
    });
    return () => {
      abort.abort();
      viewer.current?.dispose();
      viewer.current = null;
    };
  }, [id, format, tooLarge]);

  if (tooLarge) {
    return (
      <div className="viewer-notice">
        <p>
          Die Datei ist {formatSize(file.sizeBytes)} groß. Die 3D-Ansicht kann den Browser
          verlangsamen.
        </p>
        <button type="button" onClick={() => setConfirmed(true)}>
          Trotzdem laden
        </button>
      </div>
    );
  }

  return (
    <section aria-label={`3D-Vorschau von ${file.name}`}>
      {state === 'loading' && <p role="status">3D-Vorschau wird geladen …</p>}
      {state === 'error' && (
        <p role="alert">Die 3D-Vorschau ist nicht möglich. {outcome?.reason}</p>
      )}
      <div ref={container} className="viewer" hidden={state === 'error'} />
      {state === 'ready' && (
        <div className="toolbar" role="group" aria-label="Ansicht">
          {views.map(([view, label]) => (
            <button key={view} type="button" onClick={() => viewer.current?.setView(view)}>
              {label}
            </button>
          ))}
          <button type="button" onClick={() => viewer.current?.rotate(-Math.PI / 12)}>
            Links drehen
          </button>
          <button type="button" onClick={() => viewer.current?.rotate(Math.PI / 12)}>
            Rechts drehen
          </button>
          <button type="button" onClick={() => viewer.current?.zoom(0.8)}>
            Vergrößern
          </button>
          <button type="button" onClick={() => viewer.current?.zoom(1.25)}>
            Verkleinern
          </button>
        </div>
      )}
    </section>
  );
}
