import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import ImageViewer from './ImageViewer';

beforeEach(() => {
  URL.createObjectURL = vi.fn(() => 'blob:picture');
  URL.revokeObjectURL = vi.fn();
  vi.stubGlobal(
    'fetch',
    vi.fn(() => Promise.resolve(new Response(new Blob(['x'], { type: 'image/png' })))),
  );
});
afterEach(() => vi.unstubAllGlobals());

it('zooms, shows the original size and closes', async () => {
  const onClose = vi.fn();
  render(<ImageViewer path="/api/x" name="Bild.png" onClose={onClose} />);

  const image = await screen.findByRole('img', { name: 'Bild.png' });
  Object.defineProperty(image, 'naturalWidth', { value: 800 });
  Object.defineProperty(image, 'naturalHeight', { value: 600 });
  image.dispatchEvent(new Event('load'));

  await userEvent.click(screen.getByRole('button', { name: 'Originalgröße' }));
  expect(screen.getByLabelText('Zoomstufe')).toHaveTextContent('100 %');
  await userEvent.click(screen.getByRole('button', { name: 'Vergrößern' }));
  expect(screen.getByLabelText('Zoomstufe')).toHaveTextContent('150 %');
  expect(image).toHaveStyle({ width: '1200px', height: '900px' });
  await userEvent.click(screen.getByRole('button', { name: 'Verkleinern' }));
  await userEvent.click(screen.getByRole('button', { name: 'Verkleinern' }));
  expect(screen.getByLabelText('Zoomstufe')).toHaveTextContent('75 %');
  await userEvent.click(screen.getByRole('button', { name: 'Einpassen' }));
  expect(image).toHaveClass('fit');

  expect(screen.getByRole('button', { name: 'Herunterladen' })).toBeEnabled();
  await userEvent.click(screen.getByRole('button', { name: 'Schließen' }));
  expect(onClose).toHaveBeenCalled();
});
