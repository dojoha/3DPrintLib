import { type Dispatch, type SetStateAction, useCallback, useEffect, useState } from 'react';
import { api } from '../api';
import type { LibraryFile } from './types';

export const batchSize = 50;

/** Where the library was left, so that coming back from a file shows the same place. */
export const lastView = { search: '', pages: 1, scroll: 0, windowScroll: 0 };

/** The files of a query, loaded batch by batch. */
export function useFiles(query: string, revision: number, initialPages: number, changes = 0) {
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

  // Background work changed the library: fetch what is shown again, without moving the list.
  const [seen, setSeen] = useState(changes);
  useEffect(() => {
    if (changes === seen || have === 0) return;
    let active = true;
    const size = 200;
    const requests = Array.from({ length: Math.ceil((have * batchSize) / size) }, (_, i) =>
      api<{ items: LibraryFile[]; total: number }>(
        'GET',
        `/api/files?${query}${query && '&'}pageSize=${size}&page=${i + 1}`,
      ),
    );
    Promise.all(requests)
      .then((results) => {
        if (!active) return;
        const items = results.flatMap((r) => r.items).slice(0, have * batchSize);
        setLoaded((current) =>
          current.key === key ? { ...current, items, total: results[0].total } : current,
        );
        setSeen(changes);
      })
      // The next change tries again.
      .catch(() => undefined);
    return () => {
      active = false;
    };
  }, [changes, seen, query, key, have]);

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
