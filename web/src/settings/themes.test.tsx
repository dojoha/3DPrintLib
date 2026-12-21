import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, expect, it } from 'vitest';
import { applyTheme, loadThemes, parseTheme, builtInThemes } from '../theme';
import ThemesTab from './ThemesTab';

beforeEach(() => localStorage.clear());
afterEach(() => {
  document.documentElement.removeAttribute('style');
  document.documentElement.removeAttribute('data-grid');
  document.documentElement.removeAttribute('data-style');
});

it('applies a built-in theme at once and remembers it', async () => {
  render(<ThemesTab />);
  const row = screen.getByText('Graphit').closest('li')!;
  await userEvent.click(row.querySelector('button')!);

  expect(document.documentElement.style.getPropertyValue('--paper')).toBe('#1f2124');
  expect(document.documentElement.dataset.grid).toBe('off');
  expect(loadThemes().active).toBe('graphite');
});

it('creates an own theme from a copy and deletes it again', async () => {
  render(<ThemesTab />);
  await userEvent.click(screen.getByRole('button', { name: 'Eigenes Theme anlegen' }));
  const name = screen.getByLabelText('Name');
  await userEvent.clear(name);
  await userEvent.type(name, 'Mein Look');
  await userEvent.click(screen.getByRole('button', { name: 'Speichern' }));

  expect(loadThemes().custom.map((t) => t.name)).toEqual(['Mein Look']);
  expect(loadThemes().active).toBe(loadThemes().custom[0]!.id);

  window.confirm = () => true;
  const row = screen.getByText('Mein Look').closest('li')!;
  await userEvent.click(row.querySelector('button:last-of-type')!);
  expect(loadThemes().custom).toEqual([]);
  expect(loadThemes().active).toBe('blueprint');
});

it('imports only complete themes', async () => {
  render(<ThemesTab />);
  const text = screen.getByLabelText('Exportierten Theme-Text hier einfügen');
  await userEvent.click(text);
  await userEvent.paste('{"name":"x"}');
  await userEvent.click(screen.getByRole('button', { name: 'Importieren' }));
  expect(await screen.findByRole('alert')).toHaveTextContent('kein gültiges Theme');

  expect(
    parseTheme({ ...builtInThemes[1], colors: { ...builtInThemes[1]!.colors, ink: 'red' } }),
  ).toBeNull();
  expect(parseTheme(builtInThemes[1])?.name).toBe('Tageslicht');
});

it('sets the workstation style only for themes that ask for it', () => {
  const cde = builtInThemes.find((theme) => theme.style === 'cde')!;
  applyTheme(cde);
  expect(document.documentElement.dataset.style).toBe('cde');
  expect(parseTheme(cde)?.style).toBe('cde');
  applyTheme(builtInThemes[0]!);
  expect(document.documentElement.dataset.style).toBeUndefined();
});
