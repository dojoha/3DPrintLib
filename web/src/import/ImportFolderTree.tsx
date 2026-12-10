import { useCallback, useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api } from '../api';
import Tree, { type TreeNode } from '../components/Tree';
import i18n from '../i18n';

interface Node extends TreeNode<Node> {
  path: string;
}

/** The folders of a model folder as a tree; the children of a folder are fetched when it is opened. */
export default function ImportFolderTree({
  root,
  selected,
  onSelect,
}: {
  root: string;
  selected: string;
  onSelect: (path: string) => void;
}) {
  const { t } = useTranslation();
  // Direct subfolders by path; a path that is missing has not been loaded yet.
  const [loaded, setLoaded] = useState<Record<string, string[]>>({});
  const [error, setError] = useState('');
  const requested = useRef(new Set<string>());

  const load = useCallback(
    (path: string) => {
      if (requested.current.has(path)) return;
      requested.current.add(path);
      api<string[]>(
        'GET',
        `/api/import/roots/${encodeURIComponent(root)}/folders?path=${encodeURIComponent(path)}`,
      )
        .then((names) => setLoaded((current) => ({ ...current, [path]: names })))
        .catch((e: Error) => {
          requested.current.delete(path);
          setError(e.message);
        });
    },
    [root],
  );

  useEffect(() => load(''), [load]);

  const build = (path: string, label: string): Node => ({
    id: `f:${path}`,
    path,
    label,
    icon: <span aria-hidden="true">📁 </span>,
    expandable: loaded[path] === undefined,
    children: [...(loaded[path] ?? [])]
      .sort((a, b) => a.localeCompare(b, i18n.language, { numeric: true }))
      .map((name) => build(path ? `${path}/${name}` : name, name)),
  });

  return (
    <div className="import-tree">
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
      <Tree
        label={t('import.folderTree')}
        top={build('', root)}
        selectedId={`f:${selected}`}
        openByDefault={(node) =>
          node.path === '' || selected === node.path || selected.startsWith(`${node.path}/`)
        }
        onOpen={(node) => load(node.path)}
        onSelect={(node) => {
          load(node.path);
          onSelect(node.path);
        }}
      />
    </div>
  );
}
