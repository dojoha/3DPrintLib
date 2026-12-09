import i18n from '../i18n';
import Tree, { type TreeNode } from '../components/Tree';
import { type Filament, materialKey } from './types';

interface Node extends TreeNode<Node> {
  material: string;
  sorte: string;
}

function buildTree(filaments: Filament[]): Node {
  const materials = new Map<string, Node>();
  for (const filament of filaments) {
    const material = materialKey(filament);
    let group = materials.get(material);
    if (!group) {
      group = {
        id: `m:${material}`,
        label: filament.material,
        material,
        sorte: '',
        children: [],
      };
      materials.set(material, group);
    }
    group.children.push({
      id: `f:${filament.id}`,
      label: filament.colorName,
      icon: (
        <span
          className="swatch small"
          style={{ background: filament.colorHex }}
          aria-hidden="true"
        />
      ),
      material,
      sorte: filament.id,
      children: [],
    });
  }
  const sorted = (nodes: Node[]) =>
    nodes.sort((a, b) => a.label.localeCompare(b.label, i18n.language));
  for (const group of materials.values()) sorted(group.children);
  return {
    id: '',
    label: i18n.t('filaments.all'),
    material: '',
    sorte: '',
    children: sorted([...materials.values()]),
  };
}

/** The filaments grouped by material. */
export default function FilamentTree({
  filaments,
  material,
  id,
  onSelect,
}: {
  filaments: Filament[];
  /** The selected group, empty for all. */
  material: string;
  /** The selected filament, empty for a group. */
  id: string;
  onSelect: (params: Record<string, string>) => void;
}) {
  return (
    <Tree
      label={i18n.t('filaments.treeAria')}
      top={buildTree(filaments)}
      selectedId={id ? `f:${id}` : material ? `m:${material}` : ''}
      openByDefault={() => true}
      onSelect={(node) => {
        const params: Record<string, string> = {};
        if (node.material) params.material = node.material;
        if (node.sorte) params.sorte = node.sorte;
        onSelect(params);
      }}
    />
  );
}
