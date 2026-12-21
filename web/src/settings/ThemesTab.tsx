import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import {
  applyTheme,
  builtInThemes,
  colorKeys,
  findTheme,
  loadThemes,
  newThemeId,
  parseTheme,
  saveThemes,
  type ColorKey,
  type Theme,
} from '../theme';

/** Appearance: choose a theme, create your own from the colours, share them as text. */
export default function ThemesTab() {
  const { t } = useTranslation();
  const [stored, setStored] = useState(loadThemes);
  const [draft, setDraft] = useState<Theme | null>(null);
  const [importText, setImportText] = useState('');
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');

  const themes = [...builtInThemes, ...stored.custom];
  const active = findTheme(stored);

  function update(next: typeof stored) {
    saveThemes(next);
    setStored(next);
    applyTheme(findTheme(next));
  }

  function choose(theme: Theme) {
    setDraft(null);
    update({ ...stored, active: theme.id });
  }

  function startEdit(theme: Theme) {
    setMessage('');
    setError('');
    setDraft(theme);
  }

  function copyOf(theme: Theme): Theme {
    return {
      ...theme,
      id: newThemeId(),
      name: t('themes.copyName', { name: theme.name }),
      colors: { ...theme.colors },
    };
  }

  function change(next: Theme) {
    setDraft(next);
    applyTheme(next); // live preview
  }

  function cancelEdit() {
    setDraft(null);
    applyTheme(active);
  }

  function saveDraft() {
    if (!draft) return;
    const name = draft.name.trim();
    if (!name) {
      setError(t('themes.nameRequired'));
      return;
    }
    const theme = { ...draft, name };
    const custom = stored.custom.some((c) => c.id === theme.id)
      ? stored.custom.map((c) => (c.id === theme.id ? theme : c))
      : [...stored.custom, theme];
    setError('');
    setDraft(null);
    update({ active: theme.id, custom });
  }

  function remove(theme: Theme) {
    if (!window.confirm(t('themes.confirmDelete', { name: theme.name }))) return;
    update({
      active: stored.active === theme.id ? builtInThemes[0]!.id : stored.active,
      custom: stored.custom.filter((c) => c.id !== theme.id),
    });
  }

  function exportTheme(theme: Theme) {
    const { name, scheme, grid, style, colors } = theme;
    const text = JSON.stringify({ id: theme.id, name, scheme, grid, style, colors }, null, 2);
    const link = document.createElement('a');
    link.href = URL.createObjectURL(new Blob([text], { type: 'application/json' }));
    link.download = `${name.replace(/[^\p{L}\p{N}_-]+/gu, '-')}.theme.json`;
    link.click();
    URL.revokeObjectURL(link.href);
  }

  function importTheme() {
    setMessage('');
    let parsed: Theme | null = null;
    try {
      parsed = parseTheme(JSON.parse(importText));
    } catch {
      parsed = null;
    }
    if (!parsed) {
      setError(t('themes.importInvalid'));
      return;
    }
    setError('');
    setImportText('');
    // A new id each time, so that an import never replaces a theme that already exists.
    const theme = { ...parsed, id: newThemeId() };
    update({ active: theme.id, custom: [...stored.custom, theme] });
    setMessage(t('themes.imported', { name: theme.name }));
  }

  return (
    <>
      <h2>{t('themes.title')}</h2>
      <p>{t('themes.hint')}</p>
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
      {message && <p role="status">{message}</p>}

      <ul className="manage themes">
        {themes.map((theme) => {
          const builtIn = builtInThemes.some((b) => b.id === theme.id);
          return (
            <li key={theme.id} className={theme.id === active.id ? 'chosen' : undefined}>
              <span
                className="swatches"
                aria-hidden="true"
                style={{ background: theme.colors.paper, borderColor: theme.colors.line }}
              >
                {(['ink', 'accent', 'mark'] as ColorKey[]).map((key) => (
                  <i key={key} style={{ background: theme.colors[key] }} />
                ))}
              </span>
              <span>
                {theme.name}
                {theme.id === active.id && <small> · {t('themes.active')}</small>}
                {builtIn && <small> · {t('themes.builtIn')}</small>}
              </span>
              {theme.id !== active.id && (
                <button type="button" onClick={() => choose(theme)}>
                  {t('themes.use')}
                </button>
              )}
              {!builtIn && (
                <button type="button" onClick={() => startEdit(theme)}>
                  {t('common.edit')}
                </button>
              )}
              <button type="button" onClick={() => startEdit(copyOf(theme))}>
                {t('themes.duplicate')}
              </button>
              <button type="button" onClick={() => exportTheme(theme)}>
                {t('themes.export')}
              </button>
              {!builtIn && (
                <button type="button" onClick={() => remove(theme)}>
                  {t('common.delete')}
                </button>
              )}
            </li>
          );
        })}
      </ul>

      {draft && (
        <fieldset className="theme-editor">
          <legend>
            {stored.custom.some((c) => c.id === draft.id)
              ? t('themes.editing')
              : t('themes.creating')}
          </legend>
          <label>
            {t('common.name')}
            <input
              value={draft.name}
              maxLength={60}
              onChange={(e) => change({ ...draft, name: e.target.value })}
            />
          </label>
          <label>
            {t('themes.scheme')}
            <select
              value={draft.scheme}
              onChange={(e) => change({ ...draft, scheme: e.target.value as Theme['scheme'] })}
            >
              <option value="dark">{t('themes.dark')}</option>
              <option value="light">{t('themes.light')}</option>
            </select>
          </label>
          <label className="check">
            <input
              type="checkbox"
              checked={draft.grid}
              onChange={(e) => change({ ...draft, grid: e.target.checked })}
            />
            {t('themes.grid')}
          </label>
          <div className="theme-colors">
            {colorKeys.map((key) => (
              <label key={key}>
                {t(`themes.color.${key}`)}
                <input
                  type="color"
                  value={draft.colors[key]}
                  onChange={(e) =>
                    change({ ...draft, colors: { ...draft.colors, [key]: e.target.value } })
                  }
                />
              </label>
            ))}
          </div>
          <p>
            <button type="button" onClick={saveDraft}>
              {t('common.save')}
            </button>{' '}
            <button type="button" onClick={cancelEdit}>
              {t('common.cancel')}
            </button>
          </p>
        </fieldset>
      )}

      {!draft && (
        <p>
          <button type="button" onClick={() => startEdit(copyOf(active))}>
            {t('themes.create')}
          </button>
        </p>
      )}

      <h3>{t('themes.importTitle')}</h3>
      <label>
        {t('themes.importHint')}
        <textarea
          rows={5}
          value={importText}
          onChange={(e) => setImportText(e.target.value)}
          spellCheck={false}
        />
      </label>
      <p>
        <button type="button" disabled={!importText.trim()} onClick={importTheme}>
          {t('themes.import')}
        </button>
      </p>
      <p>
        <small>{t('themes.storedHere')}</small>
      </p>
    </>
  );
}
