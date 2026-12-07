import { CommonModule } from '@angular/common';
import { Component, ElementRef, EventEmitter, HostListener, Input, NgZone, OnChanges, OnDestroy, Output, ViewChild, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import init, { EditorSession } from './generated/runtime';
import { drawAnnotations, recordVideo, seekVideo, videoMimeType, waitForMedia } from './editor-browser';
import { editorLabels } from './editor.labels';
import { NhEditorAnnotation, NhEditorEdit, NhEditorExport, NhEditorLabels, NhEditorProject } from './editor.models';
import { EditorViewportComponent } from './editor-viewport.component';
import { EditorOverlayComponent } from './editor-overlay.component';
import { EditorTimelineComponent } from './editor-timeline.component';
import { CropRect, orientedCrop, rotatedOutputWidth, sourceCrop } from './editor-geometry';

let engineReady: Promise<unknown> | undefined;

@Component({
  selector: 'nh-media-editor',
  standalone: true,
  imports: [CommonModule, FormsModule, EditorViewportComponent, EditorOverlayComponent, EditorTimelineComponent],
  templateUrl: './nh-media-editor.component.html',
  styleUrl: './nh-media-editor.component.scss'
})
export class NhMediaEditorComponent implements OnChanges, OnDestroy {
  @Input() source: File | null = null;
  /**
   * Where the engine is loaded from. A page has one engine: the first editor that opens a file loads it, and later editors use that
   * engine whatever their own `wasmUrl` says. Set the same address for every editor of an application.
   */
  @Input() wasmUrl = '/nh-editors/nh_editor_core_bg.wasm';
  @Input() labels: NhEditorLabels = {};
  @Input() saveEnabled = false;
  @Input() allowOpen = true;
  /** Scope drafts to the signed-in user and media item. Empty disables local persistence. */
  @Input() draftKey = '';
  @Input() initialProject: NhEditorProject | null = null;
  @Output() readonly saveRequested = new EventEmitter<NhEditorExport>();
  @Output() readonly exported = new EventEmitter<NhEditorExport>();
  @ViewChild('preview', { static: true }) private preview!: ElementRef<HTMLCanvasElement>;
  @ViewChild(EditorViewportComponent) private viewport!: EditorViewportComponent;
  @ViewChild(EditorOverlayComponent) private overlay?: EditorOverlayComponent;

  private readonly zone = inject(NgZone);
  private readonly host = inject(ElementRef<HTMLElement>);
  private session?: EditorSession;
  private original?: EditorSession;
  private previewSession?: EditorSession;
  private cropCanvas?: HTMLCanvasElement;
  private image?: HTMLImageElement;
  private video?: HTMLVideoElement;
  url = '';
  private epoch = 0;
  private destroyed = false;
  private animation = 0;
  private operation?: AbortController;
  /** The last file chosen while a load or an export was running: it opens when that ends, so the editor never keeps an older file. */
  private pendingFile?: File;
  private fingerprint = '';
  private sourceCanvas?: HTMLCanvasElement;
  private exportCanvas?: HTMLCanvasElement;
  edit?: NhEditorEdit;
  file?: File;
  tab = 'transform';
  busy = false;
  exporting = false;
  error = '';
  message = '';
  progress = 0;
  duration = 0;
  position = 0;
  compare = false;
  selectedAnnotation = -1;
  annotationKind: NhEditorAnnotation['kind'] = 'text';
  /** Empty until someone types: a new text annotation then starts with the translated `default-text` label. */
  annotationText = '';
  annotationColor = '#ffffff';
  format = 'image/png';
  quality = 0.9;
  aspectRatio = 0;
  filterPreviews: Record<string, string> = {};
  overlayTool: 'select' | 'freehand' | 'blur' | 'pixelate' = 'select';
  readonly overlayTools = ['select', 'freehand', 'blur', 'pixelate'] as const;
  get viewportPan(): boolean { return !!this.viewport && (this.viewport.panMode || this.viewport.space); }
  panelOpen = true;
  frameInteracting = false;
  draftStatus = '';
  readonly advancedAdjustments = ['exposure', 'temperature', 'tint', 'shadows', 'highlights', 'gamma'] as const;
  readonly tabIcons: Record<string, string> = { transform: 'crop', adjust: 'sliders-horizontal', annotate: 'pencil-simple', export: 'export' };
  readonly tabs = ['transform', 'adjust', 'annotate', 'export'];
  readonly adjustments = ['brightness', 'contrast', 'saturation', 'sepia', 'vignette'] as const;
  readonly cropLabels = ['crop-x', 'crop-y', 'crop-w', 'crop-h'];

  get isVideo(): boolean { return !!this.video; }
  get canUndo(): boolean { return this.session?.can_undo() ?? false; }
  get canRedo(): boolean { return this.session?.can_redo() ?? false; }
  get videoSupported(): boolean { return !!videoMimeType(); }
  get annotation(): NhEditorAnnotation | undefined { return this.edit?.annotations[this.selectedAnnotation]; }
  get cropping(): boolean { return this.tab === 'transform' && !this.compare; }
  get visualCrop(): CropRect { return this.edit ? orientedCrop(this.edit) : [0, 0, 1, 1]; }
  get viewSize(): [number, number] {
    const [w, h] = this.sourceSize();
    if (this.compare || !this.edit) { return [w, h]; }
    if (this.cropping) { return this.edit.rotation % 180 ? [h, w] : [w, h]; }
    return this.session?.dimensions(w, h, 4096) as [number, number] ?? [w, h];
  }
  get outputSize(): string {
    return this.session?.dimensions(...this.sourceSize(), this.isVideo ? 1920 : 4096).join(' × ') ?? '';
  }

  label(key: string): string { return this.labels[key] ?? editorLabels[key] ?? key; }

  ngOnChanges(): void {
    if (this.source && this.source !== this.file) {
      void this.open(this.source);
    }
  }

  async choose(event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (file) {
      await this.open(file);
    }
  }

  async open(file: File): Promise<void> {
    if (this.busy) {
      this.pendingFile = file;
      return;
    }
    const current = ++this.epoch;
    this.busy = true;
    this.error = '';
    this.message = '';
    this.draftStatus = '';
    let candidateUrl = '';
    let candidateVideo: HTMLVideoElement | undefined;
    try {
      if (!/^image\/(jpeg|png|webp)$|^video\/(mp4|webm)$/.test(file.type) || file.size > 256 * 1024 * 1024) {
        throw new Error('unsupported-file');
      }
      // Revalidate the stable asset URL when a newly deployed editor loads its engine.
      engineReady ??= init({ module_or_path: new Request(this.wasmUrl, { cache: 'no-cache' }) }).catch(error => {
        engineReady = undefined;
        throw error;
      });
      try {
        await engineReady;
      } catch (error) {
        console.error('NewHeap editor engine', error);
        this.error = 'error-engine';
        return;
      }
      candidateUrl = URL.createObjectURL(file);
      let candidateImage: HTMLImageElement | undefined;
      if (file.type.startsWith('video/')) {
        candidateVideo = document.createElement('video');
        candidateVideo.preload = 'auto';
        candidateVideo.playsInline = true;
        const ready = waitForMedia(candidateVideo, 'loadeddata');
        candidateVideo.src = candidateUrl;
        await ready;
        // WebM recordings may omit duration metadata; seeking to the end lets the decoder resolve it.
        if (candidateVideo.duration === Infinity) {
          const durationKnown = waitForMedia(candidateVideo, 'durationchange');
          candidateVideo.currentTime = 1e10;
          await durationKnown;
          await seekVideo(candidateVideo, 0);
        }
        if (!Number.isFinite(candidateVideo.duration) || candidateVideo.duration <= 0 || candidateVideo.duration > 86400) {
          throw new Error('invalid-duration');
        }
      } else {
        candidateImage = new Image();
        candidateImage.src = candidateUrl;
        await candidateImage.decode();
      }
      const width = candidateVideo?.videoWidth ?? candidateImage!.naturalWidth;
      const height = candidateVideo?.videoHeight ?? candidateImage!.naturalHeight;
      if (!width || !height || width > 4096 || height > 4096) {
        throw new Error('dimensions-exceeded');
      }
      const hash = await crypto.subtle.digest('SHA-256', await file.arrayBuffer());
      if (this.destroyed || current !== this.epoch) {
        return;
      }
      this.releaseMedia();
      this.url = candidateUrl;
      candidateUrl = '';
      this.image = candidateImage;
      this.video = candidateVideo;
      candidateVideo = undefined;
      this.file = file;
      this.fingerprint = Array.from(new Uint8Array(hash), byte => byte.toString(16).padStart(2, '0')).join('');
      this.session = new EditorSession();
      this.original = new EditorSession();
      this.previewSession = new EditorSession();
      this.edit = JSON.parse(this.session.state()) as NhEditorEdit;
      this.duration = this.video?.duration ?? 0;
      this.position = 0;
      this.selectedAnnotation = -1;
      this.edit.outputWidth = width;
      this.edit.trimEnd = this.duration;
      this.session.commit(JSON.stringify(this.edit));
      this.session.clear_history();
      this.original.commit(JSON.stringify(this.edit));
      this.restoreDraft();
      this.aspectRatio = 0;
      this.viewport.fit();
      this.renderPreview();
      this.createFilterPreviews();
    } catch (error) {
      console.error('NewHeap editor load', error);
      this.error = 'error-load';
    } finally {
      if (candidateUrl) {
        URL.revokeObjectURL(candidateUrl);
      }
      if (candidateVideo) {
        candidateVideo.removeAttribute('src');
        candidateVideo.load();
      }
      if (current === this.epoch) {
        this.busy = false;
        this.openPending();
      }
    }
  }

  change(key: keyof NhEditorEdit, value: unknown): void {
    if (!this.edit || this.busy) {
      return;
    }

    if (key !== 'rotation') {
      this.commit({ ...this.edit, [key]: value });
      return;
    }

    if (this.aspectRatio > 0) {
      this.aspectRatio = 1 / this.aspectRatio;
    }
    // A quarter turn swaps the output's width and height: keep the export scale, not the upright width.
    const rotation = value as number;
    const [sourceW, sourceH] = this.sourceSize();
    this.commit({ ...this.edit, rotation, outputWidth: rotatedOutputWidth(this.edit, rotation, sourceW, sourceH) });
  }

  crop(index: number, value: number): void {
    if (!this.edit) { return; }
    this.aspectRatio = 0;
    const crop = [...this.edit.crop] as NhEditorEdit['crop'];
    crop[index] = value / 100;
    this.commit({ ...this.edit, crop });
  }

  aspect(ratio: number): void {
    if (!this.edit) { return; }
    this.aspectRatio = ratio;
    const [sourceW, sourceH] = this.sourceSize();
    const [width, height] = this.edit.rotation % 180 ? [sourceH, sourceW] : [sourceW, sourceH];
    let w = 1;
    let h = 1;
    if (ratio > 0) {
      const sourceRatio = width / height;
      if (sourceRatio > ratio) {
        w = ratio / sourceRatio;
      } else {
        h = sourceRatio / ratio;
      }
    }
    this.applyVisualCrop([(1 - w) / 2, (1 - h) / 2, w, h]);
  }

  applyVisualCrop(crop: CropRect): void {
    if (!this.edit) { return; }
    this.commit({ ...this.edit, crop: sourceCrop(crop, this.edit) });
  }

  selectTab(tab: string): void {
    this.finishAdjustment();
    this.tab = tab;
    this.panelOpen = true;
    this.viewport.fit();
    this.renderPreview();
    if (tab === 'adjust') { this.createFilterPreviews(); }
  }

  previewAdjustment(key: keyof NhEditorEdit, value: number): void {
    if (!this.edit || this.busy) { return; }
    this.edit = { ...this.edit, [key]: value };
    this.renderPreview();
  }

  finishAdjustment(): void {
    if (this.edit) { this.commit(this.edit); }
  }

  async expand(): Promise<void> {
    try {
      if (document.fullscreenElement === this.host.nativeElement) {
        await document.exitFullscreen();
      } else {
        await this.host.nativeElement.requestFullscreen();
      }
    } catch {
      this.message = 'fullscreen-unavailable';
    }
  }

  @HostListener('keydown', ['$event'])
  keyboard(event: KeyboardEvent): void {
    if ((event.target as HTMLElement).matches('input, textarea, select') || this.busy) { return; }
    if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'z') {
      event.preventDefault();
      this.history(event.shiftKey ? 'redo' : 'undo');
    }
  }

  preset(name: string): void {
    if (!this.edit) { return; }
    this.commit({ ...this.edit, brightness: 1, contrast: name === 'vivid' ? 1.15 : 1,
      saturation: name === 'mono' ? 0 : name === 'vivid' ? 1.3 : 1,
      sepia: name === 'warm' ? 0.4 : 0, vignette: 0 });
  }

  history(direction: 'undo' | 'redo' | 'reset'): void {
    if (!this.session || this.busy) { return; }
    this.overlay?.cancel();
    if (direction === 'reset') {
      this.session.commit(this.original!.state());
    } else {
      this.session[direction]();
    }
    this.viewport.cancelGesture();
    this.viewport.fit();
    this.refresh();
    this.persistDraft();
    const [sourceW, sourceH] = this.sourceSize();
    const [w, h] = this.edit!.rotation % 180 ? [sourceH, sourceW] : [sourceW, sourceH];
    const crop = this.visualCrop;
    if (direction === 'reset' || Math.abs(w * crop[2] / (h * crop[3]) - this.aspectRatio) > 0.00001) {
      this.aspectRatio = 0;
    }
  }

  commit(edit: NhEditorEdit): void {
    if (!this.session || this.busy) { return; }
    const previous = this.session.state();
    const invalidDuration = this.video && (edit.trimEnd > this.duration || edit.trimEnd <= edit.trimStart);
    const tooLarge = new TextEncoder().encode(JSON.stringify({ ...this.project(), edit })).length > 128000;
    const code = invalidDuration ? 'invalid-trim' : tooLarge ? 'project-too-large' : this.session.commit(JSON.stringify(edit));
    this.error = code ? 'error-edit' : '';
    if (!code && previous !== this.session.state()) { this.message = ''; }
    this.refresh();
    if (!code) { this.persistDraft(); }
  }

  previewOverlay(edit: NhEditorEdit): void {
    this.edit = edit;
    this.renderPreview();
  }

  frameInteraction(active: boolean): void {
    this.frameInteracting = active;
    this.renderPreview();
  }

  trim(range: [number, number]): void {
    if (this.edit) { this.commit({ ...this.edit, trimStart: range[0], trimEnd: range[1] }); }
  }

  duplicateAnnotation(): void {
    if (!this.edit || !this.annotation || this.edit.annotations.length >= 100) { return; }
    const item = structuredClone(this.annotation);
    item.x = Math.min(1 - item.width, item.x + .025);
    item.y = Math.min(1 - item.height, item.y + .025);
    this.commit({ ...this.edit, annotations: [...this.edit.annotations, item] });
    this.selectedAnnotation = this.edit.annotations.length - 1;
  }

  reorderAnnotation(delta: number): void {
    if (!this.edit || !this.annotation) { return; }
    const target = this.selectedAnnotation + delta;
    if (target < 0 || target >= this.edit.annotations.length) { return; }
    const annotations = [...this.edit.annotations];
    [annotations[target], annotations[this.selectedAnnotation]] = [annotations[this.selectedAnnotation], annotations[target]];
    this.commit({ ...this.edit, annotations });
    this.selectedAnnotation = target;
  }

  regionStrength(index: number, value: number): void {
    if (!this.edit) { return; }
    this.commit({ ...this.edit, regions: this.edit.regions?.map((r, i) => i === index ? { ...r, strength: value } : r) });
  }

  removeRegion(index: number): void {
    if (this.edit) { this.commit({ ...this.edit, regions: this.edit.regions?.filter((_, i) => i !== index) }); }
  }

  private refresh(): void {
    this.edit = JSON.parse(this.session!.state()) as NhEditorEdit;
    this.selectedAnnotation = Math.min(this.selectedAnnotation, this.edit.annotations.length - 1);
    this.compare = false;
    this.renderPreview();
  }

  addAnnotation(): void {
    if (!this.edit) { return; }
    this.overlayTool = 'select';
    const text = this.annotationText.trim() ? this.annotationText : this.label('default-text');
    const annotation: NhEditorAnnotation = { kind: this.annotationKind, text,
      color: this.annotationColor, x: 0.1, y: 0.1, width: 0.3, height: 0.2, size: 0.05, fitText: true };
    this.commit({ ...this.edit, annotations: [...this.edit.annotations, annotation] });
    this.selectedAnnotation = this.edit.annotations.length - 1;
  }

  updateAnnotation(key: keyof NhEditorAnnotation, value: unknown): void {
    if (!this.edit || !this.annotation) { return; }
    const annotations = this.edit.annotations.map((item, index) =>
      index === this.selectedAnnotation ? { ...item, [key]: value } : item);
    this.commit({ ...this.edit, annotations });
  }

  removeAnnotation(): void {
    if (!this.edit) { return; }
    this.commit({ ...this.edit, annotations: this.edit.annotations.filter((_, index) => index !== this.selectedAnnotation) });
  }

  toggleCompare(): void {
    this.compare = !this.compare;
    this.viewport.fit();
    this.renderPreview();
  }

  async play(): Promise<void> {
    if (!this.video || !this.edit || this.busy) { return; }
    try {
      if (!this.video.paused) {
        this.video.pause();
        return;
      }
      if (this.position < this.edit.trimStart || this.position >= this.edit.trimEnd) {
        await seekVideo(this.video, this.edit.trimStart);
      }
      this.video.volume = this.edit.volume;
      await this.video.play();
      this.zone.runOutsideAngular(() => {
        const tick = () => {
          if (!this.video || this.video.paused || this.destroyed) { return; }
          this.position = this.video.currentTime;
          this.renderPreview();
          if (this.position >= this.edit!.trimEnd) {
            this.video.pause();
          }
          this.animation = requestAnimationFrame(tick);
        };
        cancelAnimationFrame(this.animation);
        tick();
      });
    } catch (error) {
      console.error('NewHeap editor playback', error);
      this.error = 'error-load';
    }
  }

  async seek(value: number): Promise<void> {
    if (!this.video || this.busy) { return; }
    try {
      this.video.pause();
      await seekVideo(this.video, value);
      this.position = value;
      this.renderPreview();
    } catch (error) {
      console.error('NewHeap editor seek', error);
      this.error = 'error-load';
    }
  }

  private sourceSize(): [number, number] {
    return [this.video?.videoWidth ?? this.image?.naturalWidth ?? 1,
      this.video?.videoHeight ?? this.image?.naturalHeight ?? 1];
  }

  private renderFrame(target: HTMLCanvasElement, source: CanvasImageSource, limit: number, original = false, draft?: NhEditorEdit): void {
    const session = original ? this.original! : draft ? this.previewSession! : this.session!;
    if (draft) {
      session.commit(JSON.stringify(draft));
      session.clear_history();
    }
    const [width, height] = this.sourceSize();
    const scale = Math.min(1, limit / Math.max(width, height));
    this.sourceCanvas ??= document.createElement('canvas');
    const input = this.sourceCanvas;
    const sw = Math.max(1, Math.round(width * scale));
    const sh = Math.max(1, Math.round(height * scale));
    if (input.width !== sw || input.height !== sh) {
      input.width = sw;
      input.height = sh;
    }
    const context = input.getContext('2d', { willReadFrequently: true })!;
    context.clearRect(0, 0, sw, sh);
    context.drawImage(source, 0, 0, sw, sh);
    const pixels = context.getImageData(0, 0, sw, sh);
    const [ow, oh] = session.dimensions(sw, sh, limit);
    const result = session.render(new Uint8Array(pixels.data.buffer), sw, sh, limit);
    if (target.width !== ow || target.height !== oh) {
      target.width = ow;
      target.height = oh;
    }
    const output = target.getContext('2d')!;
    output.putImageData(new ImageData(new Uint8ClampedArray(result), ow, oh), 0, 0);
    if (!original) {
      drawAnnotations(output, (draft ?? this.edit!).annotations);
    }
  }

  renderPreview(): void {
    const source = this.video ?? this.image;
    if (source && this.session && !this.destroyed) {
      const target = this.preview.nativeElement;
      if (this.cropping && this.edit) {
        this.renderFrame(target, source, 960, false, { ...this.edit, crop: [0, 0, 1, 1], outputWidth: 4096, vignette: 0, annotations: [], regions: [] });
        if (this.frameInteracting) { return; }
        // Render the selection with the export geometry so overlays and vignette remain faithful.
        this.cropCanvas ??= document.createElement('canvas');
        this.renderFrame(this.cropCanvas, source, 960, false, this.edit);
        const [x, y, w, h] = this.visualCrop;
        target.getContext('2d')!.drawImage(this.cropCanvas, x * target.width, y * target.height, w * target.width, h * target.height);
      } else {
        this.renderFrame(target, source, 960, this.compare, this.compare ? undefined : this.edit);
      }
    }
  }

  private createFilterPreviews(): void {
    const source = this.video ?? this.image;
    if (!source || !this.edit) { return; }
    const canvas = document.createElement('canvas');
    for (const name of ['original', 'mono', 'warm', 'vivid']) {
      this.renderFrame(canvas, source, 140, false, { ...this.edit, brightness: 1,
        contrast: name === 'vivid' ? 1.15 : 1, saturation: name === 'mono' ? 0 : name === 'vivid' ? 1.3 : 1,
        sepia: name === 'warm' ? 0.4 : 0, vignette: 0, annotations: [] });
      this.filterPreviews[name] = canvas.toDataURL('image/png');
    }
  }

  private project(): NhEditorProject {
    return { format: 'newheap-media-project', version: 1,
      source: { name: this.file!.name, size: this.file!.size, sha256: this.fingerprint },
      edit: JSON.parse(this.session!.state()) as NhEditorEdit };
  }

  private get storageKey(): string { return `nh-editor:${this.draftKey}:${this.fingerprint}`; }

  private persistDraft(): void {
    if (!this.draftKey || !this.session || !this.file) { return; }
    try {
      const value = JSON.stringify(this.project());
      if (new TextEncoder().encode(value).length > 128000) { throw new Error('project-too-large'); }
      localStorage.setItem(this.storageKey, value);
      this.draftStatus = 'draft-saved';
    } catch {
      this.draftStatus = 'draft-unavailable';
    }
  }

  private restoreDraft(): void {
    let local: string | null = null;
    if (this.draftKey) {
      try {
        local = localStorage.getItem(this.storageKey);
      } catch {
        this.draftStatus = 'draft-unavailable';
      }
    }
    try {
      const project = local ? JSON.parse(local) as NhEditorProject : this.initialProject;
      if (!project) { return; }
      if (new TextEncoder().encode(JSON.stringify(project)).length > 128000
        || project.format !== 'newheap-media-project' || project.version !== 1
        || project.source?.sha256 !== this.fingerprint || !project.edit
        || (this.video && (project.edit.trimEnd > this.duration || project.edit.trimEnd <= project.edit.trimStart))
        || this.session!.commit(JSON.stringify(project.edit))) {
        throw new Error('project-mismatch');
      }
      this.session!.clear_history();
      this.edit = JSON.parse(this.session!.state()) as NhEditorEdit;
      this.draftStatus = local ? 'draft-restored' : 'project-restored';
    } catch {
      this.error = 'error-project';
    }
  }

  saveProject(): void {
    this.download(new Blob([JSON.stringify(this.project())], { type: 'application/json' }), `${this.file!.name}.nh-edit.json`);
  }

  async restoreProject(event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file || !this.session || this.busy) { return; }
    try {
      if (file.size > 128000) { throw new Error('project-too-large'); }
      const project = JSON.parse(await file.text()) as NhEditorProject;
      if (project.format !== 'newheap-media-project' || project.version !== 1 || !project.edit
        || project.source?.sha256 !== this.fingerprint) { throw new Error('project-mismatch'); }
      this.aspectRatio = 0;
      this.viewport.fit();
      this.commit(project.edit);
      if (this.error) { this.error = 'error-project'; }
    } catch (error) {
      console.error('NewHeap editor project', error);
      this.error = 'error-project';
    }
  }

  async exportMedia(save: boolean): Promise<void> {
    if (!this.session || !this.edit || !this.file || this.busy) { return; }
    this.finishAdjustment();
    this.video?.pause();
    this.busy = true;
    this.exporting = true;
    this.progress = 0;
    this.error = '';
    this.message = '';
    this.operation = new AbortController();
    try {
      this.exportCanvas ??= document.createElement('canvas');
      let blob: Blob;
      if (this.video) {
        const mimeType = videoMimeType();
        if (!mimeType) { throw new Error('video-unsupported'); }
        blob = await recordVideo({ url: this.url, start: this.edit.trimStart, end: this.edit.trimEnd,
          volume: this.edit.volume, mimeType, signal: this.operation.signal,
          render: video => { this.renderFrame(this.exportCanvas!, video, 1920); return this.exportCanvas!; },
          progress: value => { this.progress = Math.round(value * 100); } });
      } else {
        this.renderFrame(this.exportCanvas, this.image!, 4096);
        if (this.format === 'image/jpeg') {
          const context = this.exportCanvas.getContext('2d')!;
          context.save();
          context.globalCompositeOperation = 'destination-over';
          context.fillStyle = '#ffffff';
          context.fillRect(0, 0, this.exportCanvas.width, this.exportCanvas.height);
          context.restore();
        }
        blob = await new Promise<Blob>((resolve, reject) => this.exportCanvas!.toBlob(
          value => value ? resolve(value) : reject(new Error('image-encode-failed')), this.format, this.quality));
      }
      this.operation.signal.throwIfAborted();
      if (this.destroyed) { return; }
      const extension = blob.type.startsWith('video/mp4') ? 'mp4' : blob.type.startsWith('video/') ? 'webm'
        : blob.type === 'image/jpeg' ? 'jpg' : blob.type === 'image/webp' ? 'webp' : 'png';
      // A recorder reports its codecs (`video/webm;codecs=vp9,opus`); the file carries the plain media type a server checks.
      const type = blob.type.split(';')[0].trim();
      const file = new File([blob], `${this.file.name.replace(/\.[^.]+$/, '')}-edited.${extension}`, { type });
      const result: NhEditorExport = { file, project: this.project() };
      this.exported.emit(result);
      if (save) {
        this.saveRequested.emit(result);
      } else {
        this.download(file, file.name);
      }
      this.message = 'ready';
    } catch (error) {
      if (error instanceof DOMException && error.name === 'AbortError') {
        this.message = 'cancelled';
      } else {
        console.error('NewHeap editor export', error);
        this.error = 'error-export';
      }
    } finally {
      this.busy = false;
      this.exporting = false;
      this.operation = undefined;
      this.openPending();
    }
  }

  cancel(): void { this.operation?.abort(); }

  /** Opens a file that was chosen while the editor was busy, unless it is the one already open. */
  private openPending(): void {
    const file = this.pendingFile;
    this.pendingFile = undefined;
    if (file && file !== this.file && !this.destroyed) {
      void this.open(file);
    }
  }

  private download(blob: Blob, name: string): void {
    const url = URL.createObjectURL(blob);
    const anchor = document.createElement('a');
    anchor.href = url;
    anchor.download = name;
    anchor.click();
    setTimeout(() => URL.revokeObjectURL(url), 30000);
  }

  private releaseMedia(): void {
    cancelAnimationFrame(this.animation);
    this.video?.pause();
    if (this.video) {
      this.video.removeAttribute('src');
      this.video.load();
    }
    this.video = undefined;
    this.image = undefined;
    if (this.url) { URL.revokeObjectURL(this.url); }
    this.url = '';
    this.session?.free();
    this.original?.free();
    this.previewSession?.free();
    this.session = undefined;
    this.original = undefined;
    this.previewSession = undefined;
  }

  ngOnDestroy(): void {
    this.destroyed = true;
    this.epoch++;
    this.operation?.abort();
    this.releaseMedia();
  }
}
