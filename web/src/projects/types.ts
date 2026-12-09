export interface Project {
  id: string;
  name: string;
  description: string;
  notes: string;
  categoryId: string | null;
  categoryName: string | null;
  tags: string[];
  links: { title: string; url: string }[];
  coverFileId: string | null;
  files: number;
  trashed: number;
}

export interface ProjectTreeEntry {
  id: string;
  name: string;
  folders: string[];
  trashed: number;
}

export interface ProjectFile {
  id: string;
  name: string;
  folder: string;
  sizeBytes: number;
  updatedAtUtc: string;
  deletedAtUtc: string | null;
  isImage: boolean;
  modelId: string | null;
  thumbnailVersion: string | null;
}

export interface FolderEntry {
  name: string;
  path: string;
  files: number;
  folders: number;
}

export interface FolderListing {
  folder: string;
  folders: FolderEntry[];
  files: ProjectFile[];
}
