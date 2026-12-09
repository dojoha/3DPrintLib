import { useCallback, useEffect, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router';
import { api, authorized, failure } from '../api';
import { Field, Form } from '../components/Form';
import ModelViewer from '../preview/ModelViewer';
import { lastView } from './useFiles';
import { parseLinks } from './links';
import { readableText } from './readableText';
import OpenInOrca from '../printing/OpenInOrca';
import { describeProblem } from '../preview/problem';
import Thumbnail from '../preview/Thumbnail';
import { createThumbnail } from '../preview/thumbnails';
import {
  type Category,
  type FileDetail,
  formatNames,
  formatSize,
  type LibraryConfig,
  statusNames,
} from './types';

const text = (value: string | number | null) => (value === null ? '' : String(value));
const number = (value: string) => (value.trim() === '' ? null : Number(value.replace(',', '.')));

export default function FilePage() {
  const { id } = useParams();
  const navigate = useNavigate();
  const [detail, setDetail] = useState<FileDetail | null>(null);
  const [categories, setCategories] = useState<Category[]>([]);
  const [config, setConfig] = useState<LibraryConfig | null>(null);
  const [error, setError] = useState('');

  const show = useCallback((next: FileDetail) => setDetail(next), []);

  useEffect(() => {
    Promise.all([
      api<FileDetail>('GET', `/api/files/${id}`),
      api<Category[]>('GET', '/api/library/categories'),
      api<LibraryConfig>('GET', '/api/library/config'),
    ])
      .then(([d, c, limits]) => {
        show(d);
        setCategories(c);
        setConfig(limits);
      })
      .catch((e: Error) => setError(e.message));
  }, [id, show]);

  if (!detail) {
    return error ? <p role="alert">{error}</p> : <p role="status">Wird geladen …</p>;
  }

  const { file, printSettings: settings } = detail;
  const folder = file.path.split('/').slice(0, -1).join('/');
  const fileName = file.path.split('/').at(-1)!;

  // Files without a preview image get one as soon as the model is shown.
  function addThumbnail() {
    if (file.thumbnailVersion) return;
    createThumbnail(file)
      .then((version) =>
        setDetail((current) =>
          current ? { ...current, file: { ...current.file, thumbnailVersion: version } } : current,
        ),
      )
      .catch((e: unknown) => setError(`Kein Vorschaubild: ${describeProblem(e)}`));
  }

  async function download() {
    const response = await authorized(`/api/files/${file.id}/content`);
    if (!response.ok) {
      setError((await failure(response)).message);
      return;
    }
    const url = URL.createObjectURL(await response.blob());
    const anchor = document.createElement('a');
    anchor.href = url;
    anchor.download = fileName;
    anchor.click();
    URL.revokeObjectURL(url);
  }

  async function remove(deleteFile: boolean) {
    const question = deleteFile
      ? `"${file.name}" und die Datei ${file.path} endgültig löschen?`
      : `Eintrag "${file.name}" entfernen? Die Datei bleibt liegen.`;
    if (!window.confirm(question)) return;
    try {
      await api('DELETE', `/api/files/${file.id}?deleteFile=${deleteFile}`);
      await navigate('/');
    } catch (e) {
      setError((e as Error).message);
    }
  }

  return (
    <>
      <p>
        <Link to={{ pathname: '/', search: lastView.search }}>← Zur Bibliothek</Link>
      </p>
      <h1>{file.name}</h1>
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
      <div className="model-layout">
        <div>
          {config && (
            <ModelViewer
              file={file}
              warningMegabytes={config.previewWarningMegabytes}
              onReady={addThumbnail}
            />
          )}
        </div>
        <section aria-labelledby="properties">
          <h2 id="properties">Eigenschaften</h2>
          <Thumbnail id={file.id} version={file.thumbnailVersion} />
          <dl>
            {detail.project ? (
              <>
                <dt>Projekt</dt>
                <dd>
                  <Link to="/projekte">{detail.project.projectName}</Link> /{' '}
                  {[detail.project.folder, detail.project.fileName].filter(Boolean).join('/')}
                </dd>
              </>
            ) : (
              <>
                <dt>Pfad</dt>
                <dd>{file.path}</dd>
              </>
            )}
            <dt>Typ und Größe</dt>
            <dd>
              {formatNames[file.format]}, {formatSize(file.sizeBytes)}
            </dd>
            <dt>Status</dt>
            <dd>{statusNames[file.status]}</dd>
            <dt>Dreiecke</dt>
            <dd>{detail.triangleCount.toLocaleString('de-DE')}</dd>
            {detail.dimensions && (
              <>
                <dt>Abmessungen (mm)</dt>
                <dd>
                  {detail.dimensions.x} × {detail.dimensions.y} × {detail.dimensions.z}
                </dd>
              </>
            )}
            {Object.entries(detail.metadata).map(([key, value]) => (
              <div key={key} className="contents">
                <dt>{key}</dt>
                <dd>
                  {/description$/i.test(key) ? (
                    <details>
                      <summary>anzeigen</summary>
                      <p className="description">{readableText(value)}</p>
                    </details>
                  ) : (
                    value
                  )}
                </dd>
              </div>
            ))}
            <dt>SHA-256</dt>
            <dd className="hash">{detail.sha256}</dd>
          </dl>
          <div className="toolbar">
            <button type="button" onClick={() => void download()}>
              Herunterladen
            </button>
            {!detail.project && (
              <button type="button" onClick={() => void remove(false)}>
                Eintrag entfernen
              </button>
            )}
            {!detail.project && file.root === 'library' && (
              <button type="button" onClick={() => void remove(true)}>
                Eintrag und Datei löschen
              </button>
            )}
          </div>
        </section>
      </div>

      {file.format === 'ThreeMf' && <OpenInOrca key={file.id} fileId={file.id} />}

      {detail.links.length > 0 && (
        <>
          <h2>Links</h2>
          <ul>
            {detail.links.map((link) => (
              <li key={link.url}>
                <a href={link.url} target="_blank" rel="noreferrer noopener">
                  {link.title || link.url}
                </a>
              </li>
            ))}
          </ul>
        </>
      )}

      <h2>Bearbeiten</h2>
      <Form
        key={`${file.id}-edit`}
        submitLabel="Speichern"
        onSubmit={async (data) => {
          show(
            await api<FileDetail>('PUT', `/api/files/${file.id}`, {
              name: data.name,
              description: data.description,
              notes: data.notes,
              categoryId: data.categoryId || null,
              tags: data.tags
                .split(',')
                .map((t) => t.trim())
                .filter(Boolean),
              links: parseLinks(data.links),
              printSettings: {
                layerHeightMm: number(data.layerHeightMm),
                infillPercent: number(data.infillPercent),
                supports: data.supports === '' ? null : data.supports === 'true',
                nozzleDiameterMm: number(data.nozzleDiameterMm),
                wallLoops: number(data.wallLoops),
                material: data.material || null,
                printer: data.printer || null,
              },
            }),
          );
          return 'Gespeichert.';
        }}
      >
        <Field
          key={`name-${file.name}`}
          label="Anzeigename"
          name="name"
          defaultValue={file.name}
          maxLength={200}
        />
        <label>
          Beschreibung
          <textarea name="description" rows={3} defaultValue={detail.description} />
        </label>
        <label>
          Notizen
          <textarea name="notes" rows={3} defaultValue={detail.notes} />
        </label>
        <label>
          Kategorie
          <select name="categoryId" defaultValue={file.categoryId ?? ''}>
            <option value="">keine</option>
            {categories.map((c) => (
              <option key={c.id} value={c.id}>
                {c.name}
              </option>
            ))}
          </select>
        </label>
        <Field
          label="Tags (durch Komma getrennt)"
          name="tags"
          required={false}
          defaultValue={file.tags.join(', ')}
        />
        <label>
          Links (je Zeile: Titel | https://…)
          <textarea
            name="links"
            rows={3}
            defaultValue={detail.links
              .map((l) => (l.title ? `${l.title} | ${l.url}` : l.url))
              .join('\n')}
          />
        </label>
        <fieldset>
          <legend>Druckeinstellungen</legend>
          <Field
            label="Schichthöhe (mm)"
            name="layerHeightMm"
            inputMode="decimal"
            required={false}
            defaultValue={text(settings.layerHeightMm)}
          />
          <Field
            label="Infill (%)"
            name="infillPercent"
            inputMode="numeric"
            required={false}
            defaultValue={text(settings.infillPercent)}
          />
          <label>
            Stützen
            <select
              name="supports"
              defaultValue={settings.supports === null ? '' : String(settings.supports)}
            >
              <option value="">unbekannt</option>
              <option value="true">ja</option>
              <option value="false">nein</option>
            </select>
          </label>
          <Field
            label="Düse (mm)"
            name="nozzleDiameterMm"
            inputMode="decimal"
            required={false}
            defaultValue={text(settings.nozzleDiameterMm)}
          />
          <Field
            label="Wandlinien"
            name="wallLoops"
            inputMode="numeric"
            required={false}
            defaultValue={text(settings.wallLoops)}
          />
          <Field
            label="Material"
            name="material"
            required={false}
            defaultValue={text(settings.material)}
          />
          <Field
            label="Drucker"
            name="printer"
            required={false}
            defaultValue={text(settings.printer)}
          />
        </fieldset>
      </Form>

      {!detail.project && <h2>Verschieben oder umbenennen</h2>}
      {!detail.project && (
        <Form
          submitLabel="Verschieben oder umbenennen"
          onSubmit={async (data) => {
            show(await api<FileDetail>('POST', `/api/files/${file.id}/move`, data));
            return 'Gespeichert.';
          }}
        >
          <Field
            key={`folder-${folder}`}
            label="Ordner"
            name="folder"
            required={false}
            defaultValue={folder}
          />
          <Field
            key={`file-${file.path}`}
            label="Dateiname"
            name="fileName"
            defaultValue={fileName}
          />
        </Form>
      )}
    </>
  );
}
