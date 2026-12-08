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

export const priceUnits: Record<PriceUnit, string> = {
  Spool: 'je Spule',
  Gram: 'je g',
  HundredGrams: 'je 100 g',
  Kilogram: 'je 1000 g',
};

export const grams = (value: number) =>
  `${value.toLocaleString('de-DE', { maximumFractionDigits: 1 })} g`;

const euro = (value: number, digits = 2) =>
  value.toLocaleString('de-DE', {
    style: 'currency',
    currency: 'EUR',
    maximumFractionDigits: digits,
  });

/** The price converted into every unit. */
export function prices(spool: Spool) {
  const perKilogram = spool.pricePerKilogram;
  if (perKilogram === null) return null;
  return [
    `${euro((perKilogram * spool.weightGrams) / 1000)} je Spule`,
    `${euro(perKilogram / 1000, 4)} je g`,
    `${euro(perKilogram / 10)} je 100 g`,
    `${euro(perKilogram)} je 1000 g`,
  ].join(' · ');
}

/** Materials are grouped regardless of upper and lower case. */
export const materialKey = (filament: Filament) => filament.material.toUpperCase();
