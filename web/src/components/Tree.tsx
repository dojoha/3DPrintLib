import { type KeyboardEvent, type ReactNode, useState } from 'react';

export interface TreeNode<T> {
  id: string;
  label: string;
  icon?: ReactNode;
  /** Shows the triangle although the children are not known yet (they are loaded by onOpen). */
  expandable?: boolean;
  children: T[];
}

/** A tree like in a file manager, operable with the keyboard. */
export default function Tree<T extends TreeNode<T>>({
  label,
  top,
  selectedId,
  openByDefault,
  onOpen,
  onSelect,
}: {
  label: string;
  top: T;
  selectedId: string;
  openByDefault: (node: T) => boolean;
  onSelect: (node: T) => void;
  /** Called when a node is opened. */
  onOpen?: (node: T) => void;
}) {
  // Only what the user opened or closed; the rest follows from the selection.
  const [toggled, setToggled] = useState<Record<string, boolean>>({});
  const isOpen = (node: T) => toggled[node.id] ?? openByDefault(node);
  const canOpen = (node: T) => node.children.length > 0 || !!node.expandable;
  const setOpen = (node: T, open: boolean) => {
    setToggled((current) => ({ ...current, [node.id]: open }));
    if (open) onOpen?.(node);
  };

  function onKeyDown(event: KeyboardEvent<HTMLElement>, node: T) {
    const row = event.currentTarget;
    const rows = [...row.closest('[role=tree]')!.querySelectorAll<HTMLElement>('[role=treeitem]')];
    const index = rows.indexOf(row);
    const open = isOpen(node);
    const level = Number(row.getAttribute('aria-level'));

    if (event.key === 'ArrowDown') rows[index + 1]?.focus();
    else if (event.key === 'ArrowUp') rows[index - 1]?.focus();
    else if (event.key === 'Home') rows[0]?.focus();
    else if (event.key === 'End') rows.at(-1)?.focus();
    else if (event.key === 'ArrowRight' && canOpen(node)) {
      if (open && node.children.length) rows[index + 1]?.focus();
      else setOpen(node, true);
    } else if (event.key === 'ArrowLeft') {
      if (open && canOpen(node)) setOpen(node, false);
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

  function render(node: T, level: number) {
    const open = isOpen(node);
    const parent = canOpen(node);
    return (
      <li key={node.id} role="none">
        <div
          role="treeitem"
          aria-level={level}
          aria-selected={node.id === selectedId}
          aria-expanded={parent ? open : undefined}
          tabIndex={node.id === selectedId ? 0 : -1}
          style={{ paddingLeft: `${(level - 1) * 1}rem` }}
          onClick={() => onSelect(node)}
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
          {node.icon}
          {node.label}
        </div>
        {parent && open && <ul role="group">{node.children.map((c) => render(c, level + 1))}</ul>}
      </li>
    );
  }

  return (
    <ul role="tree" aria-label={label} className="tree">
      {render(top, 1)}
    </ul>
  );
}
