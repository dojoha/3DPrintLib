import i18n from '../i18n';
import Tree from '../components/Tree';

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

export const sourceName = (root: string) => (root === 'library' ? i18n.t('library.uploaded') : root);

function buildTree(sources: Source[]): Node {
  const top: Node = {
    id: '',
    root: '',
    folder: '',
    label: i18n.t('library.allFiles'),
    children: [],
  };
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

/** The folders of the library. */
export default function FolderTree({
  sources,
  selected,
  onSelect,
}: {
  sources: Source[];
  selected: Selection;
  onSelect: (selection: Selection) => void;
}) {
  const ancestors = new Set(pathTo(selected).slice(0, -1));
  return (
    <Tree
      label={i18n.t('library.folders')}
      top={buildTree(sources)}
      selectedId={idOf(selected.root, selected.folder)}
      openByDefault={(node) => node.folder === '' || ancestors.has(node.id)}
      onSelect={({ root, folder }) => onSelect({ root, folder })}
    />
  );
}
