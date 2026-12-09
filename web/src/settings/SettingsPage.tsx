import { type KeyboardEvent, useRef } from 'react';
import { useSearchParams } from 'react-router';
import AccountPage from '../pages/AccountPage';
import SlicerToken from '../printing/SlicerToken';
import CategoriesTab from './CategoriesTab';
import TagsTab from './TagsTab';

const tabs = [
  { id: 'kategorien', label: 'Kategorien', panel: <CategoriesTab /> },
  { id: 'tags', label: 'Tags', panel: <TagsTab /> },
  { id: 'konto', label: 'Benutzerkonto', panel: <AccountPage /> },
  { id: 'orca', label: 'OrcaSlicer', panel: <SlicerToken /> },
];

export default function SettingsPage() {
  const [params, setParams] = useSearchParams();
  const list = useRef<HTMLDivElement>(null);
  const current = tabs.find((t) => t.id === params.get('tab')) ?? tabs[0]!;

  function select(id: string) {
    setParams({ tab: id }, { replace: true });
  }

  // Arrow keys move between the tabs, as in the ARIA tabs pattern.
  function keys(event: KeyboardEvent) {
    const step = { ArrowRight: 1, ArrowLeft: -1 }[event.key];
    const home = event.key === 'Home' ? 0 : event.key === 'End' ? tabs.length - 1 : undefined;
    if (step === undefined && home === undefined) return;
    event.preventDefault();
    const index = tabs.indexOf(current);
    const next = tabs[home ?? (index + step! + tabs.length) % tabs.length]!;
    select(next.id);
    list.current?.querySelector<HTMLElement>(`#tab-${next.id}`)?.focus();
  }

  return (
    <>
      <h1>Einstellungen</h1>
      <div ref={list} role="tablist" aria-label="Einstellungen" className="tabs">
        {tabs.map((tab) => (
          <button
            key={tab.id}
            id={`tab-${tab.id}`}
            type="button"
            role="tab"
            aria-selected={tab === current}
            aria-controls={`panel-${tab.id}`}
            tabIndex={tab === current ? 0 : -1}
            onClick={() => select(tab.id)}
            onKeyDown={keys}
          >
            {tab.label}
          </button>
        ))}
      </div>
      <div
        id={`panel-${current.id}`}
        role="tabpanel"
        aria-labelledby={`tab-${current.id}`}
        className="tab-panel"
      >
        {current.panel}
      </div>
    </>
  );
}
