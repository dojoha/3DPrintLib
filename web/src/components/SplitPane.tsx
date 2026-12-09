import { useTranslation } from 'react-i18next';
import { type KeyboardEvent, type PointerEvent, type ReactNode, useRef, useState } from 'react';

const minimum = 10;
const maximum = 60;
const clamp = (value: number) => Math.min(maximum, Math.max(minimum, value));

/** Two columns with a movable divider. The width of the first one is remembered. */
export default function SplitPane({
  storageKey,
  initial,
  label,
  side,
  children,
}: {
  storageKey: string;
  /** Width of the side column in percent. */
  initial: number;
  label?: string;
  side: ReactNode;
  children: ReactNode;
}) {
  const container = useRef<HTMLDivElement>(null);
  const { t } = useTranslation();
  const [width, setWidth] = useState(() => {
    const stored = Number(localStorage.getItem(storageKey));
    return stored ? clamp(stored) : initial;
  });

  function change(next: number) {
    const value = clamp(next);
    setWidth(value);
    localStorage.setItem(storageKey, String(value));
  }

  function onPointerMove(event: PointerEvent<HTMLDivElement>) {
    if (!event.currentTarget.hasPointerCapture(event.pointerId)) return;
    const box = container.current!.getBoundingClientRect();
    change(((event.clientX - box.left) / box.width) * 100);
  }

  function onKeyDown(event: KeyboardEvent) {
    if (event.key === 'ArrowLeft') change(width - 2);
    else if (event.key === 'ArrowRight') change(width + 2);
    else if (event.key === 'Home') change(initial);
    else return;
    event.preventDefault();
  }

  return (
    <div
      ref={container}
      className="split"
      style={{ gridTemplateColumns: `${width}% 0.6rem minmax(0, 1fr)` }}
    >
      <div className="split-side">{side}</div>
      {/* A focusable separator is the ARIA pattern for a splitter. */}
      {/* eslint-disable-next-line jsx-a11y/no-noninteractive-element-interactions */}
      <div
        role="separator"
        aria-orientation="vertical"
        aria-label={label ?? t('common.splitWidth')}
        aria-valuenow={Math.round(width)}
        aria-valuemin={minimum}
        aria-valuemax={maximum}
        // eslint-disable-next-line jsx-a11y/no-noninteractive-tabindex
        tabIndex={0}
        className="divider"
        onPointerDown={(e) => {
          e.preventDefault();
          e.currentTarget.setPointerCapture(e.pointerId);
        }}
        onPointerMove={onPointerMove}
        onDoubleClick={() => change(initial)}
        onKeyDown={onKeyDown}
      />
      <div>{children}</div>
    </div>
  );
}
