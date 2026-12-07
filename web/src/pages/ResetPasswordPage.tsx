import { Link, useLocation } from 'react-router';
import { api } from '../api';
import { Field, Form } from '../components/Form';

export default function ResetPasswordPage() {
  const params = new URLSearchParams(useLocation().hash.slice(1));
  const email = params.get('email');
  const token = params.get('token');

  return (
    <>
      <h1>Neues Passwort</h1>
      {email && token ? (
        <Form
          submitLabel="Passwort speichern"
          onSubmit={async ({ password }) => {
            await api('POST', '/api/auth/reset-password', { email, token, password });
            return 'Gespeichert. Du kannst dich jetzt anmelden.';
          }}
        >
          <Field
            label="Neues Passwort"
            name="password"
            type="password"
            autoComplete="new-password"
            minLength={10}
            hint="Mindestens 10 Zeichen."
          />
        </Form>
      ) : (
        <p role="alert">Der Link ist unvollständig.</p>
      )}
      <p>
        <Link to="/">Zur Anmeldung</Link>
      </p>
    </>
  );
}
