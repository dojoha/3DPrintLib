import { useTranslation } from 'react-i18next';
import { Link, NavLink, Route, Routes, useMatch } from 'react-router';
import LanguageSelect from './components/LanguageSelect';
import ActivityProvider, { ActivityBar } from './activity/ActivityProvider';
import DropZone from './upload/DropZone';
import UploadProvider, { UploadBar } from './upload/UploadProvider';
import { ActivityContext } from './activity/context';
import { useAuth } from './auth/context';
import FilamentsPage from './filaments/FilamentsPage';
import SpoolLabels from './filaments/SpoolLabels';
import SharedPage from './library/SharedPage';
import ImportPage from './import/ImportPage';
import ProjectsPage from './projects/ProjectsPage';
import FilePage from './library/FilePage';
import LibraryPage from './library/LibraryPage';
import ForgotPasswordPage from './pages/ForgotPasswordPage';
import LoginPage from './pages/LoginPage';
import RegisterPage from './pages/RegisterPage';
import ResetPasswordPage from './pages/ResetPasswordPage';
import PrintsPage from './printing/PrintsPage';
import SettingsPage from './settings/SettingsPage';
import UsersPage from './pages/UsersPage';

function NotFound() {
  const { t } = useTranslation();
  return (
    <>
      <h1>{t('notFound.title')}</h1>
      <Link to="/">{t('notFound.home')}</Link>
    </>
  );
}

export default function App() {
  const { t, i18n } = useTranslation();
  const { user, signOut } = useAuth();
  const shared = useMatch('/geteilt/:token');

  // A link for friends: readable without an account, whether or not somebody is signed in here.
  if (shared) {
    return (
      <main>
        <LanguageSelect />
        <SharedPage />
      </main>
    );
  }

  if (!user) {
    return (
      <main>
        <LanguageSelect />
        <Routes>
          <Route path="/registrieren" element={<RegisterPage />} />
          <Route path="/passwort-vergessen" element={<ForgotPasswordPage />} />
          <Route path="/passwort-zuruecksetzen" element={<ResetPasswordPage />} />
          <Route path="*" element={<LoginPage />} />
        </Routes>
      </main>
    );
  }

  return (
    <ActivityProvider>
      <UploadProvider>
        <a className="skip-link" href="#inhalt">
          {t('nav.skip')}
        </a>
        <header>
          <ActivityContext.Consumer>
            {({ activity }) => <ActivityBar activity={activity} />}
          </ActivityContext.Consumer>
          <UploadBar />
          <DropZone />
          <nav aria-label={t('nav.main')}>
            <span className="brand">3DPrintLib</span>
            <NavLink to="/">{t('nav.library')}</NavLink>
            <NavLink to="/projekte">{t('nav.projects')}</NavLink>
            <NavLink to="/filamente">{t('nav.filaments')}</NavLink>
            <NavLink to="/import">{t('nav.import')}</NavLink>
            <NavLink to="/drucke">{t('nav.prints')}</NavLink>
            <NavLink to="/einstellungen">{t('nav.settings')}</NavLink>
            {user.isAdmin && <NavLink to="/benutzer">{t('nav.users')}</NavLink>}
            <LanguageSelect />
            <button type="button" onClick={() => void signOut()}>
              {t('nav.signOut')}
            </button>
          </nav>
        </header>
        {/* A new key rebuilds the page, so texts that were formatted once follow the language. */}
        <main id="inhalt" key={i18n.language}>
          <Routes>
            <Route path="/" element={<LibraryPage />} />
            <Route path="/registrieren" element={<LibraryPage />} />
            <Route path="/dateien/:id" element={<FilePage />} />
            <Route path="/projekte" element={<ProjectsPage />} />
            <Route path="/import" element={<ImportPage />} />
            <Route path="/filamente" element={<FilamentsPage />} />
            <Route path="/filamente/etiketten" element={<SpoolLabels />} />
            <Route path="/drucke" element={<PrintsPage />} />
            <Route path="/einstellungen" element={<SettingsPage />} />
            <Route path="/passwort-zuruecksetzen" element={<ResetPasswordPage />} />
            {user.isAdmin && <Route path="/benutzer" element={<UsersPage />} />}
            <Route path="*" element={<NotFound />} />
          </Routes>
        </main>
      </UploadProvider>
    </ActivityProvider>
  );
}
