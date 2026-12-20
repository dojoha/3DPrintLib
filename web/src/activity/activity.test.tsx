import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, expect, it, vi } from 'vitest';
import ActivityProvider, { ActivityBar } from './ActivityProvider';

afterEach(() => {
  vi.unstubAllGlobals();
  vi.useRealTimers();
});

const job = {
  id: 'j1',
  cancelRequested: false,
  dryRun: false,
  state: 'Running' as const,
  found: 200,
  imported: 40,
  duplicates: 5,
  skipped: 5,
  failed: 0,
};

it('shows the progress of the background work', () => {
  render(<ActivityBar activity={{ import: job, pendingThumbnails: 1234 }} />);

  expect(screen.getByRole('status')).toHaveTextContent('Import: 50 von 200 (25 %)');
  expect(screen.getByRole('status')).toHaveTextContent('Vorschaubilder: noch 1.234');
});

it('stays away while there is nothing to do', () => {
  render(<ActivityBar activity={{ import: null, pendingThumbnails: 0 }} />);

  expect(screen.queryByRole('status')).not.toBeInTheDocument();
});

it('stops a running import from any page and shows that it is stopping', async () => {
  const requests: string[] = [];
  vi.stubGlobal(
    'fetch',
    vi.fn((path: string, init?: RequestInit) => {
      requests.push(`${init?.method ?? 'GET'} ${path}`);
      return Promise.resolve(new Response(null, { status: 204 }));
    }),
  );
  render(<ActivityBar activity={{ import: job, pendingThumbnails: 0 }} />);

  await userEvent.click(screen.getByRole('button', { name: 'Abbrechen' }));

  expect(requests).toEqual(['DELETE /api/import/jobs/j1']);
  expect(screen.getByRole('status')).toHaveTextContent('wird abgebrochen');
  expect(screen.queryByRole('button', { name: 'Abbrechen' })).not.toBeInTheDocument();
});

it('tells about the end of a print once, but not about one from before the page was opened', async () => {
  const shown: string[] = [];
  class FakeNotification {
    static permission = 'granted';
    constructor(title: string, options?: { body?: string }) {
      shown.push(`${title}: ${options?.body}`);
    }
  }
  vi.stubGlobal('Notification', FakeNotification);
  let event = {
    kind: 'Finished',
    jobName: 'PL-1_Alt',
    errorCode: 0,
    atUtc: '2026-01-01T10:00:00Z',
  };
  vi.useFakeTimers({ shouldAdvanceTime: true });
  vi.stubGlobal(
    'fetch',
    vi.fn(() =>
      Promise.resolve(
        new Response(JSON.stringify({ import: null, pendingThumbnails: 0, printerEvent: event })),
      ),
    ),
  );
  render(
    <ActivityProvider>
      <p>seite</p>
    </ActivityProvider>,
  );
  await vi.waitFor(() => expect(fetch).toHaveBeenCalledTimes(1));
  expect(shown).toEqual([]);

  event = { kind: 'Failed', jobName: 'PL-2_Halter', errorCode: 0, atUtc: '2026-01-01T12:00:00Z' };
  await vi.advanceTimersByTimeAsync(4100);
  await vi.waitFor(() => expect(shown).toEqual(['Druck fehlgeschlagen: Halter']));
  await vi.advanceTimersByTimeAsync(4100);
  expect(shown).toHaveLength(1);
  vi.useRealTimers();
});
