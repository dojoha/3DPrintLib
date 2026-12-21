/**
 * Themes of the user interface. A theme is a small set of colours; the style sheets only use
 * the CSS variables set here. The themes are kept in this browser (local storage).
 */
export const colorKeys = [
  'paper',
  'paperDeep',
  'field',
  'ink',
  'inkSoft',
  'line',
  'accent',
  'link',
  'mark',
] as const;
export type ColorKey = (typeof colorKeys)[number];

export interface Theme {
  id: string;
  name: string;
  scheme: 'dark' | 'light';
  /** Drafting grid in the background. */
  grid: boolean;
  /** Additional look beyond the colours (bevelled frames, title bars). */
  style?: 'cde';
  colors: Record<ColorKey, string>;
}

export const builtInThemes: Theme[] = [
  {
    id: 'blueprint',
    name: 'Blueprint',
    scheme: 'dark',
    grid: true,
    colors: {
      paper: '#0b3560',
      paperDeep: '#082a4d',
      field: '#0b3560',
      ink: '#eaf5ff',
      inkSoft: '#b5d3ee',
      line: '#bee0ff',
      accent: '#7fe0ff',
      link: '#7fe0ff',
      mark: '#ffd479',
    },
  },
  {
    id: 'daylight',
    name: 'Tageslicht',
    scheme: 'light',
    grid: true,
    colors: {
      paper: '#f6f9fc',
      paperDeep: '#e3ebf4',
      field: '#ffffff',
      ink: '#13263a',
      inkSoft: '#3b5878',
      line: '#4a6d94',
      accent: '#0a5f9e',
      link: '#0a5f9e',
      mark: '#b05a00',
    },
  },
  {
    id: 'graphite',
    name: 'Graphit',
    scheme: 'dark',
    grid: false,
    colors: {
      paper: '#1f2124',
      paperDeep: '#16181a',
      field: '#2c2f33',
      ink: '#ececec',
      inkSoft: '#b3b6ba',
      line: '#9aa0a6',
      accent: '#6cc4ff',
      link: '#6cc4ff',
      mark: '#ffd479',
    },
  },
  {
    id: 'beige',
    name: 'Bauplan Beige',
    scheme: 'light',
    grid: true,
    colors: {
      paper: '#efe6d2',
      paperDeep: '#f8f2e4',
      field: '#fbf7ec',
      ink: '#241b12',
      inkSoft: '#5e4e3a',
      line: '#8a7656',
      accent: '#9a3b12',
      link: '#1b3f73',
      mark: '#8a5a00',
    },
  },
  {
    id: 'unix-workstation',
    name: 'Unix-Workstation (CDE)',
    scheme: 'light',
    grid: false,
    style: 'cde',
    colors: {
      paper: '#899ca9',
      paperDeep: '#c3b4a8',
      field: '#e6ded2',
      ink: '#262522',
      inkSoft: '#514a44',
      line: '#514a44',
      accent: '#345e6b',
      link: '#253c55',
      mark: '#253c55',
    },
  },
  {
    id: 'contrast',
    name: 'Hoher Kontrast',
    scheme: 'dark',
    grid: false,
    colors: {
      paper: '#000000',
      paperDeep: '#0d0d0d',
      field: '#000000',
      ink: '#ffffff',
      inkSoft: '#f0f0f0',
      line: '#ffffff',
      accent: '#ffff00',
      link: '#ffff00',
      mark: '#00ffff',
    },
  },
];

export const defaultThemeId = 'blueprint';

const storageKey = 'printlib.theme';
const hex = /^#[0-9a-fA-F]{6}$/;

interface Stored {
  active: string;
  custom: Theme[];
}

function isTheme(value: unknown): value is Theme {
  if (typeof value !== 'object' || value === null) return false;
  const theme = value as Partial<Theme>;
  return (
    typeof theme.id === 'string' &&
    typeof theme.name === 'string' &&
    (theme.scheme === 'dark' || theme.scheme === 'light') &&
    typeof theme.grid === 'boolean' &&
    typeof theme.colors === 'object' &&
    theme.colors !== null &&
    colorKeys.every(
      (key) => key === 'link' || key === 'field' || hex.test(theme.colors?.[key] ?? ''),
    ) &&
    (theme.colors?.link === undefined || hex.test(theme.colors.link)) &&
    (theme.colors?.field === undefined || hex.test(theme.colors.field))
  );
}

/** Takes over an imported or stored theme only if it is complete; otherwise `null`. */
export function parseTheme(value: unknown): Theme | null {
  return isTheme(value)
    ? {
        id: value.id,
        name: value.name.trim().slice(0, 60) || 'Theme',
        scheme: value.scheme,
        grid: value.grid,
        ...(value.style === 'cde' ? { style: 'cde' as const } : {}),
        colors: Object.fromEntries(
          colorKeys.map((key) => [
            key,
            value.colors[key] ?? (key === 'field' ? value.colors.paperDeep : value.colors.accent),
          ]),
        ) as Record<ColorKey, string>,
      }
    : null;
}

export function loadThemes(): Stored {
  try {
    const raw = JSON.parse(localStorage.getItem(storageKey) ?? 'null') as Partial<Stored> | null;
    const custom = (Array.isArray(raw?.custom) ? raw.custom : [])
      .map(parseTheme)
      .filter((theme): theme is Theme => theme !== null)
      .filter((theme) => !builtInThemes.some((b) => b.id === theme.id));
    const active = typeof raw?.active === 'string' ? raw.active : defaultThemeId;
    return { active, custom };
  } catch {
    return { active: defaultThemeId, custom: [] };
  }
}

export function saveThemes(stored: Stored) {
  localStorage.setItem(storageKey, JSON.stringify(stored));
}

export function findTheme(stored: Stored): Theme {
  return (
    [...builtInThemes, ...stored.custom].find((theme) => theme.id === stored.active) ??
    builtInThemes[0]!
  );
}

const variables: Record<ColorKey, string> = {
  paper: '--paper',
  paperDeep: '--paper-deep',
  field: '--field',
  ink: '--ink',
  inkSoft: '--ink-soft',
  line: '',
  accent: '--accent',
  link: '--link',
  mark: '--mark',
};

export function applyTheme(theme: Theme) {
  const root = document.documentElement;
  for (const key of colorKeys) {
    const name = variables[key];
    if (name) root.style.setProperty(name, theme.colors[key]);
  }
  const line = theme.colors.line;
  root.style.setProperty('--line', `color-mix(in srgb, ${line} 45%, transparent)`);
  root.style.setProperty('--line-soft', `color-mix(in srgb, ${line} 18%, transparent)`);
  root.style.setProperty('--line-faint', `color-mix(in srgb, ${line} 7%, transparent)`);
  root.style.colorScheme = theme.scheme;
  root.dataset.grid = theme.grid ? 'on' : 'off';
  if (theme.style) root.dataset.style = theme.style;
  else delete root.dataset.style;
}

/** Sets the stored theme; called before the first rendering so that nothing flashes. */
export function applyStoredTheme() {
  applyTheme(findTheme(loadThemes()));
}

export function newThemeId() {
  return `custom-${crypto.randomUUID()}`;
}
