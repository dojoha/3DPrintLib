import { useTranslation } from 'react-i18next';
import { useEffect, useState, type FormEvent } from 'react';
import { api } from '../api';

interface PrinterSettings {
  host: string;
  serial: string;
  hasAccessCode: boolean;
  ownerEmail: string;
  source: 'ui' | 'env' | 'none';
}

interface Step {
  ok: boolean;
  message: string;
}

interface TestResult {
  connection: Step;
  files: Step;
  state: string;
  fileCount: number;
}

/** The printer that is watched (administrators only): address, serial number, access code, and a connection test. */
export default function PrinterTab() {
  const { t } = useTranslation();
  const [loaded, setLoaded] = useState<PrinterSettings | null>(null);
  const [host, setHost] = useState('');
  const [serial, setSerial] = useState('');
  const [code, setCode] = useState('');
  const [owner, setOwner] = useState('');
  const [result, setResult] = useState<TestResult | null>(null);
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    api<PrinterSettings>('GET', '/api/printer/settings')
      .then((settings) => {
        setLoaded(settings);
        setHost(settings.host);
        setSerial(settings.serial);
        setOwner(settings.ownerEmail);
      })
      .catch((e: Error) => setError(e.message));
  }, []);

  const body = () => ({ host, serial, accessCode: code, ownerEmail: owner });

  async function run(action: () => Promise<void>) {
    setBusy(true);
    setError('');
    setMessage('');
    try {
      await action();
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  }

  const save = (event: FormEvent) => {
    event.preventDefault();
    void run(async () => {
      await api('PUT', '/api/printer/settings', body());
      const settings = await api<PrinterSettings>('GET', '/api/printer/settings');
      setLoaded(settings);
      setCode('');
      setMessage(t('printer.saved'));
    });
  };

  const test = () =>
    void run(async () => {
      setResult(null);
      setResult(await api<TestResult>('POST', '/api/printer/settings/test', body()));
    });

  const reason = (step: Step) => (step.message === 'timeout' ? t('printer.timeout') : step.message);

  return (
    <section aria-labelledby="printer-title">
      <h2 id="printer-title">{t('printer.title')}</h2>
      <p>{t('printer.hint')}</p>
      {loaded?.source === 'env' && <p role="status">{t('printer.fromEnv')}</p>}
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
      <form onSubmit={save} className="printer-form">
        <label>
          {t('printer.host')}
          <input
            value={host}
            onChange={(e) => setHost(e.target.value)}
            placeholder="192.168.1.50"
            autoComplete="off"
          />
        </label>
        <label>
          {t('printer.serial')}
          <input value={serial} onChange={(e) => setSerial(e.target.value)} autoComplete="off" />
        </label>
        <label>
          {t('printer.code')}
          <input
            type="password"
            value={code}
            onChange={(e) => setCode(e.target.value)}
            placeholder={loaded?.hasAccessCode ? t('printer.codeKept') : ''}
            autoComplete="new-password"
          />
        </label>
        <label>
          {t('printer.owner')}
          <input
            type="email"
            value={owner}
            onChange={(e) => setOwner(e.target.value)}
            autoComplete="off"
          />
        </label>
        <p>{t('printer.ownerHint')}</p>
        <div className="form-actions">
          <button type="submit" disabled={busy}>
            {t('common.save')}
          </button>
          <button type="button" disabled={busy} onClick={test}>
            {t('printer.test')}
          </button>
        </div>
      </form>
      {message && <p role="status">{message}</p>}
      {result && (
        <ul className="printer-test" aria-label={t('printer.testResult')}>
          <li>
            <strong>{result.connection.ok ? '✔' : '✘'}</strong> {t('printer.stepConnection')}:{' '}
            {result.connection.ok
              ? t('printer.stateIs', { state: result.state })
              : reason(result.connection)}
          </li>
          <li>
            <strong>{result.files.ok ? '✔' : '✘'}</strong> {t('printer.stepFiles')}:{' '}
            {result.files.ok
              ? t('printer.fileCount', { count: result.fileCount })
              : reason(result.files)}
          </li>
        </ul>
      )}
    </section>
  );
}
