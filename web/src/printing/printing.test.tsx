import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, expect, it, vi } from 'vitest';
import PrintsPage from './PrintsPage';

afterEach(() => vi.unstubAllGlobals());

it('shows a job and books it by hand', async () => {
  const requests: string[] = [];
  const job = {
    id: 'j',
    fileId: 'f',
    projectName: 'Halter',
    status: 'Sliced',
    createdAtUtc: '2026-01-01T10:00:00',
    printTimeSeconds: 3750,
    progressPercent: 0,
    warning: '',
    slots: [
      {
        slot: 1,
        material: 'PLA',
        colorHex: '#ff0000',
        spoolId: null,
        plannedGrams: 12,
        bookedGrams: 0,
      },
    ],
    downloadPath: '/api/slicer/download/t/PL-1.3mf',
  };
  vi.stubGlobal(
    'fetch',
    vi.fn((path: string, init?: RequestInit) => {
      requests.push(`${init?.method ?? 'GET'} ${path} ${(init?.body as string) ?? ''}`.trim());
      const body = path.startsWith('/api/filaments')
        ? { filaments: [], lowStockGrams: 200 }
        : { printerConfigured: false, printerConnected: false, jobs: [job] };
      return Promise.resolve(new Response(JSON.stringify(body), { status: 200 }));
    }),
  );
  render(<PrintsPage />);

  expect(await screen.findByText('Geslict')).toBeInTheDocument();
  expect(screen.getByRole('link', { name: 'In OrcaSlicer öffnen' })).toHaveAttribute(
    'href',
    expect.stringMatching(/^orcaslicer:\/\/open\?file=http.*PL-1\.3mf$/),
  );
  await userEvent.click(screen.getByRole('button', { name: 'Jetzt abbuchen' }));

  await vi.waitFor(() => expect(requests).toContain('POST /api/print-jobs/j/book {"percent":100}'));
});
