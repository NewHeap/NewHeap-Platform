import { Component, ElementRef, EventEmitter, Input, Output, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { NhEditorAnnotation, NhEditorEdit, NhEditorLabels } from './editor.models';
import { editorLabels } from './editor.labels';
import { clamp } from './editor-geometry';

@Component({
  selector: 'nh-editor-overlay',
  standalone: true,
  imports: [FormsModule],
  template: `
    <div class="surface" tabindex="0" [class.drawing]="tool !== 'select'" (pointerdown)="down($event)" (dblclick)="selected >= 0 && editText(selected)"
      (pointermove)="move($event)" (pointerup)="up($event)" (pointercancel)="cancel()" (keydown)="key($event)">
      @for (a of edit.annotations; track $index) {
        <div class="object" [class.selected]="selected === $index" [style.left.%]="a.x * 100" [style.top.%]="a.y * 100"
          [style.width.%]="a.width * 100" [style.height.%]="a.height * 100" [style.transform]="'rotate(' + (a.angle || 0) + 'deg)'">
          <button class="hit" [attr.data-index]="$index" [attr.aria-label]="label(a.kind)" (focus)="selectedChange.emit($index)"></button>
          @if (selected === $index && tool === 'select') {
            <button class="resize" data-action="resize" [attr.data-index]="$index" [attr.aria-label]="label('resize')" [title]="label('resize')"></button>
            <button class="rotate" data-action="rotate" [attr.data-index]="$index" [attr.aria-label]="label('rotate')" [title]="label('rotate')"><i class="ph ph-arrow-clockwise" aria-hidden="true"></i></button>
          }
        </div>
      }
      @for (r of edit.regions || []; track $index) {
        <div class="region" [style.left.%]="r.rect[0] * 100" [style.top.%]="r.rect[1] * 100" [style.width.%]="r.rect[2] * 100" [style.height.%]="r.rect[3] * 100"></div>
      }
      @if (guideX) { <div class="guide vertical"></div> }
      @if (guideY) { <div class="guide horizontal"></div> }
      @if (textIndex >= 0) {
        <div class="text-editor" (pointerdown)="$event.stopPropagation()">
          <input autofocus maxlength="500" [attr.aria-label]="label('text')" [(ngModel)]="text">
          <button type="button" (click)="finishText()">{{ label('finish') }}</button>
        </div>
      }
    </div>`,
  styles: [`
    :host { position: absolute; inset: 0; display: block; }
    .surface { position: absolute; inset: 0; touch-action: none; }
    .drawing { cursor: crosshair; }
    .object { position: absolute; pointer-events: none; box-sizing: border-box; }
    .object.selected { outline: 1px solid #fff; box-shadow: 0 0 0 2px #022962; }
    button { color: #fff; border: 1px solid #022962; background: #022962; cursor: pointer; }
    button:focus-visible { outline: 3px solid #ff6700; outline-offset: 3px; }
    .hit { position: absolute; inset: 0; border: 0; background: transparent; pointer-events: auto; cursor: move; }
    .drawing .hit { pointer-events: none; }
    .resize, .rotate { position: absolute; width: 24px; height: 24px; border: 2px solid #fff; border-radius: 50%; pointer-events: auto; }
    .resize { right: -12px; bottom: -12px; cursor: nwse-resize; }
    .rotate { left: calc(50% - 12px); top: -34px; }
    .region { position: absolute; border: 1px dashed #fff; pointer-events: none; box-sizing: border-box; }
    .guide { position: absolute; background: #ff6700; pointer-events: none; }
    .vertical { left: 50%; top: 0; bottom: 0; width: 1px; }
    .horizontal { top: 50%; left: 0; right: 0; height: 1px; }
    .text-editor { position: absolute; left: 5%; right: 5%; bottom: 12px; display: flex; gap: 8px; background: #11151c; padding: 12px; border-radius: 12px; }
    .text-editor input { min-width: 0; flex: 1; font: inherit; }
  `]
})
export class EditorOverlayComponent {
  @Input({ required: true }) edit!: NhEditorEdit;
  @Input() selected = -1;
  @Input() tool: 'select' | 'freehand' | 'blur' | 'pixelate' = 'select';
  @Input() color = '#ffffff';
  @Input() disabled = false;
  @Input() labels: NhEditorLabels = {};
  @Output() readonly selectedChange = new EventEmitter<number>();
  @Output() readonly preview = new EventEmitter<NhEditorEdit>();
  @Output() readonly committed = new EventEmitter<NhEditorEdit>();
  private readonly element = inject(ElementRef<HTMLElement>);
  private gesture?: { id: number; start: [number, number]; edit: NhEditorEdit; action: string; index: number; points: [number, number][] };
  guideX = false;
  guideY = false;
  textIndex = -1;
  text = '';

  label(key: string): string { return this.labels[key] ?? editorLabels[key] ?? key; }

  private point(event: PointerEvent): [number, number] {
    const rect = this.element.nativeElement.getBoundingClientRect();
    return [clamp((event.clientX - rect.left) / rect.width, 0, 1), clamp((event.clientY - rect.top) / rect.height, 0, 1)];
  }

  down(event: PointerEvent): void {
    if (this.disabled || event.button !== 0) { return; }
    event.stopPropagation();
    if (this.gesture) { return; }
    const target = (event.target as HTMLElement).closest<HTMLElement>('[data-index]');
    const index = Number(target?.dataset['index'] ?? -1);
    if (this.tool === 'select' && index < 0) {
      this.selectedChange.emit(-1);
      return;
    }
    if (this.tool === 'freehand' && (this.edit.annotations.length >= 100 || this.edit.annotations.reduce((n, a) => n + (a.points?.length ?? 0), 0) >= 1998)) { return; }
    if ((this.tool === 'blur' || this.tool === 'pixelate') && (this.edit.regions?.length ?? 0) >= 20) { return; }
    this.selectedChange.emit(index);
    const start = this.point(event);
    this.gesture = { id: event.pointerId, start, edit: structuredClone(this.edit), action: target?.dataset['action'] ?? this.tool, index, points: [start] };
    (event.currentTarget as HTMLElement).focus({ preventScroll: true });
    (event.currentTarget as HTMLElement).setPointerCapture(event.pointerId);
  }

  move(event: PointerEvent): void {
    const g = this.gesture;
    if (!g || g.id !== event.pointerId) { return; }
    event.stopPropagation();
    const p = this.point(event);
    const draft = structuredClone(g.edit);
    const dx = p[0] - g.start[0];
    const dy = p[1] - g.start[1];
    this.guideX = false;
    this.guideY = false;
    if (g.action === 'blur' || g.action === 'pixelate') {
      const width = Math.max(.001, Math.abs(dx));
      const height = Math.max(.001, Math.abs(dy));
      // The minimum size must not push a region that starts at the right or bottom edge past it: the engine refuses that region.
      const x = Math.min(Math.min(p[0], g.start[0]), 1 - width);
      const y = Math.min(Math.min(p[1], g.start[1]), 1 - height);
      draft.regions = [...(draft.regions ?? []), { kind: g.action, rect: [x, y, width, height], strength: .025 }];
    } else if (g.action === 'freehand') {
      const budget = Math.min(1024, 2000 - g.edit.annotations.reduce((n, a) => n + (a.points?.length ?? 0), 0));
      if (g.points.length < budget && Math.hypot(p[0] - g.points.at(-1)![0], p[1] - g.points.at(-1)![1]) > .002) {
        g.points.push(p);
      }
      if (g.points.length < 2) { return; }
      const xs = g.points.map(point => point[0]);
      const ys = g.points.map(point => point[1]);
      const x = Math.min(...xs), y = Math.min(...ys);
      const width = Math.max(.001, Math.max(...xs) - x), height = Math.max(.001, Math.max(...ys) - y);
      draft.annotations.push({ kind: 'freehand', text: '', color: this.color, x, y, width, height, size: .03,
        points: g.points.map(point => [(point[0] - x) / width, (point[1] - y) / height]) });
    } else {
      const a = draft.annotations[g.index];
      const rect = this.element.nativeElement.getBoundingClientRect();
      if (g.action === 'rotate') {
        const cx = a.x + a.width / 2, cy = a.y + a.height / 2;
        const start = Math.atan2((g.start[1] - cy) * rect.height, (g.start[0] - cx) * rect.width);
        const angle = (a.angle ?? 0) + (Math.atan2((p[1] - cy) * rect.height, (p[0] - cx) * rect.width) - start) * 180 / Math.PI;
        a.angle = ((Math.round(angle / (event.shiftKey ? 15 : 1)) * (event.shiftKey ? 15 : 1) + 540) % 360) - 180;
      } else if (g.action === 'resize') {
        const rad = (a.angle ?? 0) * Math.PI / 180;
        const localX = (Math.cos(rad) * dx * rect.width + Math.sin(rad) * dy * rect.height) / rect.width;
        const localY = (-Math.sin(rad) * dx * rect.width + Math.cos(rad) * dy * rect.height) / rect.height;
        const width = clamp(a.width + localX, .01, 1);
        a.height = clamp(event.shiftKey ? a.height * width / a.width : a.height + localY, .01, 1);
        if (a.kind === 'text') { a.size = clamp(a.size * width / a.width, .001, .2); a.fitText = true; }
        a.width = width;
      } else {
        a.x = clamp(a.x + dx, 0, Math.max(0, 1 - a.width));
        a.y = clamp(a.y + dy, 0, Math.max(0, 1 - a.height));
        this.guideX = Math.abs(a.x + a.width / 2 - .5) < .012;
        this.guideY = Math.abs(a.y + a.height / 2 - .5) < .012;
        if (this.guideX) { a.x = .5 - a.width / 2; }
        if (this.guideY) { a.y = .5 - a.height / 2; }
      }
    }
    this.edit = draft;
    this.preview.emit(draft);
  }

  up(event: PointerEvent): void {
    if (!this.gesture || event.pointerId !== this.gesture.id) { return; }
    event.stopPropagation();
    this.gesture = undefined;
    this.guideX = this.guideY = false;
    this.committed.emit(this.edit);
  }

  cancel(): void {
    if (this.gesture) {
      this.preview.emit(this.gesture.edit);
      this.gesture = undefined;
    }
    this.guideX = this.guideY = false;
    this.textIndex = -1;
  }

  key(event: KeyboardEvent): void {
    if (event.key === 'Escape') { this.cancel(); event.stopPropagation(); }
    if (event.key === 'Enter' && this.textIndex >= 0) { this.finishText(); return; }
    if (event.key === 'Enter' && this.textIndex < 0 && this.selected >= 0) { this.editText(this.selected); }
    if (!event.key.startsWith('Arrow') || this.selected < 0 || this.textIndex >= 0 || this.disabled) { return; }
    event.preventDefault();
    event.stopPropagation();
    const draft = structuredClone(this.edit);
    const a = draft.annotations[this.selected];
    const step = event.shiftKey ? .02 : .002;
    const action = (event.target as HTMLElement).dataset['action'];
    const direction = event.key === 'ArrowLeft' || event.key === 'ArrowUp' ? -1 : 1;
    if (action === 'rotate') {
      a.angle = clamp((a.angle ?? 0) + direction * (event.shiftKey ? 15 : 1), -180, 180);
    } else if (action === 'resize') {
      if (event.key === 'ArrowLeft' || event.key === 'ArrowRight') { a.width = clamp(a.width + direction * step, .01, 1); }
      else { a.height = clamp(a.height + direction * step, .01, 1); }
    } else {
      if (event.key === 'ArrowLeft' || event.key === 'ArrowRight') { a.x = clamp(a.x + direction * step, 0, 1 - a.width); }
      else { a.y = clamp(a.y + direction * step, 0, 1 - a.height); }
    }
    this.committed.emit(draft);
  }

  editText(index: number): void {
    if (this.edit.annotations[index].kind !== 'text') { return; }
    this.textIndex = index;
    this.text = this.edit.annotations[index].text;
    setTimeout(() => this.element.nativeElement.querySelector('input')?.focus());
  }

  finishText(): void {
    const draft = structuredClone(this.edit);
    draft.annotations[this.textIndex].text = this.text;
    this.textIndex = -1;
    this.committed.emit(draft);
  }
}
