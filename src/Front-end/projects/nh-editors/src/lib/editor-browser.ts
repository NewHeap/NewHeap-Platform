import { NhEditorAnnotation } from './editor.models';

export function drawAnnotations(context: CanvasRenderingContext2D, annotations: NhEditorAnnotation[]): void {
  const { width, height } = context.canvas;
  for (const item of annotations) {
    context.save();
    context.strokeStyle = item.color;
    context.fillStyle = item.color;
    context.lineWidth = Math.max(1, item.size * width / 8);
    const x = item.x * width;
    const y = item.y * height;
    const w = item.width * width;
    const h = item.height * height;
    context.translate(x + w / 2, y + h / 2);
    context.rotate((item.angle ?? 0) * Math.PI / 180);
    context.translate(-x - w / 2, -y - h / 2);
    context.lineCap = 'round';
    context.lineJoin = 'round';
    if (item.kind === 'text') {
      context.font = `600 ${Math.max(8, item.size * width)}px system-ui, sans-serif`;
      context.textBaseline = 'top';
      context.fillText(item.text, x, y, Math.max(1, item.fitText ? w : width - x));
    } else if (item.kind === 'rectangle') {
      context.strokeRect(x, y, w, h);
    } else if (item.kind === 'ellipse') {
      context.beginPath();
      context.ellipse(x + w / 2, y + h / 2, w / 2, h / 2, 0, 0, Math.PI * 2);
      context.stroke();
    } else if (item.kind === 'freehand') {
      context.beginPath();
      for (const [index, point] of (item.points ?? []).entries()) {
        const px = x + point[0] * w;
        const py = y + point[1] * h;
        if (index === 0) {
          context.moveTo(px, py);
        } else {
          context.lineTo(px, py);
        }
      }
      context.stroke();
    } else {
      context.beginPath();
      context.moveTo(x, y);
      context.lineTo(x + w, y + h);
      context.stroke();
    }
    context.restore();
  }
}

export function videoMimeType(): string | undefined {
  if (typeof MediaRecorder === 'undefined' || typeof HTMLCanvasElement.prototype.captureStream !== 'function') {
    return undefined;
  }
  return ['video/webm;codecs=vp9,opus', 'video/webm;codecs=vp8,opus', 'video/mp4'].find(type => MediaRecorder.isTypeSupported(type));
}

export function waitForMedia(media: HTMLMediaElement, event: string, signal?: AbortSignal): Promise<void> {
  return new Promise((resolve, reject) => {
    const cleanup = () => {
      clearTimeout(timer);
      media.removeEventListener(event, success);
      media.removeEventListener('error', failure);
      signal?.removeEventListener('abort', cancelled);
    };
    const success = () => { cleanup(); resolve(); };
    const failure = () => { cleanup(); reject(new Error('media-unavailable')); };
    const cancelled = () => { cleanup(); reject(new DOMException('Cancelled', 'AbortError')); };
    const timer = setTimeout(failure, 15000);
    media.addEventListener(event, success, { once: true });
    media.addEventListener('error', failure, { once: true });
    signal?.addEventListener('abort', cancelled, { once: true });
    if (signal?.aborted) {
      cancelled();
    }
  });
}

export async function seekVideo(video: HTMLVideoElement, time: number, signal?: AbortSignal): Promise<void> {
  if (Math.abs(video.currentTime - time) < 0.001 && video.readyState >= 2) {
    return;
  }
  const ready = waitForMedia(video, 'seeked', signal);
  video.currentTime = time;
  await ready;
}

/** Browser codecs operate in real time. A native worker is required for frame-accurate/offline export. */
export async function recordVideo(options: {
  url: string; start: number; end: number; volume: number; mimeType: string;
  render: (source: HTMLVideoElement) => HTMLCanvasElement;
  progress: (value: number) => void; signal: AbortSignal;
}): Promise<Blob> {
  const video = document.createElement('video');
  video.playsInline = true;
  video.preload = 'auto';
  let context: AudioContext | undefined;
  let stream: MediaStream | undefined;
  let recorder: MediaRecorder | undefined;
  let frame = 0;
  let watchdog = 0;
  let rejectRecording: ((reason: unknown) => void) | undefined;
  const abort = () => rejectRecording?.(new DOMException('Cancelled', 'AbortError'));
  const hidden = () => {
    if (document.hidden) {
      rejectRecording?.(new Error('background-export'));
    }
  };
  try {
    // Resume during the initiating user gesture, before awaiting metadata.
    context = new AudioContext();
    const resumed = context.resume();
    const ready = waitForMedia(video, 'loadeddata', options.signal);
    video.src = options.url;
    await Promise.all([ready, resumed]);
    await seekVideo(video, options.start, options.signal);
    options.signal.throwIfAborted();
    if (document.hidden || context.state !== 'running') {
      throw new Error('export-unavailable');
    }
    const canvas = options.render(video);
    stream = canvas.captureStream(30);
    const source = context.createMediaElementSource(video);
    const gain = context.createGain();
    gain.gain.value = options.volume;
    const audio = context.createMediaStreamDestination();
    source.connect(gain).connect(audio);
    for (const track of audio.stream.getAudioTracks()) {
      stream.addTrack(track);
    }
    recorder = new MediaRecorder(stream, { mimeType: options.mimeType, videoBitsPerSecond: 6_000_000 });
    const chunks: Blob[] = [];
    const result = new Promise<Blob>((resolve, reject) => {
      rejectRecording = reject;
      recorder!.ondataavailable = event => {
        if (event.data.size > 0) {
          chunks.push(event.data);
        }
      };
      recorder!.onerror = () => reject(new Error('recording-failed'));
      recorder!.onstop = () => resolve(new Blob(chunks, { type: options.mimeType }));
    });
    // Attach a rejection handler before playback can fail, then await the same result below.
    void result.catch(() => undefined);
    options.signal.addEventListener('abort', abort, { once: true });
    document.addEventListener('visibilitychange', hidden);
    const tick = () => {
      try {
        options.signal.throwIfAborted();
        options.render(video);
        options.progress(Math.min(1, (video.currentTime - options.start) / (options.end - options.start)));
        if (video.ended || video.currentTime >= options.end) {
          video.pause();
          recorder!.stop();
          return;
        }
        frame = requestAnimationFrame(tick);
      } catch (error) {
        rejectRecording?.(error);
      }
    };
    recorder.start(250);
    await video.play();
    frame = requestAnimationFrame(tick);
    watchdog = window.setTimeout(() => rejectRecording?.(new Error('export-timeout')),
      (options.end - options.start) * 1000 + 30000);
    const blob = await result;
    options.signal.throwIfAborted();
    if (blob.size === 0) {
      throw new Error('empty-export');
    }
    return blob;
  } finally {
    cancelAnimationFrame(frame);
    clearTimeout(watchdog);
    options.signal.removeEventListener('abort', abort);
    document.removeEventListener('visibilitychange', hidden);
    video.pause();
    if (recorder?.state === 'recording') {
      recorder.stop();
    }
    stream?.getTracks().forEach(track => track.stop());
    if (context && context.state !== 'closed') {
      await context.close();
    }
    video.removeAttribute('src');
    video.load();
  }
}
