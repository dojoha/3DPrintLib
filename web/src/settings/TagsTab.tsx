import { useTranslation } from 'react-i18next';
import { useCallback, useEffect, useState } from 'react';
import { api } from '../api';

interface TagUsage {
  name: string;
  files: number;
}

export default function TagsTab() {
  const { t } = useTranslation();
  const [tags, setTags] = useState<TagUsage[]>([]);
  const [editing, setEditing] = useState<string | null>(null);
  const [newName, setNewName] = useState('');
  const [error, setError] = useState('');

  const load = useCallback(
    () =>
      api<TagUsage[]>('GET', '/api/library/tags/usage')
        .then(setTags)
        .catch((e: Error) => setError(e.message)),
    [],
  );
  useEffect(() => void load(), [load]);

  async function change(action: () => Promise<unknown>) {
    try {
      await action();
      setError('');
      setEditing(null);
    } catch (e) {
      setError((e as Error).message);
    }
    await load();
  }

  function rename(tag: TagUsage) {
    const target = newName.trim();
    const exists = tags.some(
      (t) => t.name.toLowerCase() === target.toLowerCase() && t.name !== tag.name,
    );
    if (exists && !window.confirm(t('tags.confirmMerge', { name: target }))) {
      return;
    }
    void change(() => api('PUT', '/api/library/tags', { name: tag.name, newName: target }));
  }

  function remove(tag: TagUsage) {
    const question =
      tag.files > 0
        ? t('tags.confirmRemoveUsed', { name: tag.name, count: tag.files })
        : t('tags.confirmRemove', { name: tag.name });
    if (window.confirm(question)) {
      void change(() => api('DELETE', `/api/library/tags?name=${encodeURIComponent(tag.name)}`));
    }
  }

  return (
    <>
      <h2>{t('tags.title')}</h2>
      <p>{t('tags.intro')}</p>
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
      {tags.length === 0 && <p>{t('tags.none')}</p>}
      <ul className="manage">
        {tags.map((tag) => (
          <li key={tag.name}>
            {editing === tag.name ? (
              <form
                onSubmit={(e) => {
                  e.preventDefault();
                  rename(tag);
                }}
              >
                <label>
                  {t('tags.newNameFor', { name: tag.name })}
                  <input
                    value={newName}
                    maxLength={50}
                    required
                    ref={(element) => element?.focus()}
                    onChange={(e) => setNewName(e.target.value)}
                  />
                </label>
                <button type="submit">{t('common.save')}</button>
                <button type="button" onClick={() => setEditing(null)}>
                  {t('common.cancel')}
                </button>
              </form>
            ) : (
              <>
                <span>
                  {tag.name} <small>{t('tags.files', { count: tag.files })}</small>
                </span>
                <button
                  type="button"
                  onClick={() => {
                    setEditing(tag.name);
                    setNewName(tag.name);
                  }}
                >
                  {t('tags.rename')}
                </button>
                <button type="button" onClick={() => remove(tag)}>
                  {t('common.delete')}
                </button>
              </>
            )}
          </li>
        ))}
      </ul>
    </>
  );
}
