import { useEffect, useState } from 'react';
import { authorized } from './api';

const maximumEdge = 1280;

/** Scales a camera picture down, so that only a small JPEG is uploaded. */
export async function toJpeg(file: File, failed: string): Promise<Blob> {
  const image = await createImageBitmap(file);
  const scale = Math.min(1, maximumEdge / Math.max(image.width, image.height));
  const canvas = document.createElement('canvas');
  canvas.width = Math.round(image.width * scale);
  canvas.height = Math.round(image.height * scale);
  canvas.getContext('2d')!.drawImage(image, 0, 0, canvas.width, canvas.height);
  const blob = await new Promise<Blob | null>((resolve) =>
    canvas.toBlob(resolve, 'image/jpeg', 0.85),
  );
  if (!blob) throw new Error(failed);
  return blob;
}

/** A picture needs the access token, so it is loaded by hand. Empty until it has arrived. */
export function useAuthorizedImage(path: string) {
  const [url, setUrl] = useState('');

  useEffect(() => {
    let objectUrl = '';
    let active = true;
    authorized(path)
      .then(async (response) => {
        if (!response.ok || !active) return;
        objectUrl = URL.createObjectURL(await response.blob());
        setUrl(objectUrl);
      })
      .catch(() => undefined);
    return () => {
      active = false;
      if (objectUrl) URL.revokeObjectURL(objectUrl);
    };
  }, [path]);

  return url;
}
