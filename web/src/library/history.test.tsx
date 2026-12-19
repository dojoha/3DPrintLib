import { render, screen } from '@testing-library/react';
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

it('lists the prints of a model and logs one by hand', async () => {
  const requests: string[] = [];
  const job = {
    id: 'j1',
    status: 'Printed',
    createdAtUtc: '2026-01-15T12:00:00',
    finishedAtUtc: '2026-01-15T12:00:00',
    manual: true,
    note: 'PETG schwarz',
    slots: [],
  };
  vi.stubGlobal(
    'fetch',
    vi.fn((path: string, init?: RequestInit) => {
      requests.push(`${init?.method ?? 'GET'} ${path} ${(init?.body as string) ?? ''}`.trim());
      const body = init?.method === 'POST' ? job : [job];
      return Promise.resolve(new Response(JSON.stringify(body), { status: 200 }));
    }),
  );
  render(<PrintHistory fileId="f1" />);

  expect(await screen.findByText('PETG schwarz')).toBeInTheDocument();
  expect(screen.getByRole('status')).toHaveTextContent('1× gedruckt');

  await userEvent.click(screen.getByRole('radio', { name: 'Fehldruck' }));
  await userEvent.type(screen.getByLabelText(/Notiz/), 'Stützen fehlten');
  await userEvent.click(screen.getByRole('button', { name: 'Vermerken' }));

  await vi.waitFor(() =>
    expect(requests.some((r) => r.startsWith('POST /api/files/f1/prints'))).toBe(true),
  );
  const post = requests.find((r) => r.startsWith('POST'))!;
  expect(post).toContain('"succeeded":false');
  expect(post).toContain('"note":"Stützen fehlten"');
});
