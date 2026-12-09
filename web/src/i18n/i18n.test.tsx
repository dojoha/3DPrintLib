import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { useTranslation } from 'react-i18next';
import { afterEach, expect, it, vi } from 'vitest';
import { failure } from '../api';
import LanguageSelect from '../components/LanguageSelect';
import de from './locales/de.json';
import en from './locales/en.json';
import i18n, { setLanguage } from './index';
import { describeReason, translateCode } from './problem';

afterEach(async () => {
  await setLanguage('de');
  localStorage.clear();
  vi.unstubAllGlobals();
});

/** All keys of a language file as "a.b.c". */
const keys = (tree: object, prefix = ''): string[] =>
  Object.entries(tree).flatMap(([key, value]) =>
    typeof value === 'object' ? keys(value as object, `${prefix}${key}.`) : [`${prefix}${key}`],
  );

/** The {{names}} of a text. */
const placeholders = (text: string) => [...text.matchAll(/\{\{(\w+)/g)].map((m) => m[1]).sort();

const get = (tree: object, path: string) =>
  path
    .split('.')
    .reduce<unknown>((node, key) => (node as Record<string, unknown>)[key], tree) as string;

it('has every text in every language, with the same values', () => {
  expect(keys(en).sort()).toEqual(keys(de).sort());
  for (const key of keys(de)) {
    expect(placeholders(get(en, key)), key).toEqual(placeholders(get(de, key)));
  }
});

it('switches the language of the interface and remembers it', async () => {
  function Title() {
    const { t } = useTranslation();
    return <h1>{t('nav.library')}</h1>;
  }
  render(
    <>
      <LanguageSelect />
      <Title />
    </>,
  );
  expect(screen.getByRole('heading')).toHaveTextContent('Bibliothek');

  await userEvent.selectOptions(screen.getByLabelText('Sprache'), 'en');

  expect(screen.getByRole('heading')).toHaveTextContent('Library');
  expect(localStorage.getItem('language')).toBe('en');
  expect(document.documentElement.lang).toBe('en');
});

it('translates the codes of the server, including nested reasons', async () => {
  expect(translateCode('selectionSize', { max: 500 })).toBe('Bitte 1 bis 500 Dateien auswählen.');
  const reason = { code: 'stlInvalid', args: {} };
  expect(describeReason({ code: 'modelInvalid', args: { name: 'a.stl', reason } })).toBe(
    'a.stl: Keine gültige oder eine abgeschnittene STL-Datei.',
  );
  await i18n.changeLanguage('en');
  expect(translateCode('selectionSize', { max: 500 })).toBe('Please select 1 to 500 files.');
  expect(translateCode('unknownCode')).toBeNull();
});

it('shows the translated reason of a failed request and falls back to the text of the server', async () => {
  const problem = (body: object) => new Response(JSON.stringify(body), { status: 404 });

  const known = await failure(
    problem({ detail: 'Projekt nicht gefunden.', code: 'projectNotFound' }),
  );
  expect(known.message).toBe('Projekt nicht gefunden.');
  await i18n.changeLanguage('en');
  const english = await failure(
    problem({ detail: 'Projekt nicht gefunden.', code: 'projectNotFound' }),
  );
  expect(english.message).toBe('Project not found.');

  const unknown = await failure(
    problem({ detail: 'Irgendwas ist schiefgelaufen.', code: 'newCode' }),
  );
  expect(unknown.message).toBe('Irgendwas ist schiefgelaufen.');
});
