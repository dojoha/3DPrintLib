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
}

export interface JobList {
  printerConfigured: boolean;
  printerConnected: boolean;
  jobs: Job[];
}

export const statusNames: Record<JobStatus, string> = {
  Opened: 'Geöffnet',
  Sliced: 'Geslict',
  Printing: 'Druckt',
  Printed: 'Gedruckt',
  Aborted: 'Abgebrochen',
  NeedsReview: 'Bitte prüfen',
  Reverted: 'Zurückgenommen',
};

/** The addresses that start the slicer on this computer. */
export function openLinks(downloadPath: string) {
  const file = encodeURIComponent(new URL(downloadPath, window.location.origin).href);
  return { orca: `orcaslicer://open?file=${file}`, helper: `printlib://open?file=${file}` };
}
