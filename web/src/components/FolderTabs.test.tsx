import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { expect, it } from 'vitest';
import FolderTabs from './FolderTabs';

const tabs = [
  { id: 'a', label: 'Erste', content: <input aria-label="Feld A" /> },
  { id: 'b', label: 'Zweite', content: <p>Inhalt B</p> },
  { id: 'c', label: 'Dritte', content: <p>Inhalt C</p> },
];

it('shows one page at a time and keeps the others mounted', async () => {
  render(<FolderTabs label="Register" tabs={tabs} />);
  await userEvent.type(screen.getByLabelText('Feld A'), 'abc');

  await userEvent.click(screen.getByRole('tab', { name: 'Zweite' }));

  expect(screen.getByRole('tab', { name: 'Zweite' })).toHaveAttribute('aria-selected', 'true');
  expect(screen.getByText('Inhalt B')).toBeVisible();
  expect(screen.getByLabelText('Feld A')).not.toBeVisible();

  await userEvent.click(screen.getByRole('tab', { name: 'Erste' }));
  expect(screen.getByLabelText('Feld A')).toHaveValue('abc');
});

it('moves between the tabs with the arrow keys', async () => {
  render(<FolderTabs label="Register" tabs={tabs} />);
  screen.getByRole('tab', { name: 'Erste' }).focus();

  await userEvent.keyboard('{ArrowRight}{ArrowRight}');
  expect(screen.getByRole('tab', { name: 'Dritte' })).toHaveFocus();
  await userEvent.keyboard('{ArrowRight}');
  expect(screen.getByRole('tab', { name: 'Erste' })).toHaveFocus();
  await userEvent.keyboard('{End}');
  expect(screen.getByRole('tab', { name: 'Dritte' })).toHaveAttribute('aria-selected', 'true');
});
