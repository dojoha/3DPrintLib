import { useTranslation } from 'react-i18next';
import { type KeyboardEvent, useRef } from 'react';
import { useSearchParams } from 'react-router';
import AccountPage from '../pages/AccountPage';
import SlicerToken from '../printing/SlicerToken';
import CategoriesTab from './CategoriesTab';
import TagsTab from './TagsTab';

const tabs = [
  { id: 'kategorien', label: 'settings.categories', panel: <CategoriesTab /> },
  { id: 'tags', label: 'settings.tags', panel: <TagsTab /> },
  { id: 'konto', label: 'settings.account', panel: <AccountPage /> },
  { id: 'orca', label: 'settings.orca', panel: <SlicerToken /> },
] as const;

export default function SettingsPage() {
  const { t } = useTranslation();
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
      <h1>{t('settings.title')}</h1>
      <div ref={list} role="tablist" aria-label={t('settings.title')} className="tabs">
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
            {t(tab.label)}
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
