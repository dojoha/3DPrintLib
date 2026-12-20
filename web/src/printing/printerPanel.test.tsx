import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import type { Filament } from '../filaments/types';
import PrinterPanel from './PrinterPanel';
import { formatError, suggestSpool } from './printerStatus';

beforeEach(() => localStorage.clear());
afterEach(() => vi.unstubAllGlobals());

const filament = (id: string, color: string, hex: string, remaining: number): Filament => ({
  id,
  material: 'PLA',
  colorName: color,
  colorHex: hex,
  lowStockGrams: null,
  notes: '',
  remainingGrams: remaining,
  isLow: false,
  spools: [
    {
      id: `s-${id}`,
      manufacturer: '',
      productType: '',
      diameterMm: 1.75,
      nozzleTemperature: null,
      bedTemperature: null,
      weightGrams: 1000,
      remainingGrams: remaining,
      priceAmount: null,
      priceUnit: 'Spool',
      pricePerKilogram: null,
      purchasedOn: null,
      location: '',
      comment: '',
      photoVersion: null,
    },
  ],
});

const stock = [filament('red', 'Rot', '#ff0000', 800), filament('blue', 'Blau', '#0000ff', 500)];

it('picks the spool of the nearest colour and writes error codes like the documentation', () => {
  const tray = { slot: 1, material: 'pla', colorHex: '#f01010', remainPercent: 40, active: false };

  expect(suggestSpool(tray, stock)?.spool.id).toBe('s-red');
  expect(suggestSpool({ ...tray, material: 'PETG' }, stock)).toBeNull();
  expect(formatError(83902476)).toBe('0500_400C');
});

it('shows the live status and adjusts a spool to the fill level of the printer', async () => {
  const requests: string[] = [];
  vi.stubGlobal(
    'fetch',
    vi.fn((path: string, init?: RequestInit) => {
      requests.push(`${init?.method ?? 'GET'} ${path} ${(init?.body as string) ?? ''}`.trim());
      const body =
        path === '/api/printer/status'
          ? {
              configured: true,
              connected: true,
              status: {
                gcodeState: 'RUNNING',
                jobName: 'PL-0A1B2C3D_Halter',
                percent: 42,
                remainingMinutes: 75,
                layer: 10,
                totalLayers: 200,
                nozzleTemperature: 219.8,
                nozzleTarget: 220,
                bedTemperature: 60,
                bedTarget: 60,
                speedLevel: 2,
                wifiSignal: '-48dBm',
                errorCode: 0,
                trays: [
                  {
                    slot: 1,
                    material: 'PLA',
                    colorHex: '#ff0000',
                    remainPercent: 55,
                    active: true,
                  },
                ],
              },
            }
          : {};
      return Promise.resolve(new Response(JSON.stringify(body), { status: 200 }));
    }),
  );
  const changed = vi.fn();
  render(<PrinterPanel stock={stock} onChanged={changed} />);

  expect(await screen.findByText('Druckt')).toBeInTheDocument();
  expect(screen.getByText(/Halter/)).toBeInTheDocument();
  expect(screen.getByText(/noch 1 h 15 min/)).toBeInTheDocument();
  expect(screen.getByText(/Schicht 10 von 200/)).toBeInTheDocument();
  expect(screen.getByText(/219,8 °C/)).toBeInTheDocument();
  const row = screen.getByText(/1: PLA/).closest('tr')!;
  expect(within(row).getByLabelText('Spule für Slot 1')).toHaveValue('s-red');

  await userEvent.click(within(row).getByRole('button', { name: 'Bestand angleichen' }));
  await vi.waitFor(() =>
    expect(requests.some((r) => r.startsWith('POST /api/filaments/spools/s-red/correction'))).toBe(
      true,
    ),
  );
  expect(requests.find((r) => r.includes('correction'))).toContain('"remainingGrams":550');
  expect(changed).toHaveBeenCalled();
});

it('shows nothing while the printer is not connected', async () => {
  vi.stubGlobal(
    'fetch',
    vi.fn(() =>
      Promise.resolve(
        new Response(JSON.stringify({ configured: true, connected: false, status: null })),
      ),
    ),
  );
  const { container } = render(<PrinterPanel stock={[]} onChanged={() => undefined} />);
  await vi.waitFor(() => expect(fetch).toHaveBeenCalled());
  expect(container).toBeEmptyDOMElement();
});
