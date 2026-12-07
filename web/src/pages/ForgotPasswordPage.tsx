import { Link } from 'react-router';
import { api } from '../api';
import { Field, Form } from '../components/Form';

export default function ForgotPasswordPage() {
  return (
    <>
      <h1>Passwort vergessen</h1>
      <Form
        submitLabel="Link anfordern"
        onSubmit={async (data) => {
          await api('POST', '/api/auth/forgot-password', data);
          return 'Falls es ein Konto zu dieser Adresse gibt, ist eine E-Mail unterwegs.';
        }}
      >
        <Field label="E-Mail" name="email" type="email" autoComplete="username" />
      </Form>
      <p>
        <Link to="/">Zur Anmeldung</Link>
      </p>
    </>
  );
}
