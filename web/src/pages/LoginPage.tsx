import { useTranslation } from 'react-i18next';
import { useEffect, useState } from 'react';
import { Link } from 'react-router';
import { api, type Session } from '../api';
import { useAuth } from '../auth/context';
import { Field, Form } from '../components/Form';

export default function LoginPage() {
  const { t } = useTranslation();
  const { signIn } = useAuth();
  const [canRegister, setCanRegister] = useState(false);

  useEffect(() => {
    api<{ registrationEnabled: boolean }>('GET', '/api/auth/config')
      .then((config) => setCanRegister(config.registrationEnabled))
      .catch(() => setCanRegister(false));
  }, []);

  return (
    <>
      <h1>{t('auth.signInTitle')}</h1>
      <Form
        submitLabel={t('auth.signIn')}
        onSubmit={async (data) => signIn(await api<Session>('POST', '/api/auth/login', data))}
      >
        <Field label={t('common.email')} name="email" type="email" autoComplete="username" />
        <Field
          label={t('common.password')}
          name="password"
          type="password"
          autoComplete="current-password"
        />
      </Form>
      <p>
        <Link to="/passwort-vergessen">{t('auth.forgot')}</Link>
      </p>
      {canRegister && (
        <p>
          <Link to="/registrieren">{t('auth.newAccount')}</Link>
        </p>
      )}
    </>
  );
}
