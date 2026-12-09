import { useTranslation } from 'react-i18next';
import { Link } from 'react-router';
import SpoolRoll from './SpoolRoll';
import { CardPhoto } from './SpoolPhoto';
import { type Filament, grams, materialKey } from './types';

/** One filament like a model in the library: picture, material and type, colour, rest. */
export default function FilamentCard({ filament }: { filament: Filament }) {
  const { t } = useTranslation();
  const photo = filament.spools.find((s) => s.photoVersion);
  const types = [...new Set(filament.spools.map((s) => s.productType).filter(Boolean))];
  const weight = filament.spools.reduce((sum, s) => sum + s.weightGrams, 0);
  const search = new URLSearchParams({ material: materialKey(filament), sorte: filament.id });

  return (
    <li>
      <Link to={{ search: search.toString() }}>
        {photo ? (
          <CardPhoto id={photo.id} version={photo.photoVersion!} />
        ) : (
          <SpoolRoll
            color={filament.colorHex}
            fill={weight ? filament.remainingGrams / weight : 0}
          />
        )}
        <span>
          <strong>{[filament.material, types.join(', ')].filter(Boolean).join(' / ')}</strong>
          <span className="color-line">
            <span
              className="swatch small"
              style={{ background: filament.colorHex }}
              aria-hidden="true"
            />
            {filament.colorName}
          </span>
          <small>
            {t('filaments.remaining', { grams: grams(filament.remainingGrams) })}
            {filament.isLow && <span className="warning"> · {t('filaments.lowStock')}</span>}
          </small>
        </span>
      </Link>
    </li>
  );
}
