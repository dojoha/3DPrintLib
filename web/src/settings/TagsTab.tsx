import { useCallback, useEffect, useState } from 'react';
import { api } from '../api';

interface TagUsage {
  name: string;
  files: number;
}

export default function TagsTab() {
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
    if (exists && !window.confirm(`Den Tag "${target}" gibt es schon. Beide zusammenführen?`)) {
      return;
    }
    void change(() => api('PUT', '/api/library/tags', { name: tag.name, newName: target }));
  }

  function remove(tag: TagUsage) {
    const question =
      tag.files > 0
        ? `Tag "${tag.name}" von ${tag.files} Dateien entfernen und löschen?`
        : `Tag "${tag.name}" löschen?`;
    if (window.confirm(question)) {
      void change(() => api('DELETE', `/api/library/tags?name=${encodeURIComponent(tag.name)}`));
    }
  }

  return (
    <>
      <h2>Tags</h2>
      <p>
        Tags entstehen beim Bearbeiten einer Datei. Hier kannst du sie umbenennen oder löschen.
        Heißt der neue Name wie ein anderer Tag, werden beide zusammengeführt.
      </p>
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
      {tags.length === 0 && <p>Noch keine Tags.</p>}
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
                  Neuer Name für {tag.name}
                  <input
                    value={newName}
                    maxLength={50}
                    required
                    ref={(element) => element?.focus()}
                    onChange={(e) => setNewName(e.target.value)}
                  />
                </label>
                <button type="submit">Speichern</button>
                <button type="button" onClick={() => setEditing(null)}>
                  Abbrechen
                </button>
              </form>
            ) : (
              <>
                <span>
                  {tag.name} <small>({tag.files} Dateien)</small>
                </span>
                <button
                  type="button"
                  onClick={() => {
                    setEditing(tag.name);
                    setNewName(tag.name);
                  }}
                >
                  Umbenennen
                </button>
                <button type="button" onClick={() => remove(tag)}>
                  Löschen
                </button>
              </>
            )}
          </li>
        ))}
      </ul>
    </>
  );
}
