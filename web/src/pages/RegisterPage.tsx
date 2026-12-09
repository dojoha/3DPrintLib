import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { api, type Session } from '../api';
import { useAuth } from '../auth/context';
import { Field, Form } from '../components/Form';

export default function RegisterPage() {
  const { t } = useTranslation();
  const { signIn } = useAuth();

  return (
    <>
      <h1>{t('auth.registerTitle')}</h1>
      <Form
        submitLabel={t('auth.register')}
        onSubmit={async (data) => signIn(await api<Session>('POST', '/api/auth/register', data))}
      >
        <Field label={t('common.email')} name="email" type="email" autoComplete="username" />
        <Field
          label={t('common.password')}
          name="password"
          type="password"
          autoComplete="new-password"
          minLength={10}
          hint={t('common.passwordHint', { count: 10 })}
        />
      </Form>
      <p>
        <Link to="/">{t('auth.toSignIn')}</Link>
      </p>
    </>
  );
}
