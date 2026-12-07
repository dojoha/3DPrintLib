import { authorized, failure } from '../api';
import type { LibraryFile } from '../library/types';

// One at a time: parsing and WebGL contexts are expensive.
let queue: Promise<unknown> = Promise.resolve();
// One attempt per file and page load, however many views ask for it.
const attempts = new Map<string, Promise<string>>();

/** Renders the missing thumbnail in the browser and hands it to the server. */
export function createThumbnail(file: Pick<LibraryFile, 'id' | 'format'>): Promise<string> {
  const known = attempts.get(file.id);
  if (known) return known;
  const task = queue.then(async () => {
    const content = await authorized(`/api/files/${file.id}/content`);
    if (!content.ok) throw await failure(content);
    // three.js is only loaded when it is needed.
    const { renderThumbnail } = await import('./scene');
    const png = await renderThumbnail(await content.arrayBuffer(), file.format);
    const saved = await authorized(`/api/files/${file.id}/thumbnail`, {
      method: 'PUT',
      headers: { 'Content-Type': 'image/png' },
      body: png,
    });
    if (!saved.ok) throw await failure(saved);
    return ((await saved.json()) as { version: string }).version;
  });
  queue = task.catch(() => undefined);
  attempts.set(file.id, task);
  return task;
}
