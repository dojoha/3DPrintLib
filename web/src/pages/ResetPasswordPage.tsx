import { useTranslation } from 'react-i18next';
import { Link, useLocation } from 'react-router';
import { api } from '../api';
import { Field, Form } from '../components/Form';

export default function ResetPasswordPage() {
  const { t } = useTranslation();
  const params = new URLSearchParams(useLocation().hash.slice(1));
  const email = params.get('email');
  const token = params.get('token');

  return (
    <>
      <h1>{t('auth.resetTitle')}</h1>
      {email && token ? (
        <Form
          submitLabel={t('auth.savePassword')}
          onSubmit={async ({ password }) => {
            await api('POST', '/api/auth/reset-password', { email, token, password });
            return t('auth.resetDone');
          }}
        >
          <Field
            label={t('auth.newPassword')}
            name="password"
            type="password"
            autoComplete="new-password"
            minLength={10}
            hint={t('common.passwordHint', { count: 10 })}
          />
        </Form>
      ) : (
        <p role="alert">{t('auth.linkIncomplete')}</p>
      )}
      <p>
        <Link to="/">{t('auth.toSignIn')}</Link>
      </p>
    </>
  );
}
