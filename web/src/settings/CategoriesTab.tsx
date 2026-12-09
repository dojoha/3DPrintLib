import { useTranslation } from 'react-i18next';
import { useCallback, useEffect, useState } from 'react';
import { api } from '../api';
import { Field, Form } from '../components/Form';
import type { Category } from '../library/types';

export default function CategoriesTab() {
  const { t } = useTranslation();
  const [categories, setCategories] = useState<Category[]>([]);
  const [error, setError] = useState('');

  const load = useCallback(
    () =>
      api<Category[]>('GET', '/api/library/categories')
        .then(setCategories)
        .catch((e: Error) => setError(e.message)),
    [],
  );
  useEffect(() => void load(), [load]);

  async function remove(category: Category) {
    if (!window.confirm(t('categories.confirmDelete', { name: category.name }))) {
      return;
    }
    try {
      await api('DELETE', `/api/library/categories/${category.id}`);
      setError('');
    } catch (e) {
      setError((e as Error).message);
    }
    await load();
  }

  return (
    <>
      <h2>{t('categories.title')}</h2>
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
      {categories.length === 0 && <p>{t('categories.none')}</p>}
      <ul className="manage">
        {categories.map((category) => (
          <li key={category.id}>
            <span>{category.name}</span>
            <button type="button" onClick={() => void remove(category)}>
              {t('common.delete')}
            </button>
          </li>
        ))}
      </ul>
      <Form
        submitLabel={t('categories.create')}
        onSubmit={async (data, form) => {
          await api('POST', '/api/library/categories', data);
          form.reset();
          await load();
        }}
      >
        <Field label={t('categories.name')} name="name" maxLength={100} />
      </Form>
    </>
  );
}
