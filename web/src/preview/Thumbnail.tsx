import { useEffect, useState } from 'react';
import { authorized } from '../api';
import type { ModelFormat } from '../library/types';

/** The static preview image, or a placeholder. Decorative: the name is always shown next to it. */
export default function Thumbnail({
  id,
  version,
  format,
}: {
  id: string;
  version: string | null;
  format?: ModelFormat;
}) {
  const [url, setUrl] = useState<string | null>(null);

  useEffect(() => {
    if (!version || format === 'Gcode' || format === 'Scad') return;
    let objectUrl = '';
    let active = true;
    authorized(`/api/files/${id}/thumbnail?v=${version}`)
      .then(async (response) => {
        if (!response.ok || !active) return;
        objectUrl = URL.createObjectURL(await response.blob());
        setUrl(objectUrl);
      })
      .catch(() => undefined);
    return () => {
      active = false;
      setUrl(null);
      if (objectUrl) URL.revokeObjectURL(objectUrl);
    };
  }, [id, version, format]);

  if (format === 'Gcode') {
    return (
      <span className="thumbnail placeholder" data-testid="printer-icon" aria-hidden="true">
        <PrinterIcon />
      </span>
    );
  }

  if (format === 'Scad') {
    return (
      <span className="thumbnail placeholder" data-testid="scad-icon" aria-hidden="true">
        <OpenScadIcon />
      </span>
    );
  }

  return url ? (
    <img className="thumbnail" src={url} alt="" />
  ) : (
    <span className="thumbnail placeholder" data-testid="placeholder" aria-hidden="true">
      3D
    </span>
  );
}

/** A stylised 3D printer (gantry, nozzle, bed), for files that have no preview image. */
function PrinterIcon() {
  return (
    <svg
      viewBox="0 0 48 48"
      width="60%"
      height="60%"
      fill="none"
      stroke="currentColor"
      strokeWidth="2"
      strokeLinecap="round"
      strokeLinejoin="round"
    >
      <path d="M8 42V8h32v34" />
      <path d="M8 12h32" />
      <path d="M19 12v6h10v-6" />
      <path d="M24 18v4" />
      <path d="M5 42h38" />
      <path d="M14 38h20" />
      <path d="M19 33h10v5" />
    </svg>
  );
}

/**
 * A stylised OpenSCAD logo: a gold cube with a round bore cut out of it (the "difference" the language is built on).
 * The colours are fixed so that the icon is recognised in every theme.
 */
function OpenScadIcon() {
  return (
    <svg viewBox="0 0 48 48" width="62%" height="62%" strokeLinejoin="round" strokeLinecap="round">
      <path d="M24 5 41 14v20L24 43 7 34V14z" fill="#f9d72c" stroke="#5c4a00" strokeWidth="2" />
      <path d="M7 14 24 23 41 14" fill="none" stroke="#5c4a00" strokeWidth="2" />
      <path d="M24 23v20" fill="none" stroke="#5c4a00" strokeWidth="2" />
      <ellipse cx="24" cy="23" rx="7" ry="4" fill="#2f2a1d" stroke="#5c4a00" strokeWidth="2" />
    </svg>
  );
}
