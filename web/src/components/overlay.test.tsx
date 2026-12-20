import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, it } from 'vitest';
import { ActivityContext, type Activity } from '../activity/context';
import ProgressOverlay from './ProgressOverlay';

const running: Activity = {
  pendingThumbnails: 0,
  import: {
    id: 'j1',
    cancelRequested: false,
    dryRun: false,
    state: 'Running',
    found: 10,
    imported: 4,
    duplicates: 0,
    skipped: 0,
    failed: 0,
  },
};

const show = (activity: Activity | null) => (
  <ActivityContext.Provider value={{ activity, changes: 0 }}>
    <ProgressOverlay />
  </ActivityContext.Provider>
);

it('appears with running work, can be folded, and disappears when it is done', async () => {
  const { rerender } = render(show(null));
  expect(screen.queryByRole('complementary')).not.toBeInTheDocument();

  rerender(show(running));
  const toggle = screen.getByRole('button', { name: /Fortschritt/ });
  expect(toggle).toHaveAttribute('aria-expanded', 'true');
  expect(screen.getByRole('button', { name: 'Abbrechen' })).toBeVisible();

  await userEvent.click(toggle);
  expect(toggle).toHaveAttribute('aria-expanded', 'false');
  expect(screen.queryByRole('button', { name: 'Abbrechen' })).not.toBeInTheDocument();
  await userEvent.click(toggle);
  expect(screen.getByRole('button', { name: 'Abbrechen' })).toBeVisible();

  rerender(show({ import: null, pendingThumbnails: 0 }));
  expect(screen.queryByRole('complementary')).not.toBeInTheDocument();
});

it('shows a running print of the printer and hides when it is over', () => {
  const printing: Activity = {
    import: null,
    pendingThumbnails: 0,
    printer: { state: 'RUNNING', jobName: 'PL-0A1B2C3D_Halter', percent: 42, remainingMinutes: 75 },
  };
  const { rerender } = render(show(printing));

  expect(screen.getByText(/Drucker: Halter/)).toBeInTheDocument();
  expect(screen.getByText(/42 %/)).toBeInTheDocument();
  expect(screen.getByText(/noch 1 h 15 min/)).toBeInTheDocument();

  rerender(show({ import: null, pendingThumbnails: 0, printer: null }));
  expect(screen.queryByRole('complementary')).not.toBeInTheDocument();
});
