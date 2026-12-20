import { createContext, useContext } from 'react';
import type { Localized } from '../i18n/problem';

export interface Entry {
  file: File;
  /** Target folder inside the library, or inside the project. */
  folder: string;
  /** Set for uploads into a project; any file type is accepted there. */
  projectId?: string;
}

export interface Problem {
  entry: Entry;
  kind: 'duplicate' | 'failed';
  message: string;
}

/** An archive that the server unpacks in the background. */
export interface ArchiveProgress {
  id: string;
  name: string;
  state: 'Queued' | 'Running' | 'Completed' | 'Cancelled' | 'Failed';
  target: 'Unknown' | 'Folder' | 'Project';
  targetName: string | null;
  found: number;
  imported: number;
  duplicates: number;
  skipped: number;
  failed: number;
  error: Localized | null;
  entries: { path: string; outcome: string; reason: Localized | null }[];
}

export const archiveActive = (archive: ArchiveProgress) =>
  archive.state === 'Queued' || archive.state === 'Running';

export interface UploadState {
  archives: ArchiveProgress[];
  total: number;
  done: number;
  saved: number;
  running: boolean;
  problems: Problem[];
}

export interface UploadContextValue {
  /** Null while nothing was uploaded since the last dismissal. */
  state: UploadState | null;
  start: (entries: Entry[], maximumMegabytes: number | undefined) => void;
  /** Stores a file that was held back as duplicate. */
  keep: (problem: Problem) => void;
  dismiss: () => void;
}

export const UploadContext = createContext<UploadContextValue>({
  state: null,
  start: () => undefined,
  keep: () => undefined,
  dismiss: () => undefined,
});

export const useUpload = () => useContext(UploadContext);

/** Archives list the files that were not taken over, once they are finished. */
export const hasDetails = (archive: ArchiveProgress) =>
  !archiveActive(archive) && archive.entries.some((e) => e.outcome !== 'Imported');

/** Whether the upload still needs to be shown: running, unpacking, or with something to read. */
export const uploadVisible = (state: UploadState | null) =>
  state !== null &&
  (state.running ||
    state.problems.length > 0 ||
    state.archives.some((a) => archiveActive(a) || a.state === 'Failed' || hasDetails(a)));
