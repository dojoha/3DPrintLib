import { useTranslation } from 'react-i18next';
import { useSearchParams } from 'react-router';
import AccountPage from '../pages/AccountPage';
import SlicerToken from '../printing/SlicerToken';
import FolderTabs from '../components/FolderTabs';
import CategoriesTab from './CategoriesTab';
import TagsTab from './TagsTab';
import ThemesTab from './ThemesTab';

export default function SettingsPage() {
  const { t } = useTranslation();
  const [params, setParams] = useSearchParams();
  const tabs = [
    { id: 'kategorien', label: t('settings.categories'), content: <CategoriesTab /> },
    { id: 'tags', label: t('settings.tags'), content: <TagsTab /> },
    { id: 'darstellung', label: t('settings.themes'), content: <ThemesTab /> },
    { id: 'konto', label: t('settings.account'), content: <AccountPage /> },
    { id: 'orca', label: t('settings.orca'), content: <SlicerToken /> },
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
