import { Component, ElementRef, EventEmitter, Input, OnChanges, OnDestroy, Output, ViewChild } from '@angular/core';
import { CommonModule } from '@angular/common';
import { seekVideo, waitForMedia } from './editor-browser';
import { clamp } from './editor-geometry';
import { editorLabels } from './editor.labels';
import { NhEditorLabels } from './editor.models';

@Component({
  selector: 'nh-editor-timeline', standalone: true, imports: [CommonModule],
  template: `
    <div #track class="track" (pointermove)="move($event)" (pointerup)="end($event)" (pointercancel)="cancel()" (keydown.escape)="cancel()">
      <div class="frames">@for (frame of frames; track $index) { <img [src]="frame" alt=""> }</div>
      <div class="selection" [style.left.%]="range[0] / duration * 100" [style.width.%]="(range[1] - range[0]) / duration * 100">
        <button class="start" role="slider" [disabled]="disabled" [attr.aria-label]="label('start')" [attr.aria-valuenow]="range[0]" aria-valuemin="0" [attr.aria-valuemax]="range[1] - gap"
          (pointerdown)="begin($event, 0)" (keydown)="key($event, 0)"></button>
        <button class="end" role="slider" [disabled]="disabled" [attr.aria-label]="label('end')" [attr.aria-valuenow]="range[1]" [attr.aria-valuemin]="range[0] + gap" [attr.aria-valuemax]="duration"
          (pointerdown)="begin($event, 1)" (keydown)="key($event, 1)"></button>
      </div>
      <div class="playhead" [style.left.%]="position / duration * 100"></div>
    </div>
    <p>{{ range[0] | number:'1.2-2' }}s — {{ range[1] | number:'1.2-2' }}s · {{ range[1] - range[0] | number:'1.2-2' }}s
      @if (loading) { <span>{{ label('loading') }}</span> }
      @if (failed) { <span>{{ label('timeline-unavailable') }}</span> }
    </p>`,
  styles: [`
    :host { display: block; padding: 12px 22px 0; }
    .track { position: relative; height: 64px; background: #1c222d; border-radius: 6px; touch-action: none; }
    .frames { display: flex; width: 100%; height: 100%; overflow: hidden; border-radius: inherit; opacity: .65; }
    img { width: 12.5%; height: 100%; object-fit: cover; }
    .selection { position: absolute; top: 0; bottom: 0; border-block: 3px solid #ff6700; box-sizing: border-box; }
    button { position: absolute; top: -3px; bottom: -3px; width: 20px; background: #ff6700; border: 0; cursor: ew-resize; }
    button::after { content: ''; position: absolute; top: 20px; bottom: 20px; left: 9px; width: 2px; background: #fff; }
    .start { left: -10px; border-radius: 6px 0 0 6px; } .end { right: -10px; border-radius: 0 6px 6px 0; }
    button:focus-visible { outline: 2px solid #fff; outline-offset: 2px; } button:disabled { opacity: .4; }
    .playhead { position: absolute; top: -5px; bottom: -5px; width: 2px; background: #fff; pointer-events: none; }
    p { font: 11px system-ui; margin: 7px 0; font-variant-numeric: tabular-nums; } span { margin-left: 10px; }
  `]
})
export class EditorTimelineComponent implements OnChanges, OnDestroy {
  @Input() url = '';
  @Input() duration = 1;
  @Input() start = 0;
  @Input() endTime = 1;
  @Input() position = 0;
  @Input() disabled = false;
  @Input() labels: NhEditorLabels = {};
  @Output() readonly trimmed = new EventEmitter<[number, number]>();
  @ViewChild('track', { static: true }) private track!: ElementRef<HTMLElement>;
  frames: string[] = [];
  loading = false;
  failed = false;
  draft?: [number, number];
  private drag?: { id: number; edge: number };
  private controller?: AbortController;
  private loadedUrl = '';
  get range(): [number, number] { return this.draft ?? [this.start, this.endTime]; }
  get gap(): number { return Math.min(.05, this.duration / 2); }
  label(key: string): string { return this.labels[key] ?? editorLabels[key] ?? key; }

  ngOnChanges(): void {
    if (this.url !== this.loadedUrl) {
      this.loadedUrl = this.url;
      this.controller?.abort();
      this.controller = new AbortController();
      void this.thumbnails(this.controller.signal);
    }
    if (this.disabled) { this.cancel(); }
  }

  private async thumbnails(signal: AbortSignal): Promise<void> {
    const video = document.createElement('video');
    video.muted = true;
    video.preload = 'auto';
    this.frames = [];
    this.loading = true;
    this.failed = false;
    try {
      const ready = waitForMedia(video, 'loadeddata', signal);
      video.src = this.url;
      await ready;
      const canvas = document.createElement('canvas');
      canvas.width = 120;
      canvas.height = Math.max(1, Math.round(120 * video.videoHeight / video.videoWidth));
      const frames: string[] = [];
      for (let index = 0; index < 8; index++) {
        await seekVideo(video, Math.min(this.duration - .001, this.duration * index / 8), signal);
        signal.throwIfAborted();
        canvas.getContext('2d')!.drawImage(video, 0, 0, canvas.width, canvas.height);
        frames.push(canvas.toDataURL('image/jpeg', .7));
      }
      this.frames = frames;
    } catch {
      if (!signal.aborted) { this.failed = true; }
    } finally {
      video.removeAttribute('src');
      video.load();
      if (!signal.aborted) { this.loading = false; }
    }
  }

  begin(event: PointerEvent, edge: number): void {
    if (this.disabled || this.drag) { return; }
    event.preventDefault();
    (event.currentTarget as HTMLElement).focus({ preventScroll: true });
    this.drag = { id: event.pointerId, edge };
    this.draft = [this.start, this.endTime];
    this.track.nativeElement.setPointerCapture(event.pointerId);
  }

  move(event: PointerEvent): void {
    if (!this.drag || this.drag.id !== event.pointerId) { return; }
    const rect = this.track.nativeElement.getBoundingClientRect();
    this.setEdge(this.drag.edge, (event.clientX - rect.left) / rect.width * this.duration);
  }

  private setEdge(edge: number, value: number): void {
    const range = [...this.range] as [number, number];
    range[edge] = edge === 0 ? clamp(value, 0, range[1] - this.gap) : clamp(value, range[0] + this.gap, this.duration);
    this.draft = range;
  }

  end(event: PointerEvent): void {
    if (!this.drag || this.drag.id !== event.pointerId) { return; }
    this.trimmed.emit(this.range);
    this.cancel();
  }

  key(event: KeyboardEvent, edge: number): void {
    if (!['ArrowLeft', 'ArrowRight'].includes(event.key) || this.disabled) { return; }
    event.preventDefault();
    this.setEdge(edge, this.range[edge] + (event.key === 'ArrowLeft' ? -1 : 1) * (event.shiftKey ? 1 : .05));
    this.trimmed.emit(this.range);
    this.cancel();
  }

  cancel(): void { this.drag = undefined; this.draft = undefined; }
  ngOnDestroy(): void { this.controller?.abort(); }
}
