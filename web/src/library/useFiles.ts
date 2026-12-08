import { type Dispatch, type SetStateAction, useCallback, useEffect, useState } from 'react';
import { api } from '../api';
import type { LibraryFile } from './types';

export const batchSize = 50;

/** Where the library was left, so that coming back from a file shows the same place. */
export const lastView = { search: '', pages: 1, scroll: 0, windowScroll: 0 };

/** The files of a query, loaded batch by batch. */
export function useFiles(query: string, revision: number, initialPages: number) {
  const key = `${query}#${revision}`;
  const [wanted, setWanted] = useState({ query, pages: initialPages });
  const [loaded, setLoaded] = useState({
    key: '',
    items: [] as LibraryFile[],
    total: 0,
    pages: 0,
  });
  const [error, setError] = useState('');
  const [attempt, setAttempt] = useState(0);
  const pages = wanted.query === query ? wanted.pages : 1;
  const have = loaded.key === key ? loaded.pages : 0;

  useEffect(() => {
    if (have >= pages) return;
    let active = true;
    // A short delay for a new query, so that typing does not send one request per key.
    const timer = setTimeout(
      () => {
        api<{ items: LibraryFile[]; total: number }>(
          'GET',
          `/api/files?${query}${query && '&'}pageSize=${batchSize}&page=${have + 1}`,
        )
          .then((result) => {
            if (!active) return;
            setLoaded((current) => {
              const before = have ? current.items : [];
              const known = new Set(before.map((f) => f.id));
              return {
                key,
                items: [...before, ...result.items.filter((f) => !known.has(f.id))],
                total: result.total,
                // Nothing left: do not ask again.
                pages: result.items.length ? have + 1 : pages,
              };
            });
            setError('');
          })
          .catch((e: Error) => active && setError(e.message));
      },
      have ? 0 : 250,
    );
    return () => {
      active = false;
      clearTimeout(timer);
    };
  }, [query, key, pages, have, attempt]);

  const loadMore = useCallback(() => {
    // Also retries a batch that failed.
    setAttempt((a) => a + 1);
    if (have >= pages) setWanted({ query, pages: have + 1 });
  }, [query, pages, have]);

  const setFiles: Dispatch<SetStateAction<LibraryFile[]>> = useCallback(
    (next) =>
      setLoaded((current) => ({
        ...current,
        items: typeof next === 'function' ? next(current.items) : next,
      })),
    [],
  );

  return {
    files: loaded.items,
    total: loaded.total,
    loadedPages: have,
    hasMore: have > 0 && loaded.items.length < loaded.total,
    loadMore,
    setFiles,
    error,
  };
}
