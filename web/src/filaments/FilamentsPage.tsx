import { useTranslation } from 'react-i18next';
import i18n from '../i18n';
import { formatDateTime } from '../i18n/format';
import { useCallback, useEffect, useRef, useState } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router';
import { api } from '../api';
import CardMenu from '../components/CardMenu';
import { Field, Form } from '../components/Form';
import SplitPane from '../components/SplitPane';
import FilamentCard from './FilamentCard';
import FilamentTree from './FilamentTree';
import { FilamentFields, filamentData, spoolCount, spoolData, SpoolFields } from './Fields';
import Modal from './Modal';
import OrcaTransfer from './OrcaTransfer';
import SpoolPhoto, { uploadPhoto } from './SpoolPhoto';
import ValueTable from './ValueTable';
import {
  type Booking,
  type Filament,
  grams,
  materialKey,
  prices,
  type Spool,
  type Stock,
} from './types';

type Open =
  | { kind: 'new' }
  | { kind: 'edit' | 'add'; filament: Filament }
  | { kind: 'spool' | 'correct'; spool: Spool }
  | { kind: 'history'; spool: Spool; bookings: Booking[] };

const date = (value: string) =>
  new Date(`${value.slice(0, 10)}T00:00:00`).toLocaleDateString(i18n.language);

export default function FilamentsPage() {
  const { t } = useTranslation();
  const [stock, setStock] = useState<Stock | null>(null);
  const [search, setSearch] = useState('');
  const [open, setOpen] = useState<Open | null>(null);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const navigate = useNavigate();
  // The selection lives in the address, so that "back" works.
  const [params, setParams] = useSearchParams();
  const material = params.get('material') ?? '';
  const id = params.get('sorte') ?? '';
  const top = useRef<HTMLDivElement>(null);
  // A scanned label names the spool.
  const scanned = params.get('spule') ?? '';

  useEffect(() => {
    const pane = top.current?.parentElement;
    if (pane) pane.scrollTop = 0;
  }, [material, id]);

  useEffect(() => {
    if (scanned && stock) document.getElementById(`spool-${scanned}`)?.scrollIntoView?.();
  }, [scanned, stock]);

  const load = useCallback(
    () =>
      api<Stock>('GET', '/api/filaments')
        .then(setStock)
        .catch((e: Error) => setError(e.message)),
    [],
  );

  useEffect(() => {
    void load();
  }, [load]);

  async function change(action: () => Promise<unknown>) {
    setError('');
    try {
      await action();
    } catch (e) {
      setError((e as Error).message);
    }
    await load();
  }

  /** Runs the action of a dialog form; errors stay in the dialog. */
  async function submit(action: Promise<unknown>) {
    await action;
    setOpen(null);
    await load();
  }

  function removeSpool(spool: Spool, question: string) {
    if (window.confirm(question)) {
      void change(() => api('DELETE', `/api/filaments/spools/${spool.id}`));
    }
  }

  function removePhoto(spool: Spool) {
    void change(() => api('DELETE', `/api/filaments/spools/${spool.id}/photo`));
  }

  function showHistory(spool: Spool) {
    api<Booking[]>('GET', `/api/filaments/spools/${spool.id}/bookings`)
      .then((bookings) => setOpen({ kind: 'history', spool, bookings }))
      .catch((e: Error) => setError(e.message));
  }

  async function correct(spool: Spool, data: Record<string, string>) {
    const remainingGrams = Number(data.remainingGrams.replace(',', '.'));
    await submit(
      api('POST', `/api/filaments/spools/${spool.id}/correction`, {
        remainingGrams,
        reason: data.reason,
      }),
    );
    if (remainingGrams === 0) {
      removeSpool(spool, t('filaments.confirmEmpty'));
    }
  }

  const words = search.toLowerCase().split(' ').filter(Boolean);
  const shown = (stock?.filaments ?? []).filter((f) => {
    const text = [
      f.material,
      f.colorName,
      f.notes,
      ...f.spools.flatMap((s) => [s.manufacturer, s.productType, s.location, s.comment]),
    ]
      .join(' ')
      .toLowerCase();
    return words.every((word) => text.includes(word));
  });
  const low = stock?.filaments.filter((f) => f.isLow) ?? [];
  const selected = stock?.filaments.find((f) => f.id === id);
  const cards = shown.filter((f) => !material || materialKey(f) === material);

  const spoolCard = (spool: Spool, index: number) => (
    <li
      key={spool.id}
      id={`spool-${spool.id}`}
      className={spool.id === scanned ? 'scanned' : undefined}
    >
      <h3>
        {t('filaments.spool', { number: index + 1 })}
        {[spool.manufacturer, spool.productType].filter(Boolean).map((part) => ` · ${part}`)}
      </h3>
      <meter
        min={0}
        max={spool.weightGrams}
        value={spool.remainingGrams}
        aria-label={t('filaments.remainingMeter', { number: index + 1 })}
      />
      <p>
        <strong>{grams(spool.remainingGrams)}</strong>{' '}
        {t('filaments.ofTotal', { total: grams(spool.weightGrams) })}
      </p>
      <p>
        <span role="img" aria-label={t('filaments.diameter')} title={t('filaments.diameter')}>
          ⌀
        </span>{' '}
        {spool.diameterMm.toLocaleString(i18n.language)} mm
      </p>
      <ValueTable
        caption={t('filaments.temperature')}
        rows={[
          [t('filaments.nozzle'), spool.nozzleTemperature],
          [t('filaments.bed'), spool.bedTemperature],
        ].flatMap(([name, value]) => (value === null ? [] : [[String(name), `${value} °C`]]))}
      />
      <ValueTable caption={t('filaments.cost')} rows={prices(spool)} />
      {(spool.location || spool.purchasedOn) && (
        <p>
          {[
            spool.location && t('filaments.location', { value: spool.location }),
            spool.purchasedOn && t('filaments.boughtOn', { date: date(spool.purchasedOn) }),
          ]
            .filter(Boolean)
            .join(' · ')}
        </p>
      )}
      {spool.comment && <p>{spool.comment}</p>}
      {spool.photoVersion && <SpoolPhoto id={spool.id} version={spool.photoVersion} />}
      <CardMenu
        label={t('filaments.menuFor', { number: index + 1 })}
        items={[
          { label: t('filaments.changeRest'), onSelect: () => setOpen({ kind: 'correct', spool }) },
          { label: t('common.edit'), onSelect: () => setOpen({ kind: 'spool', spool }) },
          {
            label: spool.photoVersion ? t('filaments.replacePhoto') : t('filaments.addPhoto'),
            onSelect: () => document.getElementById(`photo-${spool.id}`)!.click(),
          },
          ...(spool.photoVersion
            ? [{ label: t('filaments.removePhoto'), onSelect: () => removePhoto(spool) }]
            : []),
          { label: t('filaments.historyItem'), onSelect: () => showHistory(spool) },
          {
            label: t('common.delete'),
            onSelect: () => removeSpool(spool, t('filaments.confirmDeleteSpool')),
          },
        ]}
      />
      {/* Opened by the menu; stays mounted while the menu is closed. */}
      <input
        id={`photo-${spool.id}`}
        type="file"
        accept="image/*"
        hidden
        onChange={(e) => {
          const file = e.target.files?.[0];
          e.target.value = '';
          if (file) void change(() => uploadPhoto(spool.id, file));
        }}
      />
    </li>
  );

  return (
    <div className="explorer">
      <h1>{t('filaments.title')}</h1>
      <SplitPane
        storageKey="filamentTreeWidth"
        initial={20}
        label={t('filaments.widthAria')}
        side={
          <FilamentTree
            filaments={shown}
            material={material}
            id={selected?.id ?? ''}
            onSelect={(next) => setParams(next)}
          />
        }
      >
        <div ref={top} />
        <div className="toolbar">
          <button type="button" onClick={() => setOpen({ kind: 'new' })}>
            {t('filaments.newFilament')}
          </button>
          <button type="button" onClick={() => navigate('/filamente/etiketten')}>
            {t('filaments.labels')}
          </button>
          <OrcaTransfer onMessage={setNotice} onError={setError} onImported={load} />
          <label>
            {t('common.search')}{' '}
            <input type="search" value={search} onChange={(e) => setSearch(e.target.value)} />
          </label>
          {stock && (
            <label>
              {t('filaments.warnBelow')}{' '}
              <input
                key={stock.lowStockGrams}
                type="number"
                min={0}
                className="threshold"
                defaultValue={stock.lowStockGrams}
                onBlur={(e) => {
                  const value = Number(e.target.value);
                  if (e.target.value !== '' && value !== stock.lowStockGrams) {
                    void change(() =>
                      api('PUT', '/api/filaments/settings', { lowStockGrams: value }),
                    );
                  }
                }}
              />
            </label>
          )}
        </div>

        {notice && <p role="status">{notice}</p>}
        {error && (
          <p role="alert" className="error">
            {error}
          </p>
        )}
        {low.length > 0 && (
          <p role="status" className="warning">
            {t('filaments.low', {
              names: low.map((f) => `${f.material} ${f.colorName}`).join(', '),
            })}
          </p>
        )}
        {stock?.filaments.length === 0 && <p>{t('filaments.none')}</p>}

        {selected ? (
          <section aria-labelledby="sorte">
            <p>
              <Link to={{ search: `material=${encodeURIComponent(materialKey(selected))}` }}>
                {t('filaments.allOf', { material: selected.material })}
              </Link>
            </p>
            <h2 id="sorte" className="filament-title">
              <span
                className="swatch"
                style={{ background: selected.colorHex }}
                aria-hidden="true"
              />
              {selected.material} · {selected.colorName}
            </h2>
            <p>
              {t('filaments.spools', { count: selected.spools.length })} ·{' '}
              {t('filaments.remaining', { grams: grams(selected.remainingGrams) })}
              {selected.isLow && <span className="warning"> · {t('filaments.lowStock')}</span>}
            </p>
            {selected.notes && <p>{selected.notes}</p>}
            <div className="toolbar">
              <button type="button" onClick={() => setOpen({ kind: 'add', filament: selected })}>
                {t('filaments.addSpools')}
              </button>
              <button type="button" onClick={() => setOpen({ kind: 'edit', filament: selected })}>
                {t('filaments.editFilament')}
              </button>
              <OrcaTransfer
                filamentId={selected.id}
                onMessage={setNotice}
                onError={setError}
                onImported={load}
              />
              <button
                type="button"
                onClick={() => {
                  if (window.confirm(t('filaments.confirmDeleteFilament'))) {
                    void change(() => api('DELETE', `/api/filaments/${selected.id}`));
                  }
                }}
              >
                {t('filaments.deleteFilament')}
              </button>
            </div>
            <ul className="spools">{selected.spools.map(spoolCard)}</ul>
          </section>
        ) : (
          <ul className="tiles">
            {cards.map((filament) => (
              <FilamentCard key={filament.id} filament={filament} />
            ))}
          </ul>
        )}
      </SplitPane>

      {open?.kind === 'new' && (
        <Modal title={t('filaments.newFilament')} onClose={() => setOpen(null)} closeInForm>
          <Form
            submitLabel={t('common.create')}
            onSubmit={(data) =>
              submit(
                api('POST', '/api/filaments', {
                  filament: filamentData(data),
                  spools: spoolCount(data),
                }),
              )
            }
          >
            <FilamentFields />
            <SpoolFields withCount />
          </Form>
        </Modal>
      )}
      {open?.kind === 'edit' && (
        <Modal title={t('filaments.editFilament')} onClose={() => setOpen(null)} closeInForm>
          <Form
            submitLabel={t('common.save')}
            onSubmit={(data) =>
              submit(api('PUT', `/api/filaments/${open.filament.id}`, filamentData(data)))
            }
          >
            <FilamentFields filament={open.filament} />
          </Form>
        </Modal>
      )}
      {open?.kind === 'add' && (
        <Modal
          title={t('filaments.spoolsFor', {
            name: `${open.filament.material} · ${open.filament.colorName}`,
          })}
          onClose={() => setOpen(null)}
          closeInForm
        >
          <Form
            submitLabel={t('common.add')}
            onSubmit={(data) =>
              submit(api('POST', `/api/filaments/${open.filament.id}/spools`, spoolCount(data)))
            }
          >
            {/* The last spool is the best template for the next one. */}
            <SpoolFields withCount spool={open.filament.spools.at(-1)} />
          </Form>
        </Modal>
      )}
      {open?.kind === 'spool' && (
        <Modal title={t('filaments.editSpool')} onClose={() => setOpen(null)} closeInForm>
          <Form
            submitLabel={t('common.save')}
            onSubmit={(data) =>
              submit(api('PUT', `/api/filaments/spools/${open.spool.id}`, spoolData(data)))
            }
          >
            <SpoolFields spool={open.spool} />
          </Form>
        </Modal>
      )}
      {open?.kind === 'correct' && (
        <Modal title={t('filaments.changeRemaining')} onClose={() => setOpen(null)} closeInForm>
          <Form submitLabel={t('common.save')} onSubmit={(data) => correct(open.spool, data)}>
            <Field
              label={t('filaments.newRemaining')}
              name="remainingGrams"
              type="number"
              step="any"
              min={0}
              defaultValue={open.spool.remainingGrams}
            />
            <Field label={t('filaments.reason')} name="reason" maxLength={200} required={false} />
          </Form>
        </Modal>
      )}
      {open?.kind === 'history' && (
        <Modal title={t('filaments.history')} onClose={() => setOpen(null)}>
          <div className="table-scroll">
            <table>
              <thead>
                <tr>
                  <th scope="col">{t('filaments.time')}</th>
                  <th scope="col">{t('filaments.change')}</th>
                  <th scope="col">{t('filaments.rest')}</th>
                  <th scope="col">{t('filaments.reason')}</th>
                </tr>
              </thead>
              <tbody>
                {open.bookings.map((b) => (
                  <tr key={b.id}>
                    <td>{formatDateTime(b.createdAtUtc)}</td>
                    <td>{grams(b.changeGrams)}</td>
                    <td>{grams(b.remainingGrams)}</td>
                    <td>{b.reason}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </Modal>
      )}
    </div>
  );
}
