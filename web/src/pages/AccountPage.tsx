import { useTranslation } from 'react-i18next';
import { api, type Session } from '../api';
import { useAuth } from '../auth/context';
import { Field, Form } from '../components/Form';

export default function AccountPage() {
  const { t } = useTranslation();
  const { user, signIn } = useAuth();

  return (
    <>
      <h2>{t('account.title')}</h2>
      <p>{t('account.signedInAs', { email: user?.email })}</p>
      <h3>{t('account.changePassword')}</h3>
      <Form
        submitLabel={t('account.changePassword')}
        onSubmit={async (data, form) => {
          signIn(await api<Session>('POST', '/api/auth/change-password', data));
          form.reset();
          return t('account.changed');
        }}
      >
        <Field
          label={t('account.currentPassword')}
          name="currentPassword"
          type="password"
          autoComplete="current-password"
        />
        <Field
          label={t('auth.newPassword')}
          name="newPassword"
          type="password"
          autoComplete="new-password"
          minLength={10}
          hint={t('common.passwordHint', { count: 10 })}
        />
      </Form>
    </>
  );
}
