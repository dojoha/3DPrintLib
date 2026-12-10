import { type KeyboardEvent, type ReactNode, useId, useRef, useState } from 'react';

export interface FolderTab {
  id: string;
  label: string;
  content: ReactNode;
}

/**
 * A register with index tabs: all pages stay mounted and only the chosen one is shown,
 * so that forms and the 3D view keep their state when the tab is changed
 * (with `lazy` only the chosen one is mounted).
 */
export default function FolderTabs({
  label,
  tabs,
  value,
  onChange,
  lazy = false,
}: {
  label: string;
  tabs: FolderTab[];
  /** Chosen tab when the caller keeps it, for example in the address. */
  value?: string;
  onChange?: (id: string) => void;
  /** Mount only the chosen page instead of keeping all of them. */
  lazy?: boolean;
}) {
  const prefix = useId();
  const [own, setOwn] = useState(tabs[0]?.id ?? '');
  const chosen = value ?? own;
  function setChosen(id: string) {
    setOwn(id);
    onChange?.(id);
  }
  const list = useRef<HTMLDivElement>(null);
  const current = tabs.find((tab) => tab.id === chosen) ?? tabs[0];

  // Arrow keys move between the tabs, as in the ARIA tabs pattern.
  function keys(event: KeyboardEvent) {
    const step = { ArrowRight: 1, ArrowLeft: -1 }[event.key];
    const home = event.key === 'Home' ? 0 : event.key === 'End' ? tabs.length - 1 : undefined;
    if ((step === undefined && home === undefined) || !current) return;
    event.preventDefault();
    const index = home ?? (tabs.indexOf(current) + step! + tabs.length) % tabs.length;
    setChosen(tabs[index]!.id);
    list.current?.querySelectorAll<HTMLElement>('[role=tab]')[index]?.focus();
  }

  return (
    <div className="folder">
      <div ref={list} role="tablist" aria-label={label} className="folder-tabs">
        {tabs.map((tab) => (
          <button
            key={tab.id}
            id={`${prefix}-tab-${tab.id}`}
            type="button"
            role="tab"
            aria-selected={tab === current}
            aria-controls={`${prefix}-panel-${tab.id}`}
            tabIndex={tab === current ? 0 : -1}
            onClick={() => setChosen(tab.id)}
            onKeyDown={keys}
          >
            {tab.label}
          </button>
        ))}
      </div>
      <div className="folder-sheet">
        {tabs.map((tab) => (
          <div
            key={tab.id}
            id={`${prefix}-panel-${tab.id}`}
            role="tabpanel"
            aria-labelledby={`${prefix}-tab-${tab.id}`}
            hidden={tab !== current}
          >
            {lazy && tab !== current ? null : tab.content}
          </div>
        ))}
      </div>
    </div>
  );
}
