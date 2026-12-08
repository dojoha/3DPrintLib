import { useCallback, useEffect, useState } from 'react';
import { api, type User } from '../api';
import { useAuth } from '../auth/context';
import { Field, Form } from '../components/Form';
import UserRoots from './UserRoots';

export default function UsersPage() {
  const { user: me } = useAuth();
  const [users, setUsers] = useState<User[]>([]);
  const [error, setError] = useState('');

  const load = useCallback(
    () =>
      api<User[]>('GET', '/api/users')
        .then(setUsers)
        .catch((failure: Error) => setError(failure.message)),
    [],
  );

  useEffect(() => {
    void load();
  }, [load]);

  async function change(action: () => Promise<unknown>) {
    setError('');
    try {
      await action();
    } catch (failure) {
      setError((failure as Error).message);
    }
    await load();
  }

  const update = (user: User, values: Partial<User>) =>
    change(() => api('PUT', `/api/users/${user.id}`, { ...user, ...values }));

  function setPassword(user: User) {
    const password = window.prompt(`Neues Passwort für ${user.email} (mindestens 10 Zeichen)`);
    if (password) void change(() => api('PUT', `/api/users/${user.id}/password`, { password }));
  }

  function remove(user: User) {
    if (window.confirm(`${user.email} endgültig löschen?`)) {
      void change(() => api('DELETE', `/api/users/${user.id}`));
    }
  }

  return (
    <>
      <h1>Benutzerverwaltung</h1>
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
      <div className="table-scroll">
        <table>
          <thead>
            <tr>
              <th scope="col">E-Mail</th>
              <th scope="col">Admin</th>
              <th scope="col">Gesperrt</th>
              <th scope="col">Import-Wurzeln</th>
              <th scope="col">Aktionen</th>
            </tr>
          </thead>
          <tbody>
            {users.map((user) => (
              <tr key={user.id}>
                <th scope="row">{user.email}</th>
                <td>
                  <input
                    type="checkbox"
                    aria-label={`${user.email} ist Admin`}
                    checked={user.isAdmin}
                    disabled={user.id === me?.id}
                    onChange={(e) => void update(user, { isAdmin: e.target.checked })}
                  />
                </td>
                <td>
                  <input
                    type="checkbox"
                    aria-label={`${user.email} ist gesperrt`}
                    checked={user.isDisabled}
                    disabled={user.id === me?.id}
                    onChange={(e) => void update(user, { isDisabled: e.target.checked })}
                  />
                </td>
                <td>
                  <UserRoots userId={user.id} email={user.email} onError={setError} />
                </td>
                <td>
                  {user.id !== me?.id && (
                    <>
                      <button type="button" onClick={() => setPassword(user)}>
                        Passwort setzen
                      </button>{' '}
                      <button type="button" onClick={() => remove(user)}>
                        Löschen
                      </button>
                    </>
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <h2>Benutzer anlegen</h2>
      <Form
        submitLabel="Anlegen"
        onSubmit={async ({ email, password }, form) => {
          await api('POST', '/api/users', { email, password, isAdmin: false });
          form.reset();
          await load();
          return `${email} wurde angelegt.`;
        }}
      >
        <Field label="E-Mail" name="email" type="email" autoComplete="off" />
        <Field
          label="Startpasswort"
          name="password"
          type="password"
          autoComplete="new-password"
          minLength={10}
          hint="Mindestens 10 Zeichen."
        />
      </Form>
    </>
  );
}
