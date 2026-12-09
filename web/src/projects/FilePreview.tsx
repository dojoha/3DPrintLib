import { useEffect, useState } from 'react';
import { authorized } from '../api';
import i18n from '../i18n';

const imagePattern = /\.(png|jpe?g|gif|webp)$/i;
const pdfPattern = /\.pdf$/i;
const maximumBytes = 30 * 1024 * 1024;
const size = 400;

export const hasPreview = (name: string, sizeBytes: number) =>
  sizeBytes <= maximumBytes && (imagePattern.test(name) || pdfPattern.test(name));

const extensionOf = (name: string) =>
  name.includes('.')
    ? name.split('.').at(-1)!.slice(0, 4).toUpperCase()
    : i18n.t('projects.noExtension');

function toBlob(canvas: HTMLCanvasElement) {
  return new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, 'image/jpeg', 0.8));
}

/** Draws a small preview of a picture. Large photos are scaled down first. */
async function imagePreview(data: Blob) {
  const bitmap = await createImageBitmap(data);
  const scale = Math.min(1, size / Math.max(bitmap.width, bitmap.height));
  const canvas = document.createElement('canvas');
  canvas.width = Math.max(1, Math.round(bitmap.width * scale));
  canvas.height = Math.max(1, Math.round(bitmap.height * scale));
  canvas.getContext('2d')!.drawImage(bitmap, 0, 0, canvas.width, canvas.height);
  bitmap.close();
  return toBlob(canvas);
}

/** Draws the first page of a PDF; the library is only loaded when a PDF is shown. */
async function pdfPreview(data: Blob) {
  const [pdfjs, worker] = await Promise.all([
    import('pdfjs-dist'),
    import('pdfjs-dist/build/pdf.worker.min.mjs?url'),
  ]);
  pdfjs.GlobalWorkerOptions.workerSrc = worker.default;
  const task = pdfjs.getDocument({ data: new Uint8Array(await data.arrayBuffer()) });
  const document_ = await task.promise;
  try {
    const page = await document_.getPage(1);
    const base = page.getViewport({ scale: 1 });
    const viewport = page.getViewport({ scale: size / Math.max(base.width, base.height) });
    const canvas = document.createElement('canvas');
    canvas.width = Math.round(viewport.width);
    canvas.height = Math.round(viewport.height);
    const context = canvas.getContext('2d')!;
    context.fillStyle = '#fff';
    context.fillRect(0, 0, canvas.width, canvas.height);
    await page.render({ canvas, canvasContext: context, viewport }).promise;
    return await toBlob(canvas);
  } finally {
    await task.destroy();
  }
}

/** The preview of a project file of any type: a picture, the first page of a PDF or the extension. */
export default function FilePreview({
  projectId,
  id,
  name,
  sizeBytes,
}: {
  projectId: string;
  id: string;
  name: string;
  sizeBytes: number;
}) {
  const [url, setUrl] = useState<string | null>(null);
  const wanted = hasPreview(name, sizeBytes);

  useEffect(() => {
    if (!wanted) return;
    let objectUrl = '';
    let active = true;
    authorized(`/api/projects/${projectId}/files/${id}/content`)
      .then(async (response) => {
        if (!response.ok) return;
        const data = await response.blob();
        const preview = await (pdfPattern.test(name) ? pdfPreview(data) : imagePreview(data));
        if (!preview || !active) return;
        objectUrl = URL.createObjectURL(preview);
        setUrl(objectUrl);
      })
      // Without a preview the extension is shown.
      .catch(() => undefined);
    return () => {
      active = false;
      setUrl(null);
      if (objectUrl) URL.revokeObjectURL(objectUrl);
    };
  }, [projectId, id, name, wanted]);

  return url ? (
    <img className="thumbnail" src={url} alt="" />
  ) : (
    <span className="thumbnail placeholder" aria-hidden="true">
      {extensionOf(name)}
    </span>
  );
}
