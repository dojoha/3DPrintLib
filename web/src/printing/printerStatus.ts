import type { Filament, Spool } from '../filaments/types';

export interface AmsTray {
  slot: number;
  material: string;
  colorHex: string;
  remainPercent: number | null;
  active: boolean;
}

export interface PrinterStatus {
  gcodeState: string;
  jobName: string;
  percent: number;
  remainingMinutes: number | null;
  layer: number | null;
  totalLayers: number | null;
  nozzleTemperature: number | null;
  nozzleTarget: number | null;
  bedTemperature: number | null;
  bedTarget: number | null;
  speedLevel: number | null;
  wifiSignal: string;
  errorCode: number;
  trays: AmsTray[];
}

export interface PrinterStatusResponse {
  configured: boolean;
  connected: boolean;
  status: PrinterStatus | null;
}

/** The error code as the documentation of the printer writes it, for example "0500_400C". */
export const formatError = (code: number) => {
  const hex = code.toString(16).toUpperCase().padStart(8, '0');
  return `${hex.slice(0, 4)}_${hex.slice(4)}`;
};

/** The job name without the code that the lib puts in front of it. */
export const jobTitle = (name: string) => name.replace(/^PL-[0-9A-Fa-f]+_/, '') || name;

export const minutesText = (minutes: number) => {
  const hours = Math.floor(minutes / 60);
  return hours > 0 ? `${hours} h ${minutes % 60} min` : `${minutes} min`;
};

const rgb = (hex: string) => {
  const value = /^#?([0-9a-f]{6})$/i.exec(hex)?.[1];
  if (!value) return null;
  const n = parseInt(value, 16);
  return [(n >> 16) & 255, (n >> 8) & 255, n & 255] as const;
};

const distance = (a: string, b: string) => {
  const x = rgb(a);
  const y = rgb(b);
  if (!x || !y) return 1000;
  return Math.hypot(x[0] - y[0], x[1] - y[1], x[2] - y[2]);
};

export interface SpoolChoice {
  filament: Filament;
  spool: Spool;
}

/** The spool that fits a tray best: same material, nearest colour, the one already begun first. */
export function suggestSpool(tray: AmsTray, filaments: Filament[]): SpoolChoice | null {
  const choices = filaments
    .filter((f) => f.material.toLowerCase() === tray.material.toLowerCase())
    .flatMap((filament) =>
      filament.spools
        .filter((spool) => spool.remainingGrams > 0)
        .map((spool) => ({ filament, spool })),
    );
  choices.sort(
    (a, b) =>
      Math.round(distance(tray.colorHex, a.filament.colorHex) / 20) -
        Math.round(distance(tray.colorHex, b.filament.colorHex) / 20) ||
      a.spool.remainingGrams - b.spool.remainingGrams,
  );
  return choices[0] ?? null;
}

const storageKey = 'amsSpools';

/** Which spool the user put into which slot; kept in this browser. */
export function loadAssignments(): Record<string, string> {
  try {
    const raw: unknown = JSON.parse(localStorage.getItem(storageKey) ?? '{}');
    return typeof raw === 'object' && raw !== null ? (raw as Record<string, string>) : {};
  } catch {
    return {};
  }
}

export function saveAssignments(value: Record<string, string>) {
  localStorage.setItem(storageKey, JSON.stringify(value));
}
