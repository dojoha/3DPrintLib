import i18n from '../i18n';
export type ModelFormat = 'Stl' | 'ThreeMf' | 'Gcode' | 'Scad';
export type FileStatus = 'Available' | 'Missing' | 'Changed';

export interface LibraryFile {
  id: string;
  name: string;
  path: string;
  root: string;
  format: ModelFormat;
  status: FileStatus;
  sizeBytes: number;
  categoryId: string | null;
  categoryName: string | null;
  tags: string[];
  thumbnailVersion: string | null;
  createdAtUtc: string;
  /** Set for the models of a project. */
  projectId?: string | null;
  stage: ModelStage;
  isFavorite: boolean;
  wantToPrint: boolean;
  printCount: number;
  failedCount: number;
  lastPrintedAtUtc: string | null;
  photoCount: number;
  versionGroupId: string | null;
  versionLabel: string;
}

export interface PrintSettings {
  layerHeightMm: number | null;
  infillPercent: number | null;
  supports: boolean | null;
  nozzleDiameterMm: number | null;
  wallLoops: number | null;
  material: string | null;
  printer: string | null;
}

export interface FileDetail {
  file: LibraryFile;
  description: string;
  notes: string;
  links: { title: string; url: string }[];
  printSettings: PrintSettings;
  triangleCount: number;
  dimensions: { x: number; y: number; z: number } | null;
  metadata: Record<string, string>;
  sha256: string;
  author: string;
  sourceUrl: string;
  license: string;
  /** Set if the model belongs to a project; it is managed there. */
  project: { projectId: string; projectName: string; folder: string; fileName: string } | null;
}

/** A short-lived address of a ZIP with several files. */
export interface ArchiveLink {
  path: string;
  files: number;
}

export interface Category {
  id: string;
  name: string;
}

export interface LibraryConfig {
  maximumUploadMegabytes: number;
  previewWarningMegabytes: number;
}

export const formatNames: Record<ModelFormat, string> = {
  Stl: 'STL',
  ThreeMf: '3MF',
  Gcode: 'G-Code',
  Scad: 'OpenSCAD',
};
export const fileStatuses: FileStatus[] = ['Available', 'Missing', 'Changed'];

export function formatSize(bytes: number) {
  const format = (value: number, unit: string) =>
    `${value.toLocaleString(i18n.language, { maximumFractionDigits: 1 })} ${unit}`;
  if (bytes < 1024) return format(bytes, 'B');
  if (bytes < 1024 * 1024) return format(bytes / 1024, 'KB');
  return format(bytes / 1024 / 1024, 'MB');
}

export type ModelStage = 'None' | 'Idea' | 'Tested' | 'Proven' | 'Rejected';
export const modelStages: ModelStage[] = ['None', 'Idea', 'Tested', 'Proven', 'Rejected'];
