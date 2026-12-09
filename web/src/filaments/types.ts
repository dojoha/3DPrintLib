import i18n from '../i18n';
export type PriceUnit = 'Spool' | 'Gram' | 'HundredGrams' | 'Kilogram';

export interface Spool {
  id: string;
  manufacturer: string;
  productType: string;
  diameterMm: number;
  nozzleTemperature: number | null;
  bedTemperature: number | null;
  weightGrams: number;
  remainingGrams: number;
  priceAmount: number | null;
  priceUnit: PriceUnit;
  pricePerKilogram: number | null;
  purchasedOn: string | null;
  location: string;
  comment: string;
  photoVersion: string | null;
}

export interface Filament {
  id: string;
  material: string;
  colorName: string;
  colorHex: string;
  lowStockGrams: number | null;
  notes: string;
  remainingGrams: number;
  isLow: boolean;
  spools: Spool[];
}

export interface Stock {
  lowStockGrams: number;
  filaments: Filament[];
}

export interface Booking {
  id: string;
  changeGrams: number;
  remainingGrams: number;
  reason: string;
  createdAtUtc: string;
}

export const priceUnits: PriceUnit[] = ['Spool', 'Gram', 'HundredGrams', 'Kilogram'];

export const grams = (value: number) =>
  `${value.toLocaleString(i18n.language, { maximumFractionDigits: 1 })} g`;

const euro = (value: number, digits = 2) =>
  value.toLocaleString(i18n.language, {
    style: 'currency',
    currency: 'EUR',
    maximumFractionDigits: digits,
  });

/** The price converted into every unit, as rows of label and value. */
export function prices(spool: Spool): [string, string][] {
  const perKilogram = spool.pricePerKilogram;
  if (perKilogram === null) return [];
  return [
    [i18n.t('filaments.priceRow.spool'), euro((perKilogram * spool.weightGrams) / 1000)],
    [i18n.t('filaments.priceRow.gram'), euro(perKilogram / 1000, 4)],
    [i18n.t('filaments.priceRow.hundred'), euro(perKilogram / 10)],
    [i18n.t('filaments.priceRow.kilo'), euro(perKilogram)],
  ];
}

/** Materials are grouped regardless of upper and lower case. */
export const materialKey = (filament: Filament) => filament.material.toUpperCase();
