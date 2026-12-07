import { Link, NavLink, Route, Routes } from 'react-router';
import { useAuth } from './auth/context';
import AccountPage from './pages/AccountPage';
import ForgotPasswordPage from './pages/ForgotPasswordPage';
import LoginPage from './pages/LoginPage';
import RegisterPage from './pages/RegisterPage';
import ResetPasswordPage from './pages/ResetPasswordPage';
import UsersPage from './pages/UsersPage';

function Home() {
  return (
    <>
      <h1>3D-Druck Bibliothek</h1>
      <p>Die Bibliothek folgt in der nächsten Phase.</p>
    </>
  );
}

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
    <>
      <a className="skip-link" href="#inhalt">
        Zum Inhalt springen
      </a>
      <header>
        <nav aria-label="Hauptnavigation">
          <NavLink to="/">Bibliothek</NavLink>
          <NavLink to="/einstellungen">Einstellungen</NavLink>
          {user.isAdmin && <NavLink to="/benutzer">Benutzer</NavLink>}
          <button type="button" onClick={() => void signOut()}>
            Abmelden
          </button>
        </nav>
      </header>
      <main id="inhalt">
        <Routes>
          <Route path="/" element={<Home />} />
          <Route path="/registrieren" element={<Home />} />
          <Route path="/einstellungen" element={<AccountPage />} />
          <Route path="/passwort-zuruecksetzen" element={<ResetPasswordPage />} />
          {user.isAdmin && <Route path="/benutzer" element={<UsersPage />} />}
          <Route path="*" element={<NotFound />} />
        </Routes>
      </main>
    </>
  );
}
