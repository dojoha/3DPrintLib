import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api } from '../api';

/** Tags from the folder and file names; a click hands the tag on. */
export default function TagSuggestions({
  paths,
  exclude,
  onPick,
}: {
  paths: string[];
  exclude: string[];
  onPick: (tag: string) => void;
}) {
  const { t } = useTranslation();
  const [tags, setTags] = useState<string[]>([]);
  const key = JSON.stringify([paths, exclude]);

  useEffect(() => {
    let current = true;
    const [p, e] = JSON.parse(key) as [string[], string[]];
    api<string[]>('POST', '/api/library/tag-suggestions', { paths: p, exclude: e })
      .then((list) => current && setTags(list))
      .catch(() => current && setTags([]));
    return () => {
      current = false;
    };
  }, [key]);

  if (tags.length === 0) return null;
  return (
    <p className="suggestions">
      <small>{t('tags.suggestions')}</small>{' '}
      {tags.map((tag) => (
        <button key={tag} type="button" className="chip" onClick={() => onPick(tag)}>
          + {tag}
        </button>
      ))}
    </p>
  );
}
