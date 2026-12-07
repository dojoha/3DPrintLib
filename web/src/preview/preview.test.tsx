import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import ModelViewer from './ModelViewer';
import { createViewer } from './scene';
import Thumbnail from './Thumbnail';

// jsdom has no WebGL.
vi.mock('./scene', () => ({ createViewer: vi.fn() }));

const file = { id: '1', name: 'Halter', format: 'Stl' as const, sizeBytes: 1000 };
const fetchMock = vi.fn();

beforeEach(() => {
  vi.stubGlobal('fetch', fetchMock);
  fetchMock.mockResolvedValue(new Response(new ArrayBuffer(8)));
  vi.mocked(createViewer).mockReturnValue({
    setView: vi.fn(),
    zoom: vi.fn(),
    rotate: vi.fn(),
    dispose: vi.fn(),
  });
});

afterEach(() => {
  vi.unstubAllGlobals();
  vi.resetAllMocks();
});

describe('preview', () => {
  it('shows a placeholder while there is no thumbnail', () => {
    render(<Thumbnail id="1" version={null} />);

    expect(screen.getByTestId('placeholder')).toBeInTheDocument();
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it('announces loading and then offers the view controls', async () => {
    render(<ModelViewer file={file} warningMegabytes={50} />);

    expect(screen.getByRole('status')).toHaveTextContent('wird geladen');
    expect(await screen.findByRole('button', { name: 'Oben' })).toBeInTheDocument();
    expect(screen.queryByRole('status')).not.toBeInTheDocument();
  });

  it('reports a model that cannot be displayed', async () => {
    vi.mocked(createViewer).mockImplementation(() => {
      throw new Error('broken');
    });

    render(<ModelViewer file={file} warningMegabytes={50} />);

    // jsdom has no WebGL, which is exactly the reason that should be named.
    expect(await screen.findByRole('alert')).toHaveTextContent('kein WebGL 2');
  });

  it('loads large files only on request', async () => {
    render(<ModelViewer file={{ ...file, sizeBytes: 60 * 1024 * 1024 }} warningMegabytes={50} />);

    expect(fetchMock).not.toHaveBeenCalled();
    await userEvent.click(screen.getByRole('button', { name: 'Trotzdem laden' }));

    expect(await screen.findByRole('button', { name: 'Oben' })).toBeInTheDocument();
  });
});
