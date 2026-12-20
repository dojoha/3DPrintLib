import { describeReason, type Localized } from '../i18n/problem';

export type JobStatus =
  'Opened' | 'Sliced' | 'Printing' | 'Printed' | 'Aborted' | 'NeedsReview' | 'Reverted';

export interface Job {
  id: string;
  fileId: string | null;
  projectName: string;
  status: JobStatus;
  createdAtUtc: string;
  printTimeSeconds: number | null;
  progressPercent: number;
  warning: string;
  slots: {
    slot: number;
    material: string;
    colorHex: string;
    spoolId: string | null;
    plannedGrams: number | null;
    bookedGrams: number;
  }[];
  downloadPath: string | null;
  /** Entered by hand; nothing was booked. */
  manual: boolean;
  note: string;
  finishedAtUtc: string | null;
  startedAtUtc: string | null;
  /** Error code of the printer when the print failed. */
  errorCode: number | null;
}

export interface JobList {
  printerConfigured: boolean;
  printerConnected: boolean;
  jobs: Job[];
}

/** The warnings of a job are a JSON list of reasons; older rows hold plain text. */
export function describeWarning(raw: string): string {
  try {
    const list: unknown = JSON.parse(raw);
    if (Array.isArray(list)) return (list as Localized[]).map(describeReason).join(' ');
  } catch {
    // plain text of an older job
  }
  return raw;
}

/** The addresses that start the slicer on this computer. */
export function openLinks(downloadPath: string) {
  const file = encodeURIComponent(new URL(downloadPath, window.location.origin).href);
  return { orca: `orcaslicer://open?file=${file}`, helper: `printlib://open?file=${file}` };
}
