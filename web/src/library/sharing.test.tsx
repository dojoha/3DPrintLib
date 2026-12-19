import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router';
import { afterEach, expect, it, vi } from 'vitest';
import SpoolLabels from '../filaments/SpoolLabels';
import { qrPath } from '../qr';
import Share from './Share';
import SharedPage from './SharedPage';
import TagSuggestions from './TagSuggestions';

afterEach(() => vi.unstubAllGlobals());

const reply = (body: unknown, status = 200) =>
  Promise.resolve(new Response(JSON.stringify(body), { status }));

it('creates a link, shows it once and revokes it', async () => {
  const requests: string[] = [];
  vi.stubGlobal(
    'fetch',
    vi.fn((path: string, init?: RequestInit) => {
      requests.push(`${init?.method ?? 'GET'} ${path} ${(init?.body as string) ?? ''}`.trim());
      if (init?.method === 'POST') {
        return reply({ share: { id: 's1' }, path: '/geteilt/geheim' });
      }
      if (init?.method === 'DELETE') return Promise.resolve(new Response(null, { status: 204 }));
      return reply([{ id: 's1', createdAtUtc: '2026-01-01T10:00:00Z', expiresAtUtc: null }]);
    }),
  );
  vi.stubGlobal('confirm', () => true);
  render(<Share fileId="f1" />);

  await userEvent.click(screen.getByRole('button', { name: 'Link erstellen' }));

  expect(await screen.findByDisplayValue(/\/geteilt\/geheim$/)).toBeInTheDocument();
  expect(requests).toContain('POST /api/files/f1/shares {"expiresInDays":30}');
  await userEvent.click(await screen.findByRole('button', { name: 'Widerrufen' }));
  await vi.waitFor(() => expect(requests).toContain('DELETE /api/files/f1/shares/s1'));
  expect(screen.queryByDisplayValue(/geteilt/)).not.toBeInTheDocument();
});

it('shows a shared model without an account, and a plain message for a bad link', async () => {
  const model = {
    name: 'Halter',
    description: 'Für die Wand',
    format: 'Stl',
    sizeBytes: 2048,
    fileName: 'halter.stl',
    tags: ['Haus'],
    dimensions: { x: 10, y: 20, z: 30 },
    printSettings: { material: 'PETG', layerHeightMm: 0.2 },
    author: 'Eva',
    sourceUrl: 'https://example.org/m/1',
    license: 'CC BY 4.0',
    hasThumbnail: false,
  };
  vi.stubGlobal(
    'fetch',
    vi.fn((path: string) =>
      path === '/api/public/gut' ? reply(model) : reply({ code: 'shareNotFound' }, 404),
    ),
  );
  const view = (token: string) => (
    <MemoryRouter initialEntries={[`/geteilt/${token}`]}>
      <Routes>
        <Route path="/geteilt/:token" element={<SharedPage />} />
      </Routes>
    </MemoryRouter>
  );

  const { unmount } = render(view('gut'));
  expect(await screen.findByRole('heading', { name: 'Halter' })).toBeInTheDocument();
  expect(screen.getByText('CC BY 4.0')).toBeInTheDocument();
  expect(screen.getByRole('link', { name: /halter\.stl herunterladen/ })).toHaveAttribute(
    'href',
    '/api/public/gut/content',
  );
  unmount();

  render(view('falsch'));
  expect(await screen.findByRole('alert')).toHaveTextContent('nicht (mehr) gültig');
});

it('offers tags from the names and hands a picked one on', async () => {
  vi.stubGlobal(
    'fetch',
    vi.fn(() => reply(['Drachen', 'Figuren'])),
  );
  const picked = vi.fn();
  render(<TagSuggestions paths={['Figuren/Drachen/kopf.stl']} exclude={[]} onPick={picked} />);

  await userEvent.click(await screen.findByRole('button', { name: '+ Drachen' }));

  expect(picked).toHaveBeenCalledWith('Drachen');
});

it('makes a QR code that has the quiet border and a dark corner', () => {
  const { path, size } = qrPath('https://example.org/filamente?sorte=1&spule=2');

  expect(size).toBeGreaterThan(21);
  expect(path.startsWith('M2 2h1v1h-1z')).toBe(true);
});

it('prints a label with a code for every chosen spool', async () => {
  vi.stubGlobal(
    'fetch',
    vi.fn(() =>
      reply({
        lowStockGrams: 100,
        filaments: [
          {
            id: 'f1',
            material: 'PLA',
            colorName: 'Rot',
            colorHex: '#f00',
            spools: [
              { id: 'a', manufacturer: 'Prusa', weightGrams: 1000, remainingGrams: 900 },
              { id: 'b', manufacturer: '', weightGrams: 1000, remainingGrams: 100 },
            ],
          },
        ],
      }),
    ),
  );
  render(
    <MemoryRouter>
      <SpoolLabels />
    </MemoryRouter>,
  );

  expect(await screen.findAllByRole('img', { name: 'PLA Rot' })).toHaveLength(2);
  await userEvent.click(screen.getAllByRole('checkbox')[0]);
  expect(screen.getAllByRole('img', { name: 'PLA Rot' })).toHaveLength(1);
  expect(screen.getByRole('button', { name: '1 Etikett drucken' })).toBeEnabled();
});
