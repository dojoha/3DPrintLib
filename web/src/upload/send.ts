import { authorized, failure } from '../api';
import type { LibraryFile } from '../library/types';
import { describeProblem } from '../preview/problem';
import { createThumbnail } from '../preview/thumbnails';
import type { Entry } from './context';

export type Outcome =
  { kind: 'saved'; message: string } | { kind: 'duplicate' | 'failed'; message: string };

/** Sends one file. Never throws; the outcome says what happened. */
export async function send(
  entry: Entry,
  allowDuplicate: boolean,
  maximumMegabytes: number | undefined,
): Promise<Outcome> {
  try {
    if (maximumMegabytes && entry.file.size > maximumMegabytes * 1024 * 1024) {
      return { kind: 'failed', message: `größer als ${maximumMegabytes} MB` };
    }
    const form = new FormData();
    form.set('file', entry.file);
    form.set('folder', entry.folder);
    form.set('allowDuplicate', String(allowDuplicate));
    const response = await authorized('/api/files', { method: 'POST', body: form });
    if (response.status === 409) {
      const body = (await response.clone().json()) as { duplicates?: { path: string }[] };
      if (body.duplicates) {
        const paths = body.duplicates.map((d) => d.path).join(', ');
        return { kind: 'duplicate', message: `gleicher Inhalt wie ${paths}` };
      }
    }
    if (!response.ok) throw await failure(response);
    const { file } = (await response.json()) as { file: LibraryFile };
    // A missing thumbnail is created now; if that fails, the detail page tries again.
    if (!file.thumbnailVersion) {
      try {
        await createThumbnail(file);
      } catch (error) {
        return { kind: 'saved', message: `ohne Vorschaubild: ${describeProblem(error)}` };
      }
    }
    return { kind: 'saved', message: 'gespeichert' };
  } catch (error) {
    return { kind: 'failed', message: (error as Error).message };
  }
}
