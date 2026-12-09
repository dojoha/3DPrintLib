import { useTranslation } from 'react-i18next';
import { useCallback, useEffect, useState } from 'react';
import { api, type User } from '../api';
import { useAuth } from '../auth/context';
import { Field, Form } from '../components/Form';
import UserRoots from './UserRoots';

export default function UsersPage() {
  const { t } = useTranslation();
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
    const password = window.prompt(t('users.promptPassword', { email: user.email }));
    if (password) void change(() => api('PUT', `/api/users/${user.id}/password`, { password }));
  }

  function remove(user: User) {
    if (window.confirm(t('users.confirmDelete', { email: user.email }))) {
      void change(() => api('DELETE', `/api/users/${user.id}`));
    }
  }

  return (
    <>
      <h1>{t('users.title')}</h1>
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
      <div className="table-scroll">
        <table>
          <thead>
            <tr>
              <th scope="col">{t('common.email')}</th>
              <th scope="col">{t('users.admin')}</th>
              <th scope="col">{t('users.blocked')}</th>
              <th scope="col">{t('users.roots')}</th>
              <th scope="col">{t('common.actions')}</th>
            </tr>
          </thead>
          <tbody>
            {users.map((user) => (
              <tr key={user.id}>
                <th scope="row">{user.email}</th>
                <td>
                  <input
                    type="checkbox"
                    aria-label={t('users.isAdmin', { email: user.email })}
                    checked={user.isAdmin}
                    disabled={user.id === me?.id}
                    onChange={(e) => void update(user, { isAdmin: e.target.checked })}
                  />
                </td>
                <td>
                  <input
                    type="checkbox"
                    aria-label={t('users.isBlocked', { email: user.email })}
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
                        {t('users.setPassword')}
                      </button>{' '}
                      <button type="button" onClick={() => remove(user)}>
                        {t('common.delete')}
                      </button>
                    </>
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <h2>{t('users.create')}</h2>
      <Form
        submitLabel={t('users.createButton')}
        onSubmit={async ({ email, password }, form) => {
          await api('POST', '/api/users', { email, password, isAdmin: false });
          form.reset();
          await load();
          return t('users.created', { email });
        }}
      >
        <Field label={t('common.email')} name="email" type="email" autoComplete="off" />
        <Field
          label={t('users.startPassword')}
          name="password"
          type="password"
          autoComplete="new-password"
          minLength={10}
          hint={t('common.passwordHint', { count: 10 })}
        />
      </Form>
    </>
  );
}
