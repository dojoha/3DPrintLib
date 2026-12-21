import { useTranslation } from 'react-i18next';
import { ModalClose } from './modalContext';
import {
  useContext,
  type InputHTMLAttributes,
  type ReactNode,
  type SubmitEvent,
  useId,
  useState,
} from 'react';

export function Field({
  label,
  hint,
  ...input
}: InputHTMLAttributes<HTMLInputElement> & { label: string; hint?: string }) {
  const id = useId();
  return (
    <div className="field">
      <label htmlFor={id}>{label}</label>
      <input id={id} aria-describedby={hint ? `${id}-hint` : undefined} required {...input} />
      {hint && <small id={`${id}-hint`}>{hint}</small>}
    </div>
  );
}

/** A form that shows errors and the success message of its submit action. */
export function Form({
  submitLabel,
  onSubmit,
  children,
  className,
  legend,
}: {
  /** Frames the content, messages and button in one group with this title. */
  legend?: string;
  className?: string;
  submitLabel: string;
  onSubmit: (data: Record<string, string>, form: HTMLFormElement) => Promise<string | void>;
  children: ReactNode;
}) {
  const close = useContext(ModalClose);
  const [busy, setBusy] = useState(false);
  const { t } = useTranslation();
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');

  async function submit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = event.currentTarget;
    const data = Object.fromEntries(new FormData(form)) as Record<string, string>;
    setBusy(true);
    setError('');
    setMessage('');
    try {
      setMessage((await onSubmit(data, form)) ?? '');
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : t('common.unknownError'));
    } finally {
      setBusy(false);
    }
  }

  const body = (
    <>
      {legend && <legend>{legend}</legend>}
      {children}
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
      {message && <p role="status">{message}</p>}
      <div className="form-actions">
        <button type="submit" disabled={busy}>
          {submitLabel}
        </button>
        {close && (
          <button type="button" onClick={close}>
            {t('common.close')}
          </button>
        )}
      </div>
    </>
  );

  return (
    <form className={className} onSubmit={submit}>
      {legend ? <fieldset>{body}</fieldset> : body}
    </form>
  );
}
