export interface NhEditorAnnotation {
  kind: 'text' | 'rectangle' | 'ellipse' | 'line' | 'freehand';
  text: string;
  color: string;
  x: number;
  y: number;
  width: number;
  height: number;
  size: number;
  angle?: number;
  points?: [number, number][];
  fitText?: boolean;
}

export interface NhEditorRegion {
  kind: 'blur' | 'pixelate';
  rect: [number, number, number, number];
  strength: number;
}

export interface NhEditorEdit {
  version: 1;
  crop: [number, number, number, number];
  rotation: number;
  flipX: boolean;
  flipY: boolean;
  brightness: number;
  contrast: number;
  saturation: number;
  sepia: number;
  vignette: number;
  outputWidth: number;
  trimStart: number;
  trimEnd: number;
  volume: number;
  annotations: NhEditorAnnotation[];
  straighten?: number;
  exposure?: number;
  temperature?: number;
  tint?: number;
  shadows?: number;
  highlights?: number;
  gamma?: number;
  regions?: NhEditorRegion[];
}

export interface NhEditorProject {
  format: 'newheap-media-project';
  version: 1;
  source: { name: string; size: number; sha256: string };
  edit: NhEditorEdit;
}

export interface NhEditorExport {
  file: File;
  project: NhEditorProject;
}

/** Override individual English labels with application translations. */
export type NhEditorLabels = Record<string, string>;
