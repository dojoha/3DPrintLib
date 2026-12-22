import { useTranslation } from 'react-i18next';
import { useRef } from 'react';
import { api, authorized, failure } from '../api';

interface ImportResult {
  created: number;
  skipped: number;
  failed: string[];
}

/** Downloads a file of the API (with the session) under the given name. */
async function download(path: string, fileName: string) {
  const response = await authorized(path);
  if (!response.ok) throw await failure(response);
  const url = URL.createObjectURL(await response.blob());
  const anchor = document.createElement('a');
  anchor.href = url;
  anchor.download = fileName;
  anchor.click();
  URL.revokeObjectURL(url);
}

async function toBase64(file: File) {
  const bytes = new Uint8Array(await file.arrayBuffer());
  let binary = '';
  for (let i = 0; i < bytes.length; i += 0x8000) {
    binary += String.fromCharCode(...bytes.subarray(i, i + 0x8000));
  }
  return btoa(binary);
}

interface Props {
  /** The filament whose preset is exported; without it all filaments are. */
  filamentId?: string;
  onMessage: (text: string) => void;
  onError: (text: string) => void;
  onImported: () => Promise<void>;
}

/** Export of the filaments as OrcaSlicer presets, and import of presets exported there. */
export default function OrcaTransfer({ filamentId, onMessage, onError, onImported }: Props) {
  const { t } = useTranslation();
  const input = useRef<HTMLInputElement>(null);

  async function exportPresets() {
    try {
      await (filamentId
        ? download(`/api/filaments/${filamentId}/orca`, 'filament.json')
        : download('/api/filaments/orca', 'printlib-filaments.zip'));
    } catch (e) {
      onError((e as Error).message);
    }
  }

  async function importPresets(files: FileList | null) {
    if (!files?.length) return;
    try {
      const chosen = [...files];
      const isArchive = (file: File) => file.name.toLowerCase().endsWith('.zip');
      const presets = await Promise.all(chosen.filter((f) => !isArchive(f)).map((f) => f.text()));
      const archives = await Promise.all(chosen.filter(isArchive).map(toBase64));
      const result = await api<ImportResult>('POST', '/api/filaments/orca', { presets, archives });
      onMessage(
        t('filaments.orcaImported', {
          created: result.created,
          skipped: result.skipped,
          failed: result.failed.length,
        }),
      );
      await onImported();
    } catch (e) {
      onError((e as Error).message);
    } finally {
      if (input.current) input.current.value = '';
    }
  }

  return (
    <>
      <button type="button" onClick={() => void exportPresets()}>
        {filamentId ? t('filaments.orcaExportOne') : t('filaments.orcaExportAll')}
      </button>
      {!filamentId && (
        <>
          <button type="button" onClick={() => input.current?.click()}>
            {t('filaments.orcaImport')}
          </button>
          <input
            ref={input}
            type="file"
            accept=".json,.zip,application/json,application/zip"
            multiple
            hidden
            aria-label={t('filaments.orcaImport')}
            onChange={(e) => void importPresets(e.target.files)}
          />
        </>
      )}
    </>
  );
}
