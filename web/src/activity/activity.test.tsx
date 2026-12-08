import { render, screen } from '@testing-library/react';
import { expect, it } from 'vitest';
import { ActivityBar } from './ActivityProvider';

it('shows the progress of the background work', () => {
  const job = {
    dryRun: false,
    state: 'Running' as const,
    found: 200,
    imported: 40,
    duplicates: 5,
    skipped: 5,
    failed: 0,
  };
  render(<ActivityBar activity={{ import: job, pendingThumbnails: 1234 }} />);

  expect(screen.getByRole('status')).toHaveTextContent('Import: 50 von 200 (25 %)');
  expect(screen.getByRole('status')).toHaveTextContent('Vorschaubilder: noch 1.234');
});

it('stays away while there is nothing to do', () => {
  render(<ActivityBar activity={{ import: null, pendingThumbnails: 0 }} />);

  expect(screen.queryByRole('status')).not.toBeInTheDocument();
});
