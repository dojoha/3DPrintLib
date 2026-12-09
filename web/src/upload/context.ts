import { createContext, useContext } from 'react';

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

export interface UploadState {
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
