import { Link, NavLink, Route, Routes } from 'react-router';
import ActivityProvider, { ActivityBar } from './activity/ActivityProvider';
import UploadProvider, { UploadBar } from './upload/UploadProvider';
import { ActivityContext } from './activity/context';
import { useAuth } from './auth/context';
import FilamentsPage from './filaments/FilamentsPage';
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
  return (
    <>
      <h1>Seite nicht gefunden</h1>
      <Link to="/">Zur Startseite</Link>
    </>
  );
}

export default function App() {
  const { user, signOut } = useAuth();

  if (!user) {
    return (
      <main>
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
          Zum Inhalt springen
        </a>
        <header>
          <nav aria-label="Hauptnavigation">
            <span className="brand">3DPrintLib</span>
            <NavLink to="/">Bibliothek</NavLink>
            <NavLink to="/projekte">Projekte</NavLink>
            <NavLink to="/filamente">Filamente</NavLink>
            <NavLink to="/import">Import</NavLink>
            <NavLink to="/drucke">Drucke</NavLink>
            <NavLink to="/einstellungen">Einstellungen</NavLink>
            {user.isAdmin && <NavLink to="/benutzer">Benutzer</NavLink>}
            <button type="button" onClick={() => void signOut()}>
              Abmelden
            </button>
          </nav>
          <ActivityContext.Consumer>
            {({ activity }) => <ActivityBar activity={activity} />}
          </ActivityContext.Consumer>
          <UploadBar />
        </header>
        <main id="inhalt">
          <Routes>
            <Route path="/" element={<LibraryPage />} />
            <Route path="/registrieren" element={<LibraryPage />} />
            <Route path="/dateien/:id" element={<FilePage />} />
            <Route path="/projekte" element={<ProjectsPage />} />
            <Route path="/import" element={<ImportPage />} />
            <Route path="/filamente" element={<FilamentsPage />} />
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
