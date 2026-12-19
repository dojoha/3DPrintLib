import { useTranslation } from 'react-i18next';
import { useEffect, useId, useRef, useState } from 'react';
import { api } from '../api';
import TagSuggestions from './TagSuggestions';
import type { Category } from './types';

/** Gives all selected files a category and/or more tags. */
export default function AssignDialog({
  ids,
  paths = [],
  categories,
  tags,
  onClose,
  onDone,
}: {
  ids: string[];
  /** The paths of the files; tags are suggested from them. */
  paths?: string[];
  categories: Category[];
  tags: string[];
  onClose: () => void;
  onDone: (count: number) => void;
}) {
  const dialog = useRef<HTMLDialogElement>(null);
  const { t } = useTranslation();
  const listId = useId();
  const [category, setCategory] = useState('');
  const [tagText, setTagText] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');

  useEffect(() => {
    dialog.current?.showModal?.();
  }, []);

  const addTags = tagText
    .split(',')
    .map((t) => t.trim())
    .filter(Boolean);

  async function assign() {
    setBusy(true);
    setError('');
    try {
      const result = await api<{ files: number }>('POST', '/api/files/assign', {
        ids,
        setCategory: category !== '',
        categoryId: category === '' || category === 'none' ? null : category,
        addTags,
      });
      onDone(result.files);
    } catch (e) {
      setError((e as Error).message);
      setBusy(false);
    }
  }

  return (
    <dialog ref={dialog} aria-labelledby="assign-title" onClose={onClose}>
      <h2 id="assign-title">{t('assign.title')}</h2>
      <p>{t('assign.selected', { count: ids.length })}</p>
      <div className="field">
        <label htmlFor="assign-category">{t('assign.category')}</label>
        <select id="assign-category" value={category} onChange={(e) => setCategory(e.target.value)}>
          <option value="">{t('assign.keep')}</option>
          <option value="none">{t('assign.noCategory')}</option>
          {categories.map((c) => (
            <option key={c.id} value={c.id}>
              {c.name}
            </option>
          ))}
        </select>
        <small>{t('assign.categoryHint')}</small>
      </div>
      <div className="field">
        <label htmlFor="assign-tags">{t('assign.addTags')}</label>
        <input
          id="assign-tags"
          list={listId}
          value={tagText}
          onChange={(e) => setTagText(e.target.value)}
        />
        <datalist id={listId}>
          {tags.map((t) => (
            <option key={t} value={t} />
          ))}
        </datalist>
        <small>{t('assign.tagsHint')}</small>
        <TagSuggestions
          paths={paths}
          exclude={addTags}
          onPick={(tag) =>
            setTagText([tagText.trim().replace(/,$/, ''), tag].filter(Boolean).join(', '))
          }
        />
      </div>
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
      <div className="toolbar">
        <button
          type="button"
          disabled={busy || (category === '' && addTags.length === 0)}
          onClick={() => void assign()}
        >
          {t('assign.submit')}
        </button>
        <button type="button" disabled={busy} onClick={onClose}>
          {t('common.cancel')}
        </button>
      </div>
    </dialog>
  );
}
