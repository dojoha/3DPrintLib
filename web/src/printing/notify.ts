import i18n from '../i18n';
import { jobTitle } from './printerStatus';

export interface PrinterEvent {
  kind: 'Finished' | 'Failed' | 'Paused';
  jobName: string;
  errorCode: number;
  atUtc: string;
}

/** Shows the browser message for the end of a print, if the user allowed messages. */
export function showPrinterEvent(event: PrinterEvent) {
  if (typeof Notification === 'undefined' || Notification.permission !== 'granted') return;
  new Notification(i18n.t(`printing.event.${event.kind}`), { body: jobTitle(event.jobName) });
}
