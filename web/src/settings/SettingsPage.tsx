import { useTranslation } from 'react-i18next';
import { useSearchParams } from 'react-router';
import { useAuth } from '../auth/context';
import AccountPage from '../pages/AccountPage';
import FolderTabs from '../components/FolderTabs';
import CategoriesTab from './CategoriesTab';
import TagsTab from './TagsTab';
import PrinterTab from './PrinterTab';
import ThemesTab from './ThemesTab';

export default function SettingsPage() {
  const { t } = useTranslation();
  const [params, setParams] = useSearchParams();
  const { user } = useAuth();
  const tabs = [
    { id: 'kategorien', label: t('settings.categories'), content: <CategoriesTab /> },
    { id: 'tags', label: t('settings.tags'), content: <TagsTab /> },
    { id: 'darstellung', label: t('settings.themes'), content: <ThemesTab /> },
    ...(user?.isAdmin
      ? [{ id: 'drucker', label: t('settings.printer'), content: <PrinterTab /> }]
      : []),
    { id: 'konto', label: t('settings.account'), content: <AccountPage /> },
  ];
  const chosen = tabs.find((tab) => tab.id === params.get('tab')) ?? tabs[0]!;

  return (
    <>
      <h1>{t('settings.title')}</h1>
      <FolderTabs
        label={t('settings.title')}
        tabs={tabs}
        value={chosen.id}
        onChange={(id) => setParams({ tab: id }, { replace: true })}
        lazy
      />
    </>
  );
}
