import assert from 'node:assert/strict';
import { test } from 'node:test';
import { moveCrop, orientedCrop, rotatedOutputWidth, sourceCrop } from '../../src/Front-end/projects/nh-editors/src/lib/editor-geometry.ts';

function close(actual, expected) {
  actual.forEach((value, index) => assert.ok(Math.abs(value - expected[index]) < 1e-9, `${actual} != ${expected}`));
}

test('source crop round-trips through every rotation and reflection', () => {
  for (const rotation of [0, 90, 180, 270]) {
    for (const flipX of [false, true]) {
      for (const flipY of [false, true]) {
        const edit = { crop: [0.1, 0.2, 0.3, 0.4], rotation, flipX, flipY };
        close(sourceCrop(orientedCrop(edit), edit), edit.crop);
      }
    }
  }
  close(orientedCrop({ crop: [0, 0, 0.5, 1], rotation: 90 }), [0, 0, 1, 0.5]);
});

test('moving a crop preserves size and clamps at image edges', () => {
  close(moveCrop([0.2, 0.3, 0.4, 0.5], 'move', 100, -100), [0.6, 0, 0.4, 0.5]);
});

test('corners keep the opposite anchor while edges resize around their perpendicular center', () => {
  close(moveCrop([0.2, 0.2, 0.4, 0.4], 'nw', 0.1, 0.1), [0.3, 0.3, 0.3, 0.3]);
  close(moveCrop([0.2, 0.2, 0.4, 0.4], 'e', 0.2, 0, 1), [0.2, 0.1, 0.6, 0.6]);
});

test('a quarter turn keeps the export scale instead of the upright width', () => {
  const portrait = { crop: [0, 0, 1, 1], rotation: 0, outputWidth: 1000 };
  assert.equal(rotatedOutputWidth(portrait, 90, 1000, 3000), 3000);
  assert.equal(rotatedOutputWidth({ ...portrait, rotation: 90, outputWidth: 3000 }, 180, 1000, 3000), 1000);

  const halfSize = { crop: [0, 0, 1, 1], rotation: 0, outputWidth: 500 };
  assert.equal(rotatedOutputWidth(halfSize, 270, 1000, 3000), 1500);

  const cropped = { crop: [0.25, 0, 0.5, 0.5], rotation: 0, outputWidth: 1000 };
  assert.equal(rotatedOutputWidth(cropped, 90, 1000, 3000), 1500);

  assert.equal(rotatedOutputWidth({ crop: [0, 0, 1, 1], rotation: 0, outputWidth: 1080 }, 90, 1080, 1920, 1000), 1000);
});

test('all resize handles stay bounded with free and locked aspect ratios', () => {
  for (const ratio of [0, 0.5625, 1, 1.77777778]) {
    const w = ratio ? Math.min(0.4, 0.4 * ratio) : 0.4;
    const h = ratio ? w / ratio : 0.4;
    for (const handle of ['n', 's', 'e', 'w', 'ne', 'nw', 'se', 'sw']) {
      for (const dx of [-10, -0.12, 0, 0.2, 10]) {
        for (const dy of [-10, -0.12, 0, 0.2, 10]) {
          const [x, y, cw, ch] = moveCrop([0.3, 0.3, w, h], handle, dx, dy, ratio);
          assert.ok(x >= -1e-9 && y >= -1e-9 && x + cw <= 1 + 1e-9 && y + ch <= 1 + 1e-9);
          assert.ok(cw >= 0.01 - 1e-9 && ch >= 0.01 - 1e-9);
          if (ratio) { assert.ok(Math.abs(cw / ch - ratio) < 1e-9); }
        }
      }
    }
  }
});
