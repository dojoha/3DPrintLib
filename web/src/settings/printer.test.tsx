import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, expect, it, vi } from 'vitest';
import PrinterTab from './PrinterTab';

afterEach(() => vi.unstubAllGlobals());

it('shows the values of the .env file, saves new ones and tests the connection', async () => {
  const requests: string[] = [];
  vi.stubGlobal(
    'fetch',
    vi.fn((path: string, init?: RequestInit) => {
      requests.push(`${init?.method ?? 'GET'} ${path} ${(init?.body as string) ?? ''}`.trim());
      const body = path.endsWith('/test')
        ? {
            connection: { ok: true, message: '' },
            files: { ok: false, message: 'Login incorrect' },
            state: 'IDLE',
            fileCount: 0,
          }
        : {
            host: '10.0.0.5',
            serial: '0300ABC',
            hasAccessCode: true,
            ownerEmail: '',
            source: 'env',
          };
      return Promise.resolve(new Response(JSON.stringify(body), { status: 200 }));
    }),
  );
  render(<PrinterTab />);

  expect(await screen.findByDisplayValue('10.0.0.5')).toBeInTheDocument();
  expect(screen.getByText(/noch aus der \.env-Datei/)).toBeInTheDocument();
  expect(screen.getByLabelText('Zugangscode')).toHaveAttribute(
    'placeholder',
    expect.stringMatching(/gespeichert/),
  );

  await userEvent.click(screen.getByRole('button', { name: 'Verbindung testen' }));
  const result = await screen.findByRole('list', { name: 'Ergebnis des Tests' });
  expect(result).toHaveTextContent('Verbindung zum Drucker: ok, Zustand: IDLE');
  expect(result).toHaveTextContent('Zugriff auf die Dateien: Login incorrect');

  const host = screen.getByLabelText(/Adresse/);
  await userEvent.clear(host);
  await userEvent.type(host, '10.0.0.6');
  await userEvent.click(screen.getByRole('button', { name: 'Speichern' }));
  await vi.waitFor(() =>
    expect(requests).toContain(
      'PUT /api/printer/settings {"host":"10.0.0.6","serial":"0300ABC","accessCode":"","ownerEmail":""}',
    ),
  );
  expect(await screen.findByText(/Gespeichert\./)).toBeInTheDocument();
});
