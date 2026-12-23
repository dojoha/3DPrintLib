import { render, screen } from '@testing-library/react';
import { expect, it } from 'vitest';
import Thumbnail from './Thumbnail';

it('shows the OpenSCAD icon instead of a preview', () => {
  render(<Thumbnail id="f1" version="v1" format="Scad" />);

  expect(screen.getByTestId('scad-icon')).toBeInTheDocument();
});
