import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, expect, it, vi } from 'vitest';
import Marks from './Marks';
import PrintHistory from './PrintHistory';
import type { LibraryFile } from './types';

afterEach(() => vi.unstubAllGlobals());

const file = {
  id: 'f1',
  name: 'Halter',
  stage: 'Tested',
  isFavorite: false,
  wantToPrint: false,
} as LibraryFile;

it('saves the marks of a model at once', async () => {
  const requests: string[] = [];
  vi.stubGlobal(
    'fetch',
    vi.fn((path: string, init?: RequestInit) => {
      requests.push(`${init?.method ?? 'GET'} ${path} ${(init?.body as string) ?? ''}`.trim());
      return Promise.resolve(new Response(JSON.stringify({ file }), { status: 200 }));
    }),
  );
  const changed = vi.fn();
  render(<Marks file={file} onChanged={changed} />);

  await userEvent.click(screen.getByRole('checkbox', { name: 'Favorit' }));
  await userEvent.selectOptions(screen.getByRole('combobox', { name: 'Stand' }), 'Proven');

  await vi.waitFor(() => expect(changed).toHaveBeenCalledTimes(2));
  expect(requests).toEqual([
    'PUT /api/files/f1/marks {"stage":"Tested","isFavorite":true,"wantToPrint":false}',
    'PUT /api/files/f1/marks {"stage":"Proven","isFavorite":false,"wantToPrint":false}',
  ]);
});

const printJob = {
  id: 'j1',
  status: 'Printed',
  createdAtUtc: '2026-01-15T12:00:00',
  finishedAtUtc: '2026-01-15T12:00:00',
  source: 'Printer',
  fileId: 'f1',
  name: 'Halter',
  note: 'PETG schwarz',
  copies: 2,
  wastePercent: 10,
  printTimeSeconds: 4320,
  totalGrams: 29,
  totalCost: 0.58,
  lines: [
    {
      id: 'l1',
      slot: 1,
      material: 'PETG',
      colorHex: '#000000',
      spoolId: 's1',
      perCopyMillimetres: 4000,
      perCopyGrams: 13.2,
      extraGrams: 0,
      perCopyCost: null,
      deviates: false,
      totalGrams: 29,
      bookedGrams: 29,
      cost: 0.58,
    },
  ],
};

function answer(requests: string[]) {
  return vi.fn((path: string, init?: RequestInit) => {
    requests.push(`${init?.method ?? 'GET'} ${path} ${(init?.body as string) ?? ''}`.trim());
    let body: unknown = {};
    if (path === '/api/filaments') {
      body = {
        lowStockGrams: 200,
        filaments: [
          {
            id: 'fi1',
            material: 'PETG',
            colorName: 'Schwarz',
            colorHex: '#000000',
            spools: [{ id: 's1', remainingGrams: 500, manufacturer: '' }],
          },
        ],
      };
    } else if (path.endsWith('/related')) {
      body = [];
    } else if (path === '/api/files/f1/prints') {
      body = init?.method === 'POST' ? printJob : [printJob];
    }
    return Promise.resolve(new Response(JSON.stringify(body), { status: 200 }));
  });
}

it('lists the prints of a model with their consumption and logs one by hand', async () => {
  const requests: string[] = [];
  vi.stubGlobal('fetch', answer(requests));
  render(<PrintHistory fileId="f1" />);

  expect(await screen.findByText('PETG schwarz')).toBeInTheDocument();
  expect(screen.getByRole('status')).toHaveTextContent('1× gedruckt');
  expect(screen.getByText(/2 ×/)).toHaveTextContent('29 g');
  expect(screen.getByText(/2 ×/)).toHaveTextContent('0,58');
  expect(screen.getByText(/vom Drucker gemeldet/)).toBeInTheDocument();

  const form = screen.getByRole('heading', { name: 'Als gedruckt vermerken' }).nextElementSibling!;
  await userEvent.click(within(form as HTMLElement).getByRole('radio', { name: 'Fehldruck' }));
  await userEvent.type(within(form as HTMLElement).getByLabelText(/Notiz/), 'Stützen fehlten');
  await userEvent.click(within(form as HTMLElement).getByRole('button', { name: 'Vermerken' }));

  await vi.waitFor(() =>
    expect(requests.some((r) => r.startsWith('POST /api/files/f1/prints'))).toBe(true),
  );
  const post = requests.find((r) => r.startsWith('POST'))!;
  expect(post).toContain('"succeeded":false');
  expect(post).toContain('"note":"Stützen fehlten"');
  expect(post).toContain('"copies":1');
});

it('changes a print and deletes it through the prints of all models', async () => {
  const requests: string[] = [];
  vi.stubGlobal('fetch', answer(requests));
  vi.stubGlobal('confirm', () => true);
  render(<PrintHistory fileId="f1" />);
  await screen.findByText('PETG schwarz');

  await userEvent.click(screen.getByRole('button', { name: 'Bearbeiten' }));
  const copies = screen.getAllByLabelText('Stückzahl').at(0)!;
  await userEvent.type(copies, '3', { initialSelectionStart: 0, initialSelectionEnd: 1 });
  await userEvent.click(screen.getByRole('button', { name: 'Speichern' }));
  await vi.waitFor(() =>
    expect(requests.some((r) => r.startsWith('PUT /api/prints/j1'))).toBe(true),
  );
  const put = requests.find((r) => r.startsWith('PUT'))!;
  expect(put).toContain('"copies":3');
  expect(put).toContain('"spoolId":"s1"');

  await userEvent.click(await screen.findByRole('button', { name: 'Eintrag löschen' }));
  await vi.waitFor(() => expect(requests).toContain('DELETE /api/prints/j1'));
});
