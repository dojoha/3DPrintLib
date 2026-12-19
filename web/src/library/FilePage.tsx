import { useTranslation } from 'react-i18next';
import i18n from '../i18n';
import { useCallback, useEffect, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router';
import { api, authorized, failure } from '../api';
import { Field, Form } from '../components/Form';
import FolderTabs from '../components/FolderTabs';
import ModelViewer from '../preview/ModelViewer';
import { lastView } from './useFiles';
import { parseLinks } from './links';
import { readableText } from './readableText';
import OpenInOrca from '../printing/OpenInOrca';
import Marks from './Marks';
import Photos from './Photos';
import Related from './Related';
import Share from './Share';
import TagSuggestions from './TagSuggestions';
import Versions from './Versions';
import PrintHistory from './PrintHistory';
import { describeProblem } from '../preview/problem';
import Thumbnail from '../preview/Thumbnail';
import { createThumbnail } from '../preview/thumbnails';
import {
  type Category,
  type FileDetail,
  formatNames,
  formatSize,
  type LibraryConfig,
} from './types';

const text = (value: string | number | null) => (value === null ? '' : String(value));
const number = (value: string) => (value.trim() === '' ? null : Number(value.replace(',', '.')));

export default function FilePage() {
  const { t } = useTranslation();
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
    return error ? <p role="alert">{error}</p> : <p role="status">{t('common.loading')}</p>;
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
      .catch((e: unknown) => setError(t('library.noPreview', { reason: describeProblem(e) })));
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
      ? t('file.confirmDeleteBoth', { name: file.name, path: file.path })
      : t('file.confirmRemove', { name: file.name });
    if (!window.confirm(question)) return;
    try {
      await api('DELETE', `/api/files/${file.id}?deleteFile=${deleteFile}`);
      await navigate('/');
    } catch (e) {
      setError((e as Error).message);
    }
  }

  return (
    <div className="file-page">
      <p>
        <Link to={{ pathname: '/', search: lastView.search }}>{t('file.back')}</Link>
      </p>
      <h1>{file.name}</h1>
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
      <FolderTabs
        label={t('file.tabs')}
        tabs={[
          {
            id: 'model',
            label: t('file.tab.model'),
            content: (
              <OpenInOrca key={file.id} fileId={file.id}>
                {({ button, card }) => (
                  <>
                    <div className="model-layout">
                      <div>
                        {config && file.format !== 'Gcode' && (
                          <ModelViewer
                            file={file}
                            warningMegabytes={config.previewWarningMegabytes}
                            onReady={addThumbnail}
                          />
                        )}
                      </div>
                      <section aria-labelledby="properties">
                        <h2 id="properties">{t('file.properties')}</h2>
                        <div className="thumb-row">
                          <Thumbnail
                            id={file.id}
                            version={file.thumbnailVersion}
                            format={file.format}
                          />
                          <div className="thumb-actions">
                            <button type="button" onClick={() => void download()}>
                              {t('file.download')}
                            </button>
                            {file.format === 'ThreeMf' && button}
                          </div>
                        </div>
                        <Marks file={file} onChanged={show} />
                        <Related key={`${file.id}-related`} fileId={file.id} />
                        <Versions
                          key={`${file.id}-versions`}
                          file={file}
                          onChanged={() =>
                            void api<FileDetail>('GET', `/api/files/${file.id}`).then(show)
                          }
                        />
                        <dl>
                          {detail.project ? (
                            <>
                              <dt>{t('file.project')}</dt>
                              <dd>
                                <Link to="/projekte">{detail.project.projectName}</Link> /{' '}
                                {[detail.project.folder, detail.project.fileName]
                                  .filter(Boolean)
                                  .join('/')}
                              </dd>
                            </>
                          ) : (
                            <>
                              <dt>{t('file.path')}</dt>
                              <dd>{file.path}</dd>
                            </>
                          )}
                          <dt>{t('file.typeSize')}</dt>
                          <dd>
                            {formatNames[file.format]}, {formatSize(file.sizeBytes)}
                          </dd>
                          {detail.author && (
                            <>
                              <dt>{t('file.author')}</dt>
                              <dd>{detail.author}</dd>
                            </>
                          )}
                          {detail.license && (
                            <>
                              <dt>{t('file.license')}</dt>
                              <dd>{detail.license}</dd>
                            </>
                          )}
                          {detail.sourceUrl && (
                            <>
                              <dt>{t('file.source')}</dt>
                              <dd>
                                <a
                                  href={detail.sourceUrl}
                                  target="_blank"
                                  rel="noreferrer noopener"
                                >
                                  {detail.sourceUrl}
                                </a>
                              </dd>
                            </>
                          )}
                          <dt>{t('file.status')}</dt>
                          <dd>{t(`library.fileStatus.${file.status}`)}</dd>
                          <dt>{t('file.triangles')}</dt>
                          <dd>{detail.triangleCount.toLocaleString(i18n.language)}</dd>
                          {detail.dimensions && (
                            <>
                              <dt>{t('file.dimensions')}</dt>
                              <dd>
                                {detail.dimensions.x} × {detail.dimensions.y} ×{' '}
                                {detail.dimensions.z}
                              </dd>
                            </>
                          )}
                          {Object.entries(detail.metadata).map(([key, value]) => (
                            <div key={key} className="contents">
                              <dt>{key}</dt>
                              <dd>
                                {/description$/i.test(key) ? (
                                  <details>
                                    <summary>{t('file.show')}</summary>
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
                        <div className="toolbar toolbar-right">
                          {!detail.project && (
                            <button
                              type="button"
                              className="warn"
                              onClick={() => void remove(false)}
                            >
                              {t('file.removeEntry')}
                            </button>
                          )}
                          {!detail.project && file.root === 'library' && (
                            <button
                              type="button"
                              className="danger"
                              onClick={() => void remove(true)}
                            >
                              {t('file.deleteBoth')}
                            </button>
                          )}
                        </div>
                      </section>
                    </div>

                    {file.format === 'ThreeMf' && card}

                    {!detail.project && <Share key={`${file.id}-share`} fileId={file.id} />}

                    {detail.links.length > 0 && (
                      <>
                        <h2>{t('file.links')}</h2>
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
                  </>
                )}
              </OpenInOrca>
            ),
          },
          {
            id: 'edit',
            label: t('file.tab.edit'),
            content: (
              <div className={detail.project ? 'edit-columns' : 'edit-columns with-move'}>
                <Form
                  className="edit-main"
                  key={`${file.id}-edit`}
                  submitLabel={t('common.save')}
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
                        author: data.author,
                        sourceUrl: data.sourceUrl,
                        license: data.license,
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
                    return t('common.saved');
                  }}
                >
                  <div className="edit-layout">
                    <fieldset>
                      <legend>{t('file.general')}</legend>
                      <Field
                        key={`name-${file.name}`}
                        label={t('file.displayName')}
                        name="name"
                        defaultValue={file.name}
                        maxLength={200}
                      />
                      <label>
                        {t('file.description')}
                        <textarea name="description" rows={3} defaultValue={detail.description} />
                      </label>
                      <label>
                        {t('file.notes')}
                        <textarea name="notes" rows={3} defaultValue={detail.notes} />
                      </label>
                      <label>
                        {t('file.category')}
                        <select name="categoryId" defaultValue={file.categoryId ?? ''}>
                          <option value="">{t('common.none')}</option>
                          {categories.map((c) => (
                            <option key={c.id} value={c.id}>
                              {c.name}
                            </option>
                          ))}
                        </select>
                      </label>
                      <Field
                        label={t('file.tags')}
                        name="tags"
                        required={false}
                        defaultValue={file.tags.join(', ')}
                      />
                      <TagSuggestions
                        key={`${file.id}-suggest`}
                        paths={[file.path]}
                        exclude={file.tags}
                        onPick={(tag) => {
                          const input = document.querySelector<HTMLInputElement>(
                            '.edit-main input[name="tags"]',
                          );
                          if (!input) return;
                          input.value = [input.value.trim().replace(/,$/, ''), tag]
                            .filter(Boolean)
                            .join(', ');
                        }}
                      />
                      <label>
                        {t('file.linkLines')}
                        <textarea
                          name="links"
                          rows={3}
                          defaultValue={detail.links
                            .map((l) => (l.title ? `${l.title} | ${l.url}` : l.url))
                            .join('\n')}
                        />
                      </label>
                      <Field
                        label={t('file.author')}
                        name="author"
                        required={false}
                        maxLength={200}
                        defaultValue={detail.author}
                      />
                      <Field
                        label={t('file.sourceUrl')}
                        name="sourceUrl"
                        type="url"
                        required={false}
                        maxLength={2000}
                        defaultValue={detail.sourceUrl}
                      />
                      <Field
                        label={t('file.license')}
                        name="license"
                        required={false}
                        maxLength={100}
                        defaultValue={detail.license}
                      />
                    </fieldset>
                    <fieldset>
                      <legend>{t('file.printSettings')}</legend>
                      <Field
                        label={t('file.layerHeight')}
                        name="layerHeightMm"
                        inputMode="decimal"
                        required={false}
                        defaultValue={text(settings.layerHeightMm)}
                      />
                      <Field
                        label={t('file.infill')}
                        name="infillPercent"
                        inputMode="numeric"
                        required={false}
                        defaultValue={text(settings.infillPercent)}
                      />
                      <label>
                        {t('file.supports')}
                        <select
                          name="supports"
                          defaultValue={settings.supports === null ? '' : String(settings.supports)}
                        >
                          <option value="">{t('common.unknown')}</option>
                          <option value="true">{t('common.yes')}</option>
                          <option value="false">{t('common.no')}</option>
                        </select>
                      </label>
                      <Field
                        label={t('file.nozzle')}
                        name="nozzleDiameterMm"
                        inputMode="decimal"
                        required={false}
                        defaultValue={text(settings.nozzleDiameterMm)}
                      />
                      <Field
                        label={t('file.walls')}
                        name="wallLoops"
                        inputMode="numeric"
                        required={false}
                        defaultValue={text(settings.wallLoops)}
                      />
                      <Field
                        label={t('file.material')}
                        name="material"
                        required={false}
                        defaultValue={text(settings.material)}
                      />
                      <Field
                        label={t('file.printer')}
                        name="printer"
                        required={false}
                        defaultValue={text(settings.printer)}
                      />
                    </fieldset>
                  </div>
                </Form>
                {!detail.project && (
                  <Form
                    className="edit-move"
                    legend={t('file.operations')}
                    submitLabel={t('file.move')}
                    onSubmit={async (data) => {
                      show(await api<FileDetail>('POST', `/api/files/${file.id}/move`, data));
                      return t('common.saved');
                    }}
                  >
                    <Field
                      key={`folder-${folder}`}
                      label={t('file.folder')}
                      name="folder"
                      required={false}
                      defaultValue={folder}
                    />
                    <Field
                      key={`file-${file.path}`}
                      label={t('file.fileName')}
                      name="fileName"
                      defaultValue={fileName}
                    />
                  </Form>
                )}
              </div>
            ),
          },
          {
            id: 'history',
            label: t('file.tab.history'),
            content: (
              <>
                <PrintHistory key={`${file.id}-history`} fileId={file.id} />
                <Photos key={`${file.id}-photos`} fileId={file.id} />
              </>
            ),
          },
        ]}
      />
    </div>
  );
}
