import { type KeyboardEvent, useState } from 'react';

export interface Source {
  root: string;
  folders: string[];
}

export interface Selection {
  /** Empty for the whole library. */
  root: string;
  folder: string;
}

interface Node extends Selection {
  id: string;
  label: string;
  children: Node[];
}

const idOf = (root: string, folder: string) => (root ? `${root}/${folder}` : '');

const sourceName = (root: string) => (root === 'library' ? 'Hochgeladen' : root);

function buildTree(sources: Source[]): Node {
  const top: Node = { id: '', root: '', folder: '', label: 'Alle Dateien', children: [] };
  for (const { root, folders } of sources) {
    const start: Node = {
      id: idOf(root, ''),
      root,
      folder: '',
      label: sourceName(root),
      children: [],
    };
    const byPath = new Map([['', start]]);
    // Parents come before their children, because they are shorter.
    for (const folder of [...folders].sort((a, b) => a.length - b.length)) {
      const split = folder.lastIndexOf('/');
      const node: Node = {
        id: idOf(root, folder),
        root,
        folder,
        label: folder.slice(split + 1),
        children: [],
      };
      byPath.set(folder, node);
      byPath.get(split < 0 ? '' : folder.slice(0, split))?.children.push(node);
    }
    for (const node of byPath.values()) {
      node.children.sort((a, b) => a.label.localeCompare(b.label, 'de', { numeric: true }));
    }
    top.children.push(start);
  }
  return top;
}

/** The ids of the node and everything above it. */
function pathTo({ root, folder }: Selection): string[] {
  if (!root) return [''];
  const segments = folder ? folder.split('/') : [];
  return [
    '',
    idOf(root, ''),
    ...segments.map((_, i) => idOf(root, segments.slice(0, i + 1).join('/'))),
  ];
}

/** Directory tree like in a file manager, operable with the keyboard. */
export default function FolderTree({
  sources,
  selected,
  onSelect,
}: {
  sources: Source[];
  selected: Selection;
  onSelect: (selection: Selection) => void;
}) {
  // Only what the user opened or closed; the rest follows from the selection.
  const [toggled, setToggled] = useState<Record<string, boolean>>({});
  const selectedId = idOf(selected.root, selected.folder);
  const ancestors = new Set(pathTo(selected).slice(0, -1));
  const isOpen = (node: Node) => toggled[node.id] ?? (node.folder === '' || ancestors.has(node.id));
  const setOpen = (node: Node, open: boolean) =>
    setToggled((current) => ({ ...current, [node.id]: open }));

  function onKeyDown(event: KeyboardEvent<HTMLElement>, node: Node) {
    const row = event.currentTarget;
    const rows = [...row.closest('[role=tree]')!.querySelectorAll<HTMLElement>('[role=treeitem]')];
    const index = rows.indexOf(row);
    const open = isOpen(node);
    const level = Number(row.getAttribute('aria-level'));

    if (event.key === 'ArrowDown') rows[index + 1]?.focus();
    else if (event.key === 'ArrowUp') rows[index - 1]?.focus();
    else if (event.key === 'Home') rows[0]?.focus();
    else if (event.key === 'End') rows.at(-1)?.focus();
    else if (event.key === 'ArrowRight' && node.children.length) {
      if (open) rows[index + 1]?.focus();
      else setOpen(node, true);
    } else if (event.key === 'ArrowLeft') {
      if (open && node.children.length) setOpen(node, false);
      else
        rows
          .slice(0, index)
          .reverse()
          .find((r) => Number(r.getAttribute('aria-level')) < level)
          ?.focus();
    } else if (event.key === 'Enter' || event.key === ' ') onSelect(node);
    else return;
    event.preventDefault();
  }

  function render(node: Node, level: number) {
    const open = isOpen(node);
    const parent = node.children.length > 0;
    return (
      <li key={node.id} role="none">
        <div
          role="treeitem"
          aria-level={level}
          aria-selected={node.id === selectedId}
          aria-expanded={parent ? open : undefined}
          tabIndex={node.id === selectedId ? 0 : -1}
          style={{ paddingLeft: `${(level - 1) * 1}rem` }}
          onClick={() => onSelect({ root: node.root, folder: node.folder })}
          onKeyDown={(e) => onKeyDown(e, node)}
        >
          {/* The arrow keys do the same, so the triangle is for the mouse only. */}
          <span
            aria-hidden="true"
            className="twisty"
            onClick={(e) => {
              e.stopPropagation();
              setOpen(node, !open);
            }}
          >
            {parent ? (open ? '▾' : '▸') : ''}
          </span>
          {node.label}
        </div>
        {parent && open && <ul role="group">{node.children.map((c) => render(c, level + 1))}</ul>}
      </li>
    );
  }

  return (
    <ul role="tree" aria-label="Verzeichnisse" className="tree">
      {render(buildTree(sources), 1)}
    </ul>
  );
}
