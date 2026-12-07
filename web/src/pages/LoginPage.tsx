import { useEffect, useState } from 'react';
import { Link } from 'react-router';
import { api, type Session } from '../api';
import { useAuth } from '../auth/context';
import { Field, Form } from '../components/Form';

export default function LoginPage() {
  const { signIn } = useAuth();
  const [canRegister, setCanRegister] = useState(false);

  useEffect(() => {
    api<{ registrationEnabled: boolean }>('GET', '/api/auth/config')
      .then((config) => setCanRegister(config.registrationEnabled))
      .catch(() => setCanRegister(false));
  }, []);

  return (
    <>
      <h1>Anmelden</h1>
      <Form
        submitLabel="Anmelden"
        onSubmit={async (data) => signIn(await api<Session>('POST', '/api/auth/login', data))}
      >
        <Field label="E-Mail" name="email" type="email" autoComplete="username" />
        <Field label="Passwort" name="password" type="password" autoComplete="current-password" />
      </Form>
      <p>
        <Link to="/passwort-vergessen">Passwort vergessen?</Link>
      </p>
      {canRegister && (
        <p>
          <Link to="/registrieren">Neues Konto anlegen</Link>
        </p>
      )}
    </>
  );
}
