import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, expect, it, vi } from 'vitest';
import OrcaTransfer from './OrcaTransfer';

afterEach(() => vi.unstubAllGlobals());

it('sends the chosen preset files and reports the result', async () => {
  const requests: string[] = [];
  vi.stubGlobal(
    'fetch',
    vi.fn((path: string, init?: RequestInit) => {
      requests.push(`${init?.method ?? 'GET'} ${path} ${(init?.body as string) ?? ''}`.trim());
      return Promise.resolve(
        new Response(JSON.stringify({ created: 1, skipped: 0, failed: [] }), { status: 200 }),
      );
    }),
  );
  const onMessage = vi.fn();
  const onImported = vi.fn(() => Promise.resolve());
  render(<OrcaTransfer onMessage={onMessage} onError={vi.fn()} onImported={onImported} />);

  const file = new File(['{"name":"PETG","filament_type":["PETG"]}'], 'PETG.json', {
    type: 'application/json',
  });
  await userEvent.upload(screen.getByLabelText('Aus OrcaSlicer importieren'), file);

  await vi.waitFor(() => expect(onImported).toHaveBeenCalled());
  expect(requests).toEqual([
    'POST /api/filaments/orca {"presets":["{\\"name\\":\\"PETG\\",\\"filament_type\\":[\\"PETG\\"]}"],"archives":[]}',
  ]);
  expect(onMessage).toHaveBeenCalledWith('Fertig: 1 angelegt, 0 gab es schon, 0 nicht lesbar.');
});
