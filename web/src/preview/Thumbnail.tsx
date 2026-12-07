import { useEffect, useState } from 'react';
import { authorized } from '../api';

/** The static preview image, or a placeholder. Decorative: the name is always shown next to it. */
export default function Thumbnail({ id, version }: { id: string; version: string | null }) {
  const [url, setUrl] = useState<string | null>(null);

  useEffect(() => {
    if (!version) return;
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
  }, [id, version]);

  return url ? (
    <img className="thumbnail" src={url} alt="" />
  ) : (
    <span className="thumbnail placeholder" data-testid="placeholder" aria-hidden="true">
      3D
    </span>
  );
}
