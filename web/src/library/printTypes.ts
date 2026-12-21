import { formatNumber } from '../i18n/format';

/** A filament of a print as the client sends it (grams and length of one piece). */
export interface UsageLine {
  slot: number;
  material: string;
  colorHex: string;
  spoolId: string | null;
  perCopyGrams: number;
  perCopyMillimetres: number;
  extraGrams: number;
  perCopyCost: number | null;
  deviates: boolean;
}

/** A filament of a print as the server lists it, with what was booked. */
export interface UsageLineView extends UsageLine {
  id: string;
  totalGrams: number;
  bookedGrams: number;
  cost: number | null;
}

export interface PrintEntry {
  id: string;
  status: 'Printed' | 'Aborted';
  createdAtUtc: string;
  finishedAtUtc: string | null;
  note: string;
  source: 'Manual' | 'Printer';
  fileId: string | null;
  name: string;
  copies: number;
  wastePercent: number;
  printTimeSeconds: number | null;
  totalGrams: number;
  totalCost: number | null;
  lines: UsageLineView[];
}

export const toRequest = (line: UsageLine | UsageLineView): UsageLine => ({
  slot: line.slot,
  material: line.material,
  colorHex: line.colorHex,
  spoolId: line.spoolId,
  perCopyGrams: line.perCopyGrams,
  perCopyMillimetres: line.perCopyMillimetres,
  extraGrams: line.extraGrams,
  perCopyCost: line.perCopyCost,
  deviates: line.deviates,
});

export const newLine = (slot: number): UsageLine => ({
  slot,
  material: '',
  colorHex: '',
  spoolId: null,
  perCopyGrams: 0,
  perCopyMillimetres: 0,
  extraGrams: 0,
  perCopyCost: null,
  deviates: false,
});

export const money = (value: number) =>
  formatNumber(value, { minimumFractionDigits: 2, maximumFractionDigits: 2 });

export const gramsText = (value: number) =>
  `${formatNumber(value, { maximumFractionDigits: 1 })} g`;

export function duration(seconds: number) {
  const minutes = Math.round(seconds / 60);
  return minutes >= 60 ? `${Math.floor(minutes / 60)} h ${minutes % 60} min` : `${minutes} min`;
}
