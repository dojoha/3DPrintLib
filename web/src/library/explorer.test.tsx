import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, describe, expect, it, vi } from 'vitest';
import SplitPane from '../components/SplitPane';
import FolderTree from './FolderTree';

const sources = [
  { root: 'library', folders: [] },
  { root: 'default', folders: ['Tiere', 'Tiere/Drachen'] },
];

afterEach(() => localStorage.clear());

describe('FolderTree', () => {
  it('opens folders with the keyboard and selects them', async () => {
    const onSelect = vi.fn();
    render(
      <FolderTree sources={sources} selected={{ root: '', folder: '' }} onSelect={onSelect} />,
    );
    expect(screen.queryByRole('treeitem', { name: 'Drachen' })).not.toBeInTheDocument();

    screen.getByRole('treeitem', { name: /Tiere/ }).focus();
    await userEvent.keyboard('{ArrowRight}{ArrowDown}{Enter}');

    expect(onSelect).toHaveBeenCalledWith(
      expect.objectContaining({ root: 'default', folder: 'Tiere/Drachen' }),
    );
  });

  it('shows the way to the selected folder', () => {
    render(
      <FolderTree
        sources={sources}
        selected={{ root: 'default', folder: 'Tiere/Drachen' }}
        onSelect={vi.fn()}
      />,
    );

    expect(screen.getByRole('treeitem', { name: 'Drachen' })).toHaveAttribute(
      'aria-selected',
      'true',
    );
  });
});

describe('SplitPane', () => {
  it('starts at the given width, moves with the arrow keys and remembers it', async () => {
    const pane = () => (
      <SplitPane storageKey="breite" initial={20} side="Baum">
        Dateien
      </SplitPane>
    );
    const { unmount } = render(pane());
    expect(screen.getByRole('separator')).toHaveAttribute('aria-valuenow', '20');

    screen.getByRole('separator').focus();
    await userEvent.keyboard('{ArrowRight}{ArrowRight}');
    unmount();
    render(pane());

    expect(screen.getByRole('separator')).toHaveAttribute('aria-valuenow', '24');
  });
});
