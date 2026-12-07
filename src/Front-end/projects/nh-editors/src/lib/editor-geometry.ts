import type { NhEditorEdit } from './editor.models';

export type CropRect = [number, number, number, number];
export type CropHandle = 'move' | 'n' | 's' | 'e' | 'w' | 'ne' | 'nw' | 'se' | 'sw';
export const clamp = (value: number, min: number, max: number): number => Math.max(min, Math.min(max, value));

/** Crop projects retain source coordinates; the interaction surface uses the oriented image. */
export function orientedCrop(edit: NhEditorEdit): CropRect {
  let [x, y, w, h] = edit.crop;
  switch (edit.rotation) {
    case 90: [x, y, w, h] = [1 - y - h, x, h, w]; break;
    case 180: [x, y] = [1 - x - w, 1 - y - h]; break;
    case 270: [x, y, w, h] = [y, 1 - x - w, h, w]; break;
  }
  return [edit.flipX ? 1 - x - w : x, edit.flipY ? 1 - y - h : y, w, h];
}

export function sourceCrop(crop: CropRect, edit: NhEditorEdit): CropRect {
  let [x, y, w, h] = crop;
  if (edit.flipX) { x = 1 - x - w; }
  if (edit.flipY) { y = 1 - y - h; }
  switch (edit.rotation) {
    case 90: [x, y, w, h] = [y, 1 - x - w, h, w]; break;
    case 180: [x, y] = [1 - x - w, 1 - y - h]; break;
    case 270: [x, y, w, h] = [1 - y - h, x, h, w]; break;
  }
  return [clamp(x, 0, 1 - w), clamp(y, 0, 1 - h), w, h];
}

/** The width of the cropped source in pixels as the export orients it: a quarter turn makes the crop's height its width. */
export function orientedCropWidth(edit: NhEditorEdit, rotation: number, sourceWidth: number, sourceHeight: number): number {
  if (rotation % 180) {
    return sourceHeight * edit.crop[3];
  }

  return sourceWidth * edit.crop[2];
}

/**
 * The output width for a new rotation at the export scale the edit has now. Without it, a portrait source turned on its side keeps the
 * width it had upright and exports at a fraction of its pixels. The result stays between one pixel and the engine's limit.
 */
export function rotatedOutputWidth(edit: NhEditorEdit, rotation: number, sourceWidth: number, sourceHeight: number, limit = 4096): number {
  const scale = Math.min(1, edit.outputWidth / orientedCropWidth(edit, edit.rotation, sourceWidth, sourceHeight));

  return clamp(Math.round(scale * orientedCropWidth(edit, rotation, sourceWidth, sourceHeight)), 1, limit);
}

/** Resize about the opposite edge/corner; ratio is expressed in normalized image coordinates. */
export function moveCrop(rect: CropRect, handle: CropHandle, dx: number, dy: number, ratio = 0): CropRect {
  const [x, y, w, h] = rect;
  if (handle === 'move') {
    return [clamp(x + dx, 0, 1 - w), clamp(y + dy, 0, 1 - h), w, h];
  }
  const left = handle.includes('w');
  const right = handle.includes('e');
  const top = handle.includes('n');
  const bottom = handle.includes('s');
  const anchorX = left ? x + w : right ? x : x + w / 2;
  const anchorY = top ? y + h : bottom ? y : y + h / 2;
  const maxW = left ? anchorX : right ? 1 - anchorX : 2 * Math.min(anchorX, 1 - anchorX);
  const maxH = top ? anchorY : bottom ? 1 - anchorY : 2 * Math.min(anchorY, 1 - anchorY);
  let nextW = clamp(w + (left ? -dx : right ? dx : 0), 0.01, maxW);
  let nextH = clamp(h + (top ? -dy : bottom ? dy : 0), 0.01, maxH);
  if (ratio > 0) {
    const horizontal = left || right;
    const vertical = top || bottom;
    if (!horizontal || (vertical && Math.abs(dy) > Math.abs(dx / ratio))) {
      nextW = nextH * ratio;
    }
    const minW = Math.max(0.01, 0.01 * ratio);
    nextW = clamp(nextW, minW, Math.min(maxW, maxH * ratio));
    nextH = nextW / ratio;
  }
  return [left ? anchorX - nextW : right ? anchorX : anchorX - nextW / 2,
    top ? anchorY - nextH : bottom ? anchorY : anchorY - nextH / 2, nextW, nextH];
}
