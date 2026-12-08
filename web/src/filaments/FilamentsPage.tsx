import { useCallback, useEffect, useRef, useState } from 'react';
import { Link, useSearchParams } from 'react-router';
import { api } from '../api';
import CardMenu from '../components/CardMenu';
import { Field, Form } from '../components/Form';
import SplitPane from '../components/SplitPane';
import FilamentCard from './FilamentCard';
import FilamentTree from './FilamentTree';
import { FilamentFields, filamentData, spoolCount, spoolData, SpoolFields } from './Fields';
import Modal from './Modal';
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
  new Date(`${value.slice(0, 10)}T00:00:00`).toLocaleDateString('de-DE');

const count = (n: number) => (n === 1 ? '1 Spule' : `${n} Spulen`);

export default function FilamentsPage() {
  const [stock, setStock] = useState<Stock | null>(null);
  const [search, setSearch] = useState('');
  const [open, setOpen] = useState<Open | null>(null);
  const [error, setError] = useState('');
  // The selection lives in the address, so that "back" works.
  const [params, setParams] = useSearchParams();
  const material = params.get('material') ?? '';
  const id = params.get('sorte') ?? '';
  const top = useRef<HTMLDivElement>(null);

  useEffect(() => {
    const pane = top.current?.parentElement;
    if (pane) pane.scrollTop = 0;
  }, [material, id]);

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
      removeSpool(spool, 'Die Spule ist leer. Soll sie gelöscht werden?');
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
    <li key={spool.id}>
      <h3>
        Spule {index + 1}
        {[spool.manufacturer, spool.productType].filter(Boolean).map((t) => ` · ${t}`)}
      </h3>
      <meter
        min={0}
        max={spool.weightGrams}
        value={spool.remainingGrams}
        aria-label={`Restmenge Spule ${index + 1}`}
      />
      <p>
        <strong>{grams(spool.remainingGrams)}</strong> von {grams(spool.weightGrams)}
      </p>
      <p>
        <span role="img" aria-label="Durchmesser" title="Durchmesser">
          ⌀
        </span>{' '}
        {spool.diameterMm.toLocaleString('de-DE')} mm
      </p>
      <ValueTable
        caption="Temperatur"
        rows={[
          ['Düse', spool.nozzleTemperature],
          ['Bett', spool.bedTemperature],
        ].flatMap(([name, value]) => (value === null ? [] : [[String(name), `${value} °C`]]))}
      />
      <ValueTable caption="Kosten" rows={prices(spool)} />
      {(spool.location || spool.purchasedOn) && (
        <p>
          {[
            spool.location && `Lagerort: ${spool.location}`,
            spool.purchasedOn && `gekauft ${date(spool.purchasedOn)}`,
          ]
            .filter(Boolean)
            .join(' · ')}
        </p>
      )}
      {spool.comment && <p>{spool.comment}</p>}
      {spool.photoVersion && <SpoolPhoto id={spool.id} version={spool.photoVersion} />}
      <CardMenu
        label={`Menü für Spule ${index + 1}`}
        items={[
          { label: 'Rest ändern', onSelect: () => setOpen({ kind: 'correct', spool }) },
          { label: 'Bearbeiten', onSelect: () => setOpen({ kind: 'spool', spool }) },
          {
            label: spool.photoVersion ? 'Foto ersetzen' : 'Foto hinzufügen',
            onSelect: () => document.getElementById(`photo-${spool.id}`)!.click(),
          },
          ...(spool.photoVersion
            ? [{ label: 'Foto entfernen', onSelect: () => removePhoto(spool) }]
            : []),
          { label: 'Verlauf', onSelect: () => showHistory(spool) },
          { label: 'Löschen', onSelect: () => removeSpool(spool, 'Diese Spule löschen?') },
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
      <h1>Filamente</h1>
      <SplitPane
        storageKey="filamentTreeWidth"
        initial={20}
        label="Breite der Filamentliste"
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
            Neue Sorte
          </button>
          <label>
            Suche <input type="search" value={search} onChange={(e) => setSearch(e.target.value)} />
          </label>
          {stock && (
            <label>
              Warnen unter (g){' '}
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

        {error && (
          <p role="alert" className="error">
            {error}
          </p>
        )}
        {low.length > 0 && (
          <p role="status" className="warning">
            Wenig Bestand: {low.map((f) => `${f.material} ${f.colorName}`).join(', ')}
          </p>
        )}
        {stock?.filaments.length === 0 && <p>Noch keine Filamente angelegt.</p>}

        {selected ? (
          <section aria-labelledby="sorte">
            <p>
              <Link to={{ search: `material=${encodeURIComponent(materialKey(selected))}` }}>
                ← Alle {selected.material}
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
              {count(selected.spools.length)} · {grams(selected.remainingGrams)} Rest
              {selected.isLow && <span className="warning"> · wenig Bestand</span>}
            </p>
            {selected.notes && <p>{selected.notes}</p>}
            <div className="toolbar">
              <button type="button" onClick={() => setOpen({ kind: 'add', filament: selected })}>
                Spulen hinzufügen
              </button>
              <button type="button" onClick={() => setOpen({ kind: 'edit', filament: selected })}>
                Sorte bearbeiten
              </button>
              <button
                type="button"
                onClick={() => {
                  if (window.confirm('Die Sorte mit allen Spulen löschen?')) {
                    void change(() => api('DELETE', `/api/filaments/${selected.id}`));
                  }
                }}
              >
                Sorte löschen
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
        <Modal title="Neue Sorte" onClose={() => setOpen(null)}>
          <Form
            submitLabel="Anlegen"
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
        <Modal title="Sorte bearbeiten" onClose={() => setOpen(null)}>
          <Form
            submitLabel="Speichern"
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
          title={`Spulen für ${open.filament.material} · ${open.filament.colorName}`}
          onClose={() => setOpen(null)}
        >
          <Form
            submitLabel="Hinzufügen"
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
        <Modal title="Spule bearbeiten" onClose={() => setOpen(null)}>
          <Form
            submitLabel="Speichern"
            onSubmit={(data) =>
              submit(api('PUT', `/api/filaments/spools/${open.spool.id}`, spoolData(data)))
            }
          >
            <SpoolFields spool={open.spool} />
          </Form>
        </Modal>
      )}
      {open?.kind === 'correct' && (
        <Modal title="Restgewicht ändern" onClose={() => setOpen(null)}>
          <Form submitLabel="Speichern" onSubmit={(data) => correct(open.spool, data)}>
            <Field
              label="Neues Restgewicht in g"
              name="remainingGrams"
              type="number"
              step="any"
              min={0}
              defaultValue={open.spool.remainingGrams}
            />
            <Field label="Grund" name="reason" maxLength={200} required={false} />
          </Form>
        </Modal>
      )}
      {open?.kind === 'history' && (
        <Modal title="Verlauf des Restgewichts" onClose={() => setOpen(null)}>
          <div className="table-scroll">
            <table>
              <thead>
                <tr>
                  <th scope="col">Zeit</th>
                  <th scope="col">Änderung</th>
                  <th scope="col">Rest</th>
                  <th scope="col">Grund</th>
                </tr>
              </thead>
              <tbody>
                {open.bookings.map((b) => (
                  <tr key={b.id}>
                    <td>
                      {new Date(`${b.createdAtUtc.replace(/Z$/, '')}Z`).toLocaleString('de-DE')}
                    </td>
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
