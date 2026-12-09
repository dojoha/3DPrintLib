import { useTranslation } from 'react-i18next';
import { useState } from 'react';
import { formatNumber } from '../i18n/format';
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
  const { t } = useTranslation();
  const [color, setColor] = useState(filament?.colorHex ?? '#1e88e5');
  return (
    <fieldset>
      <legend>{t('fields.filament')}</legend>
      <Field
        label={t('fields.material')}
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
      <Field
        label={t('fields.colorName')}
        name="colorName"
        maxLength={50}
        defaultValue={filament?.colorName}
      />
      <Field
        label={t('fields.color')}
        name="colorHex"
        type="color"
        value={color}
        onChange={(e) => setColor(e.target.value)}
      />
      <Field
        label={t('fields.threshold')}
        name="lowStockGrams"
        type="number"
        min={0}
        required={false}
        defaultValue={filament?.lowStockGrams ?? ''}
      />
      <label>
        {t('fields.notes')}
        <textarea name="notes" rows={2} defaultValue={filament?.notes} />
      </label>
    </fieldset>
  );
}

export function SpoolFields({ spool, withCount }: { spool?: Spool; withCount?: boolean }) {
  const { t } = useTranslation();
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
      <legend>{t('fields.spool')}</legend>
      {withCount && (
        <Field
          label={t('fields.count')}
          name="count"
          type="number"
          min={1}
          max={50}
          defaultValue={1}
        />
      )}
      {optional(t('fields.manufacturer'), 'manufacturer', spool?.manufacturer)}
      {optional(t('fields.productType'), 'productType', spool?.productType)}
      <label>
        {t('fields.diameter')}
        <select name="diameterMm" defaultValue={String(spool?.diameterMm ?? 1.75)}>
          <option value="1.75">{formatNumber(1.75)} mm</option>
          <option value="2.85">{formatNumber(2.85)} mm</option>
        </select>
      </label>
      <Field
        label={t('fields.weight')}
        name="weightGrams"
        type="number"
        step="any"
        min={1}
        defaultValue={spool?.weightGrams ?? 1000}
      />
      {withCount && optional(t('fields.remaining'), 'remaining', null, 'number')}
      {optional(t('fields.nozzleTemp'), 'nozzleTemperature', spool?.nozzleTemperature, 'number')}
      {optional(t('fields.bedTemp'), 'bedTemperature', spool?.bedTemperature, 'number')}
      {optional(t('fields.price'), 'priceAmount', spool?.priceAmount, 'number')}
      <label>
        {t('fields.priceUnit')}
        <select name="priceUnit" defaultValue={spool?.priceUnit ?? 'Spool'}>
          {priceUnits.map((value) => (
            <option key={value} value={value}>
              {t(`filaments.priceUnit.${value}`)}
            </option>
          ))}
        </select>
      </label>
      {optional(t('fields.purchasedOn'), 'purchasedOn', spool?.purchasedOn, 'date')}
      {optional(t('fields.location'), 'location', spool?.location)}
      <label>
        {t('fields.comment')}
        <textarea name="comment" rows={2} defaultValue={spool?.comment} />
      </label>
    </fieldset>
  );
}
