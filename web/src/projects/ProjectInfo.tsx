import { useEffect, useState } from 'react';
import { api, authorized } from '../api';
import { Field, Form } from '../components/Form';
import { parseLinks } from '../library/links';
import type { Category } from '../library/types';
import type { Project } from './types';

/** The title image; nothing is shown without one. */
function Cover({ project }: { project: Project }) {
  const [url, setUrl] = useState<string | null>(null);
  useEffect(() => {
    if (!project.coverFileId) return;
    let objectUrl = '';
    let active = true;
    authorized(`/api/projects/${project.id}/cover?v=${project.coverFileId}`)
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
  }, [project.id, project.coverFileId]);
  return url ? <img className="thumbnail" src={url} alt="Titelbild" /> : null;
}

export default function ProjectInfo({
  project,
  categories,
  onSaved,
  onDeleted,
}: {
  project: Project;
  categories: Category[];
  onSaved: () => void;
  onDeleted: () => void;
}) {
  const [error, setError] = useState('');

  async function save(data: Record<string, string>) {
    await api('PUT', `/api/projects/${project.id}`, {
      name: data.name,
      description: data.description,
      notes: data.notes,
      categoryId: data.categoryId || null,
      tags: data.tags
        .split(',')
        .map((t) => t.trim())
        .filter(Boolean),
      links: parseLinks(data.links),
      coverFileId: project.coverFileId,
    });
    onSaved();
    return 'Gespeichert.';
  }

  async function remove() {
    if (!window.confirm(`Projekt „${project.name}“ mit allen Dateien endgültig löschen?`)) return;
    try {
      await api('DELETE', `/api/projects/${project.id}`);
      onDeleted();
    } catch (e) {
      setError((e as Error).message);
    }
  }

  return (
    <details className="project-info">
      <summary>Projektdaten</summary>
      <Cover project={project} />
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
      <Form key={project.id + project.name} onSubmit={save} submitLabel="Speichern">
        <Field label="Name" name="name" defaultValue={project.name} />
        <div className="field">
          <label htmlFor="project-description">Beschreibung</label>
          <textarea
            id="project-description"
            name="description"
            defaultValue={project.description}
          />
        </div>
        <div className="field">
          <label htmlFor="project-notes">Notizen</label>
          <textarea id="project-notes" name="notes" defaultValue={project.notes} />
        </div>
        <div className="field">
          <label htmlFor="project-category">Kategorie</label>
          <select id="project-category" name="categoryId" defaultValue={project.categoryId ?? ''}>
            <option value="">Keine</option>
            {categories.map((c) => (
              <option key={c.id} value={c.id}>
                {c.name}
              </option>
            ))}
          </select>
        </div>
        <Field
          label="Tags (durch Komma getrennt)"
          name="tags"
          required={false}
          defaultValue={project.tags.join(', ')}
        />
        <div className="field">
          <label htmlFor="project-links">Links (je Zeile: Titel | Adresse)</label>
          <textarea
            id="project-links"
            name="links"
            defaultValue={project.links
              .map((l) => (l.title ? `${l.title} | ${l.url}` : l.url))
              .join('\n')}
          />
        </div>
      </Form>
      <div className="toolbar">
        <button type="button" onClick={() => void remove()}>
          Projekt löschen
        </button>
      </div>
    </details>
  );
}
