import { api, type Session } from '../api';
import { useAuth } from '../auth/context';
import { Field, Form } from '../components/Form';

export default function AccountPage() {
  const { user, signIn } = useAuth();

  return (
    <>
      <h2>Benutzerkonto</h2>
      <p>Angemeldet als {user?.email}</p>
      <h3>Passwort ändern</h3>
      <Form
        submitLabel="Passwort ändern"
        onSubmit={async (data, form) => {
          signIn(await api<Session>('POST', '/api/auth/change-password', data));
          form.reset();
          return 'Passwort geändert. Andere Sitzungen wurden beendet.';
        }}
      >
        <Field
          label="Aktuelles Passwort"
          name="currentPassword"
          type="password"
          autoComplete="current-password"
        />
        <Field
          label="Neues Passwort"
          name="newPassword"
          type="password"
          autoComplete="new-password"
          minLength={10}
          hint="Mindestens 10 Zeichen."
        />
      </Form>
    </>
  );
}
