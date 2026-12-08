import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router';
import { afterEach, expect, it, vi } from 'vitest';
import FilamentsPage from './FilamentsPage';

const stock = {
  lowStockGrams: 200,
  filaments: [
    {
      id: 'f',
      material: 'PLA',
      colorName: 'Schwarz',
      colorHex: '#000000',
      notes: '',
      remainingGrams: 100,
      isLow: true,
      spools: [
        {
          id: 's',
          manufacturer: 'Muster',
          productType: 'Matt',
          diameterMm: 1.75,
          weightGrams: 1000,
          remainingGrams: 100,
          nozzleTemperature: null,
          bedTemperature: null,
          pricePerKilogram: 20,
          location: '',
          comment: '',
          photoVersion: null,
          purchasedOn: null,
        },
      ],
    },
  ],
};

afterEach(() => vi.unstubAllGlobals());

it('warns about low stock and asks to delete an emptied spool', async () => {
  const requests: string[] = [];
  vi.stubGlobal(
    'fetch',
    vi.fn((path: string, init?: RequestInit) => {
      requests.push(`${init?.method ?? 'GET'} ${path}`);
      return Promise.resolve(new Response(JSON.stringify(stock), { status: 200 }));
    }),
  );
  const confirm = vi.fn().mockReturnValue(true);
  vi.stubGlobal('confirm', confirm);
  render(
    <MemoryRouter>
      <FilamentsPage />
    </MemoryRouter>,
  );
  expect(await screen.findByText('Wenig Bestand: PLA Schwarz')).toBeInTheDocument();

  // Cards show material and type, colour and rest.
  const card = screen.getByRole('link', { name: /Schwarz/ });
  expect(card).toHaveTextContent('PLA / Matt');
  expect(card).toHaveTextContent('100 g');
  await userEvent.click(screen.getByRole('treeitem', { name: 'Schwarz' }));
  expect(screen.getByRole('table', { name: 'Kosten' })).toHaveTextContent('100 g2,00');
  expect(screen.queryByRole('table', { name: 'Temperatur' })).not.toBeInTheDocument();
  await userEvent.click(screen.getByRole('button', { name: 'Menü für Spule 1' }));
  await userEvent.click(screen.getByRole('menuitem', { name: 'Rest ändern' }));
  await userEvent.clear(screen.getByLabelText('Neues Restgewicht in g'));
  await userEvent.type(screen.getByLabelText('Neues Restgewicht in g'), '0');
  await userEvent.click(screen.getByRole('button', { name: 'Speichern' }));

  await vi.waitFor(() => expect(requests).toContain('DELETE /api/filaments/spools/s'));
  expect(confirm).toHaveBeenCalledWith('Die Spule ist leer. Soll sie gelöscht werden?');
});
