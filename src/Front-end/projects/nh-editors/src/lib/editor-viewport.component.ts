import { CommonModule } from '@angular/common';
import { AfterViewInit, Component, ElementRef, EventEmitter, Input, NgZone, OnChanges, OnDestroy, Output, ViewChild, inject } from '@angular/core';
import { CropHandle, CropRect, clamp, moveCrop } from './editor-geometry';
import { NhEditorLabels } from './editor.models';
import { editorLabels } from './editor.labels';

@Component({
  selector: 'nh-editor-viewport',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './editor-viewport.component.html',
  styleUrl: './editor-viewport.component.scss'
})
export class EditorViewportComponent implements AfterViewInit, OnChanges, OnDestroy {
  @Input() width = 1;
  @Input() height = 1;
  @Input() crop: CropRect = [0, 0, 1, 1];
  @Input() cropping = false;
  @Input() ready = false;
  @Input() disabled = false;
  @Input() ratio = 0;
  @Input() labels: NhEditorLabels = {};
  @Output() readonly cropChanged = new EventEmitter<CropRect>();
  @Output() readonly interactionChanged = new EventEmitter<boolean>();
  @ViewChild('stage', { static: true }) private stage!: ElementRef<HTMLDivElement>;

  readonly handles: CropHandle[] = ['nw', 'n', 'ne', 'e', 'se', 's', 'sw', 'w'];
  zoom = 1;
  panX = 0;
  panY = 0;
  panMode = false;
  grid = true;
  space = false;
  stageWidth = 600;
  stageHeight = 440;
  draft?: CropRect;
  frame?: CropRect;
  private frameStart?: { zoom: number; x: number; y: number };
  private wheelTimer?: ReturnType<typeof setTimeout>;
  private observer?: ResizeObserver;
  private readonly zone = inject(NgZone);
  private pointers = new Map<number, { x: number; y: number }>();
  private gesture?: { id: number; kind: CropHandle | 'pan'; x: number; y: number; crop: CropRect; panX: number; panY: number };
  private pinch?: { distance: number; zoom: number; x: number; y: number };

  get selection(): CropRect { return this.draft ?? this.crop; }
  get interacting(): boolean { return !!this.gesture || !!this.pinch; }
  get fitScale(): number { return Math.min(Math.max(1, this.stageWidth - 64) / this.width, Math.max(1, this.stageHeight - 64) / this.height); }
  get imageWidth(): number { return Math.max(1, this.width * this.fitScale * this.zoom); }
  get imageHeight(): number { return Math.max(1, this.height * this.fitScale * this.zoom); }
  get imageLeft(): number { return (this.stageWidth - this.imageWidth) / 2 + this.panX; }
  get imageTop(): number { return (this.stageHeight - this.imageHeight) / 2 + this.panY; }
  get selectionSize(): string { return `${Math.round(this.width * this.selection[2])} × ${Math.round(this.height * this.selection[3])}`; }
  label(key: string): string { return this.labels[key] ?? editorLabels[key] ?? key; }

  ngAfterViewInit(): void {
    this.observer = new ResizeObserver(entries => {
      this.zone.run(() => {
        this.stageWidth = entries[0].contentRect.width;
        this.stageHeight = entries[0].contentRect.height;
        if (this.frame && !this.interacting) {
          this.frame = undefined;
          this.toggleFrame();
        }
        this.boundPan();
      });
    });
    this.observer.observe(this.stage.nativeElement);
  }

  ngOnChanges(): void {
    if (this.disabled || !this.ready) {
      this.cancelGesture();
    }
    if (!this.cropping) {
      this.frame = undefined;
    }
    this.boundPan();
  }

  fit(): void {
    this.cancelGesture();
    this.frame = undefined;
    this.zoom = 1;
    this.panX = 0;
    this.panY = 0;
  }

  fitSelection(): void {
    this.frame = undefined;
    const [x, y, w, h] = this.crop;
    this.zoom = clamp(Math.min((this.stageWidth - 80) / (this.width * w),
      (this.stageHeight - 80) / (this.height * h)) / this.fitScale, 1, 8);
    this.panX = (0.5 - x - w / 2) * this.imageWidth;
    this.panY = (0.5 - y - h / 2) * this.imageHeight;
    this.boundPan();
  }

  setZoom(value: number, x = this.stageWidth / 2, y = this.stageHeight / 2): void {
    if (this.disabled || !this.ready) { return; }
    const u = (x - this.imageLeft) / this.imageWidth;
    const v = (y - this.imageTop) / this.imageHeight;
    this.beginFrame();
    this.zoom = clamp(value, this.minimumZoom(), 8);
    this.panX = x - this.stageWidth / 2 + (0.5 - u) * this.imageWidth;
    this.panY = y - this.stageHeight / 2 + (0.5 - v) * this.imageHeight;
    this.boundPan();
    if (this.frame) {
      clearTimeout(this.wheelTimer);
      this.wheelTimer = setTimeout(() => this.commitFrame(), 180);
    }
  }

  toggleFrame(): void {
    this.commitFrame();
    if (this.frame) {
      this.frame = undefined;
      return;
    }
    this.fitSelection();
    const [x, y, w, h] = this.crop;
    this.frame = [this.imageLeft + x * this.imageWidth, this.imageTop + y * this.imageHeight,
      w * this.imageWidth, h * this.imageHeight];
  }

  private minimumZoom(): number {
    return this.frame ? Math.max(1, this.frame[2] / (this.width * this.fitScale), this.frame[3] / (this.height * this.fitScale)) : 1;
  }

  private beginFrame(): void {
    if (this.frame && !this.frameStart) {
      this.frameStart = { zoom: this.zoom, x: this.panX, y: this.panY };
      this.interactionChanged.emit(true);
    }
  }

  private commitFrame(): void {
    clearTimeout(this.wheelTimer);
    const crop = this.draft;
    this.frameStart = undefined;
    this.draft = undefined;
    if (this.frame && crop) {
      this.cropChanged.emit(crop);
    }
    this.interactionChanged.emit(false);
  }

  wheel(event: WheelEvent): void {
    if (this.disabled || !this.ready || this.gesture) { return; }
    event.preventDefault();
    this.beginFrame();
    const rect = this.stage.nativeElement.getBoundingClientRect();
    const delta = event.deltaY * (event.deltaMode === 1 ? 16 : event.deltaMode === 2 ? this.stageHeight : 1);
    this.setZoom(this.zoom * Math.exp(-clamp(delta, -120, 120) * 0.003), event.clientX - rect.left, event.clientY - rect.top);
  }

  pointerDown(event: PointerEvent): void {
    if (this.disabled || !this.ready || (event.button !== 0 && event.button !== 1)) { return; }
    const target = event.target as HTMLElement;
    const handle = target.closest<HTMLElement>('[data-handle]')?.dataset['handle'] as CropHandle | undefined;
    if (!handle && !this.panMode && !this.space && event.button !== 1 && !this.cropping && target.tagName === 'CANVAS') {
      return;
    }
    event.preventDefault();
    this.stage.nativeElement.focus({ preventScroll: true });
    this.beginFrame();
    this.stage.nativeElement.setPointerCapture(event.pointerId);
    this.pointers.set(event.pointerId, { x: event.clientX, y: event.clientY });
    if (this.pointers.size === 2) {
      this.draft = undefined;
      this.gesture = undefined;
      const [a, b] = [...this.pointers.values()];
      const rect = this.stage.nativeElement.getBoundingClientRect();
      this.pinch = { distance: Math.max(1, Math.hypot(b.x - a.x, b.y - a.y)), zoom: this.zoom,
        x: ((a.x + b.x) / 2 - rect.left - this.imageLeft) / this.imageWidth,
        y: ((a.y + b.y) / 2 - rect.top - this.imageTop) / this.imageHeight };
      return;
    }
    if (this.pointers.size > 2) { return; }
    this.gesture = { id: event.pointerId, kind: this.frame || this.panMode || this.space || event.button === 1 ? 'pan' : handle ?? 'pan',
      x: event.clientX, y: event.clientY, crop: [...this.crop], panX: this.panX, panY: this.panY };
  }

  pointerMove(event: PointerEvent): void {
    if (!this.pointers.has(event.pointerId)) { return; }
    this.pointers.set(event.pointerId, { x: event.clientX, y: event.clientY });
    if (this.pinch && this.pointers.size >= 2) {
      const [a, b] = [...this.pointers.values()];
      const rect = this.stage.nativeElement.getBoundingClientRect();
      this.zoom = clamp(this.pinch.zoom * Math.hypot(b.x - a.x, b.y - a.y) / this.pinch.distance, this.minimumZoom(), 8);
      this.panX = (a.x + b.x) / 2 - rect.left - this.stageWidth / 2 + (0.5 - this.pinch.x) * this.imageWidth;
      this.panY = (a.y + b.y) / 2 - rect.top - this.stageHeight / 2 + (0.5 - this.pinch.y) * this.imageHeight;
      this.boundPan();
      return;
    }
    const gesture = this.gesture;
    if (!gesture || gesture.id !== event.pointerId) { return; }
    const dx = event.clientX - gesture.x;
    const dy = event.clientY - gesture.y;
    if (gesture.kind === 'pan') {
      this.panX = gesture.panX + dx;
      this.panY = gesture.panY + dy;
      this.boundPan();
    } else {
      const ratio = this.ratio > 0 ? this.ratio * this.height / this.width : event.shiftKey ? gesture.crop[2] / gesture.crop[3] : 0;
      this.draft = moveCrop(gesture.crop, gesture.kind, dx / this.imageWidth, dy / this.imageHeight, ratio);
    }
  }

  pointerUp(event: PointerEvent): void {
    if (!this.pointers.has(event.pointerId)) { return; }
    const crop = this.draft;
    if (this.frame && event.type === 'pointerup') {
      this.commitFrame();
      this.cancelGesture();
      return;
    }
    const commit = event.type === 'pointerup' && !this.pinch && !!crop;
    this.cancelGesture();
    if (commit) { this.cropChanged.emit(crop!); }
  }

  keyDown(event: KeyboardEvent): void {
    if (this.disabled || !this.ready) { return; }
    if (event.code === 'Space' && !(event.target as HTMLElement).closest('input, textarea, select, button')) {
      event.preventDefault();
      this.space = true;
    }
    if (event.key === 'Escape') { this.cancelGesture(); }
    const handle = (event.target as HTMLElement).dataset['handle'] as CropHandle | undefined;
    if (!handle || !event.key.startsWith('Arrow')) { return; }
    event.preventDefault();
    event.stopPropagation();
    const step = event.shiftKey ? 10 : 1;
    const dx = event.key === 'ArrowLeft' ? -step / this.width : event.key === 'ArrowRight' ? step / this.width : 0;
    const dy = event.key === 'ArrowUp' ? -step / this.height : event.key === 'ArrowDown' ? step / this.height : 0;
    if (this.frame) {
      this.beginFrame();
      this.panX += dx * this.imageWidth;
      this.panY += dy * this.imageHeight;
      this.boundPan();
      this.commitFrame();
      return;
    }
    this.cropChanged.emit(moveCrop(this.crop, handle, dx, dy, this.ratio * this.height / this.width));
  }

  cancelGesture(): void {
    clearTimeout(this.wheelTimer);
    if (this.frameStart) {
      this.zoom = this.frameStart.zoom;
      this.panX = this.frameStart.x;
      this.panY = this.frameStart.y;
      this.frameStart = undefined;
      this.interactionChanged.emit(false);
    }
    const ids = [...this.pointers.keys()];
    this.pointers.clear();
    this.gesture = undefined;
    this.pinch = undefined;
    this.draft = undefined;
    for (const id of ids) {
      if (this.stage.nativeElement.hasPointerCapture(id)) { this.stage.nativeElement.releasePointerCapture(id); }
    }
  }

  private boundPan(): void {
    if (this.frame) {
      const [left, top, w, h] = this.frame;
      this.zoom = Math.max(this.zoom, this.minimumZoom());
      this.panX = clamp(this.panX, left + w - (this.stageWidth + this.imageWidth) / 2, left - (this.stageWidth - this.imageWidth) / 2);
      this.panY = clamp(this.panY, top + h - (this.stageHeight + this.imageHeight) / 2, top - (this.stageHeight - this.imageHeight) / 2);
      this.draft = [clamp((left - this.imageLeft) / this.imageWidth, 0, 1), clamp((top - this.imageTop) / this.imageHeight, 0, 1),
        w / this.imageWidth, h / this.imageHeight];
      return;
    }
    const x = Math.max(0, this.imageWidth / 2 - 24);
    const y = Math.max(0, this.imageHeight / 2 - 24);
    this.panX = clamp(this.panX, -x, x);
    this.panY = clamp(this.panY, -y, y);
  }

  ngOnDestroy(): void {
    this.cancelGesture();
    this.observer?.disconnect();
  }
}
