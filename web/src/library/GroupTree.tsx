import i18n from '../i18n';
import Tree from '../components/Tree';

export interface Group {
  /** Empty for "Keine". */
  key: string;
  name: string;
  files: number;
}

export interface Groups {
  categories: { id: string; name: string; files: number }[];
  withoutCategory: number;
  tags: { name: string; files: number }[];
  withoutTags: number;
}

interface Node {
  id: string;
  label: string;
  children: Node[];
}

/** The id of the entry for files without category or tag. */
export const none = 'none';

const leaf = (id: string, label: string, files: number): Node => ({
  id,
  label: `${label} (${files.toLocaleString(i18n.language)})`,
  children: [],
});

/**
 * The files grouped by category or by tag. A file with several tags is listed under each of them;
 * the group only decides which files the list shows.
 */
export default function GroupTree({
  label,
  all,
  groups,
  withoutCount,
  selectedId,
  onSelect,
}: {
  label: string;
  all: number;
  groups: Group[];
  withoutCount: number;
  selectedId: string;
  onSelect: (id: string) => void;
}) {
  const top: Node = {
    id: '',
    label: i18n.t('library.allFilesCount', { count: all }),
    children: [
      ...groups.map((g) => leaf(`g:${g.key}`, g.name, g.files)),
      leaf(none, i18n.t('library.none'), withoutCount),
    ],
  };
  return (
    <Tree
      label={label}
      top={top}
      selectedId={selectedId === '' || selectedId === none ? selectedId : `g:${selectedId}`}
      openByDefault={() => true}
      onSelect={(node) => onSelect(node.id.replace(/^g:/, ''))}
    />
  );
}
