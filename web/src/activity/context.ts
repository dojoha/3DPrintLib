import { createContext, useContext } from 'react';
import type { PrinterEvent } from '../printing/notify';

export interface Activity {
  import: {
    id: string;
    cancelRequested: boolean;
    dryRun: boolean;
    state: 'Queued' | 'Running';
    found: number;
    imported: number;
    duplicates: number;
    skipped: number;
    failed: number;
  } | null;
  pendingThumbnails: number;
  printer?: {
    state: string;
    jobName: string;
    percent: number;
    remainingMinutes: number | null;
  } | null;
  printerEvent?: PrinterEvent | null;
}

export interface ActivityState {
  activity: Activity | null;
  /** Counts up whenever the background work changed something in the library. */
  changes: number;
}

export const ActivityContext = createContext<ActivityState>({ activity: null, changes: 0 });

export const useActivity = () => useContext(ActivityContext);

export const activityVisible = (activity: Activity | null) =>
  activity !== null &&
  (activity.import !== null || activity.pendingThumbnails > 0 || !!activity.printer);
