import { useState } from 'react';
import { Field } from '../components/Form';
import { type Filament, priceUnits, type Spool } from './types';

const number = (value: string | undefined) =>
  value === undefined || value === '' ? null : Number(value.replace(',', '.'));

export function filamentData(data: Record<string, string>) {
  return {
    material: data.material,
    colorName: data.colorName,
    colorHex: data.colorHex,
    lowStockGrams: number(data.lowStockGrams),
    notes: data.notes,
  };
}

export function spoolData(data: Record<string, string>) {
  return {
    manufacturer: data.manufacturer,
    productType: data.productType,
    diameterMm: Number(data.diameterMm),
    nozzleTemperature: number(data.nozzleTemperature),
    bedTemperature: number(data.bedTemperature),
    weightGrams: number(data.weightGrams),
    priceAmount: number(data.priceAmount),
    priceUnit: data.priceUnit,
    purchasedOn: data.purchasedOn || null,
    location: data.location,
    comment: data.comment,
  };
}

export function spoolCount(data: Record<string, string>) {
  return {
    spool: spoolData(data),
    count: Number(data.count),
    remainingGrams: number(data.remaining),
  };
}

export function FilamentFields({ filament }: { filament?: Filament }) {
  const [color, setColor] = useState(filament?.colorHex ?? '#1e88e5');
  return (
    <fieldset>
      <legend>Sorte</legend>
      <Field
        label="Material"
        name="material"
        maxLength={50}
        defaultValue={filament?.material}
        list="materials"
      />
      <datalist id="materials">
        {['PLA', 'PETG', 'ABS', 'ASA', 'TPU', 'PA', 'PC'].map((m) => (
          <option key={m} value={m} />
        ))}
      </datalist>
      <Field label="Farbname" name="colorName" maxLength={50} defaultValue={filament?.colorName} />
      <Field
        label="Farbe"
        name="colorHex"
        type="color"
        value={color}
        onChange={(e) => setColor(e.target.value)}
      />
      <Field
        label="Warnschwelle in g (leer = deine Vorgabe)"
        name="lowStockGrams"
        type="number"
        min={0}
        required={false}
        defaultValue={filament?.lowStockGrams ?? ''}
      />
      <label>
        Notizen
        <textarea name="notes" rows={2} defaultValue={filament?.notes} />
      </label>
    </fieldset>
  );
}

export function SpoolFields({ spool, withCount }: { spool?: Spool; withCount?: boolean }) {
  const optional = (
    label: string,
    name: string,
    value: string | number | null | undefined,
    type = 'text',
  ) => (
    <Field
      label={label}
      name={name}
      type={type}
      step={type === 'number' ? 'any' : undefined}
      min={type === 'number' ? 0 : undefined}
      required={false}
      defaultValue={value ?? ''}
    />
  );
  return (
    <fieldset>
      <legend>Spule</legend>
      {withCount && (
        <Field label="Anzahl Spulen" name="count" type="number" min={1} max={50} defaultValue={1} />
      )}
      {optional('Hersteller', 'manufacturer', spool?.manufacturer)}
      {optional('Typ (z. B. Matt, Silk, PLA+)', 'productType', spool?.productType)}
      <label>
        Durchmesser
        <select name="diameterMm" defaultValue={String(spool?.diameterMm ?? 1.75)}>
          <option value="1.75">1,75 mm</option>
          <option value="2.85">2,85 mm</option>
        </select>
      </label>
      <Field
        label="Spulengewicht in g (nur Filament)"
        name="weightGrams"
        type="number"
        step="any"
        min={1}
        defaultValue={spool?.weightGrams ?? 1000}
      />
      {withCount && optional('Restgewicht in g (leer = volle Spule)', 'remaining', null, 'number')}
      {optional('Drucktemperatur in °C', 'nozzleTemperature', spool?.nozzleTemperature, 'number')}
      {optional('Betttemperatur in °C', 'bedTemperature', spool?.bedTemperature, 'number')}
      {optional('Preis in Euro', 'priceAmount', spool?.priceAmount, 'number')}
      <label>
        Preis gilt
        <select name="priceUnit" defaultValue={spool?.priceUnit ?? 'Spool'}>
          {Object.entries(priceUnits).map(([value, text]) => (
            <option key={value} value={value}>
              {text}
            </option>
          ))}
        </select>
      </label>
      {optional('Kaufdatum', 'purchasedOn', spool?.purchasedOn, 'date')}
      {optional('Lagerort', 'location', spool?.location)}
      <label>
        Kommentar
        <textarea name="comment" rows={2} defaultValue={spool?.comment} />
      </label>
    </fieldset>
  );
}
