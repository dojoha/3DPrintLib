import { Link } from 'react-router';
import { api, type Session } from '../api';
import { useAuth } from '../auth/context';
import { Field, Form } from '../components/Form';

export default function RegisterPage() {
  const { signIn } = useAuth();

  return (
    <>
      <h1>Konto anlegen</h1>
      <Form
        submitLabel="Registrieren"
        onSubmit={async (data) => signIn(await api<Session>('POST', '/api/auth/register', data))}
      >
        <Field label="E-Mail" name="email" type="email" autoComplete="username" />
        <Field
          label="Passwort"
          name="password"
          type="password"
          autoComplete="new-password"
          minLength={10}
          hint="Mindestens 10 Zeichen."
        />
      </Form>
      <p>
        <Link to="/">Zur Anmeldung</Link>
      </p>
    </>
  );
}
