import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import { api } from '../api';
import { Field, Form } from '../components/Form';

export default function ForgotPasswordPage() {
  const { t } = useTranslation();
  return (
    <>
      <h1>{t('auth.forgotTitle')}</h1>
      <Form
        submitLabel={t('auth.requestLink')}
        onSubmit={async (data) => {
          await api('POST', '/api/auth/forgot-password', data);
          return t('auth.mailSent');
        }}
      >
        <Field label={t('common.email')} name="email" type="email" autoComplete="username" />
      </Form>
      <p>
        <Link to="/">{t('auth.toSignIn')}</Link>
      </p>
    </>
  );
}
