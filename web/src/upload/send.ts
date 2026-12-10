import { authorized, failure } from '../api';
import type { LibraryFile } from '../library/types';
import { describeProblem } from '../preview/problem';
import { createThumbnail } from '../preview/thumbnails';
import i18n from '../i18n';
import { describeReason, type Localized } from '../i18n/problem';
import type { ArchiveProgress, Entry } from './context';

export type Outcome =
  | { kind: 'saved'; message: string }
  | { kind: 'duplicate' | 'failed'; message: string }
  | { kind: 'archive'; message: string; job: ArchiveProgress };

export const isArchive = (name: string) => /\.(zip|rar|7z)$/i.test(name);

/** Dropped folders can hand out names with their path; only the plain name is sent. `folder` carries the path. */
const plainName = (file: File) => file.name.split(/[\\/]/).pop() ?? file.name;

/** Sends a file into a project. Models get their preview image like in the library. */
async function sendToProject(entry: Entry, projectId: string): Promise<Outcome> {
  const form = new FormData();
  form.set('file', entry.file, plainName(entry.file));
  form.set('folder', entry.folder);
  const response = await authorized(`/api/projects/${projectId}/files`, {
    method: 'POST',
    body: form,
  });
  if (!response.ok) throw await failure(response);
  const { model, warning } = (await response.json()) as {
    model: LibraryFile | null;
    warning: Localized | null;
  };
  if (warning) return { kind: 'saved', message: describeReason(warning) };
  if (model && !model.thumbnailVersion) {
    try {
      await createThumbnail(model);
    } catch (error) {
      return {
        kind: 'saved',
        message: i18n.t('upload.noThumbnail', { reason: describeProblem(error) }),
      };
    }
  }
  return { kind: 'saved', message: i18n.t('upload.saved') };
}

/** The server only stores the archive and unpacks it in the background; the answer is the job. */
async function sendArchive(entry: Entry): Promise<Outcome> {
  const form = new FormData();
  form.set('file', entry.file, plainName(entry.file));
  const response = await authorized('/api/archives', { method: 'POST', body: form });
  if (!response.ok) throw await failure(response);
  return { kind: 'archive', message: '', job: (await response.json()) as ArchiveProgress };
}

/** Sends one file. Never throws; the outcome says what happened. */
export async function send(
  entry: Entry,
  allowDuplicate: boolean,
  maximumMegabytes: number | undefined,
): Promise<Outcome> {
  try {
    if (entry.projectId) return await sendToProject(entry, entry.projectId);
    if (isArchive(entry.file.name)) return await sendArchive(entry);
    if (maximumMegabytes && entry.file.size > maximumMegabytes * 1024 * 1024) {
      return { kind: 'failed', message: i18n.t('upload.tooLarge', { max: maximumMegabytes }) };
    }
    const form = new FormData();
    form.set('file', entry.file, plainName(entry.file));
    form.set('folder', entry.folder);
    form.set('allowDuplicate', String(allowDuplicate));
    const response = await authorized('/api/files', { method: 'POST', body: form });
    if (response.status === 409) {
      const body = (await response.clone().json()) as { duplicates?: { path: string }[] };
      if (body.duplicates) {
        const paths = body.duplicates.map((d) => d.path).join(', ');
        return { kind: 'duplicate', message: i18n.t('upload.duplicateOf', { paths }) };
      }
    }
    if (!response.ok) throw await failure(response);
    const { file } = (await response.json()) as { file: LibraryFile };
    // A missing thumbnail is created now; if that fails, the detail page tries again.
    if (!file.thumbnailVersion) {
      try {
        await createThumbnail(file);
      } catch (error) {
        return {
          kind: 'saved',
          message: i18n.t('upload.noThumbnail', { reason: describeProblem(error) }),
        };
      }
    }
    return { kind: 'saved', message: i18n.t('upload.saved') };
  } catch (error) {
    return { kind: 'failed', message: (error as Error).message };
  }
}
