import assert from 'node:assert/strict';
import { mkdir, readFile } from 'node:fs/promises';
import { resolve } from 'node:path';
import { chromium, expect } from '@playwright/test';

const baseUrl = process.env.EDITOR_TEST_URL ?? 'http://127.0.0.1:4210';
const artifacts = resolve('test-results/media-editor');
await mkdir(artifacts, { recursive: true });
const browser = await chromium.launch({ channel: 'chrome', headless: true });
const page = await browser.newPage({ viewport: { width: 1440, height: 1000 }, colorScheme: 'dark' });
page.setDefaultTimeout(20000);
const errors = [];
page.on('pageerror', error => errors.push(error.message));
page.on('console', message => {
  if (message.type() === 'error') {
    console.error('Browser:', message.text());
  }
});
let uploads = 0;
await page.route('**/api/**', async route => {
  const path = new URL(route.request().url()).pathname;
  let body = {};
  if (path.endsWith('/list')) {
    body = { files: [], folders: [] };
  } else if (path.endsWith('/diagnostics')) {
    body = { mediaStorage: 'Test storage', fileStructureStorage: 'Test structure', authorizationModule: 'Test authorization',
      thumbnailCount: 0, s3: { valid: false, accessKey: null, secretKey: null, validationErrors: [] },
      recentEvents: [], recentAuthorizationDecisions: [] };
  } else if (path.endsWith('/upload')) {
    assert.match(route.request().headers()['content-type'], /multipart\/form-data/);
    assert.ok(route.request().postDataBuffer().length > 100);
    uploads++;
    body = { id: 'test-copy', name: 'edited-copy.png', folder: { fullPath: '/test' }, tags: ['edited'] };
  }
  await route.fulfill({ json: body });
});

try {
  await page.goto(`${baseUrl}/auth/login`);
  await page.getByLabel('Email', { exact: false }).first().waitFor();
  await page.screenshot({ path: resolve(artifacts, 'login-desktop.png') });
  // Isolated UI test identity only: all API calls are intercepted above.
  await page.addInitScript(() => {
    localStorage.setItem('at', btoa(JSON.stringify({
      validTo: new Date(Date.now() + 3600000).toISOString(),
      claims: [{ type: 'name', value: 'Editor test' }],
      user: { id: 'editor-test', firstName: 'Editor', lastName: 'Test', emailAddress: 'editor@example.test' }
    })));
  });
  await page.goto(`${baseUrl}/management/media`);
  const editor = page.locator('nh-media-editor');
  const input = editor.locator('input[type=file]').first();
  await input.waitFor();
  const png = await page.evaluate(() => {
    const canvas = document.createElement('canvas');
    canvas.width = 320;
    canvas.height = 180;
    const context = canvas.getContext('2d');
    context.fillStyle = '#ff0000';
    context.fillRect(0, 0, 160, 180);
    context.fillStyle = '#00ff00';
    context.fillRect(160, 0, 160, 180);
    return canvas.toDataURL('image/png').split(',')[1];
  });
  const fixture = { name: 'editor-fixture.png', mimeType: 'image/png', buffer: Buffer.from(png, 'base64') };
  await input.setInputFiles(fixture);
  await editor.locator('canvas:visible').waitFor();
  const dimensions = () => editor.locator('canvas').evaluate(canvas => [canvas.width, canvas.height]);
  assert.deepEqual(await dimensions(), [320, 180]);
  assert.equal(await editor.getByRole('button', { name: 'Undo', exact: true }).isDisabled(), true);
  await editor.getByRole('button', { name: 'Rotate 90°', exact: true }).click();
  assert.deepEqual(await dimensions(), [180, 320]);
  await editor.getByRole('button', { name: 'Undo', exact: true }).click();
  assert.deepEqual(await dimensions(), [320, 180]);
  await editor.getByRole('button', { name: 'Square', exact: true }).click();
  assert.deepEqual(await dimensions(), [320, 180], 'Cropping keeps the whole source visible under the mask');
  const cropBox = editor.locator('.crop-box');
  const selectionSize = editor.locator('.crop-size');
  await expect(selectionSize).toHaveText('180 × 180 px');
  const originalBox = await cropBox.boundingBox();
  const corner = await editor.getByRole('button', { name: 'Resize bottom-right corner', exact: true }).boundingBox();
  await page.mouse.move(corner.x + corner.width / 2, corner.y + corner.height / 2);
  await page.mouse.down();
  await page.mouse.move(corner.x + corner.width / 2 - 50, corner.y + corner.height / 2 - 50, { steps: 6 });
  await page.mouse.up();
  let cropped = await cropBox.boundingBox();
  assert.ok(cropped.width < originalBox.width - 40);
  assert.ok(Math.abs(cropped.width - cropped.height) < 1, 'A locked square keeps its aspect during drag');
  await editor.getByRole('button', { name: 'Undo', exact: true }).click();
  await expect(selectionSize).toHaveText('180 × 180 px');
  // One continuous drag is a single undo operation; Escape restores an unfinished drag.
  await page.mouse.move(originalBox.x + originalBox.width / 2, originalBox.y + originalBox.height / 2);
  await page.mouse.down();
  await page.mouse.move(originalBox.x + originalBox.width / 2 + 35, originalBox.y + originalBox.height / 2);
  await page.keyboard.press('Escape');
  await page.mouse.up();
  cropped = await cropBox.boundingBox();
  assert.ok(Math.abs(cropped.x - originalBox.x) < 1);
  await editor.getByRole('button', { name: 'Resize right edge', exact: true }).focus();
  await page.keyboard.press('ArrowLeft');
  await expect(selectionSize).toHaveText('179 × 179 px');
  await page.keyboard.press('Control+z');
  await expect(selectionSize).toHaveText('180 × 180 px');
  await editor.getByRole('button', { name: 'Zoom in', exact: true }).click();
  await expect(editor.locator('.view-tools output')).toHaveText('125%');
  await expect(selectionSize).toHaveText('180 × 180 px');
  await editor.getByRole('button', { name: 'Pan image', exact: true }).click();
  const planeBefore = await editor.locator('.image-plane').boundingBox();
  await page.mouse.move(originalBox.x + originalBox.width / 2, originalBox.y + originalBox.height / 2);
  await page.mouse.down();
  await page.mouse.move(originalBox.x + originalBox.width / 2 + 40, originalBox.y + originalBox.height / 2 + 20);
  await page.mouse.up();
  const planeAfter = await editor.locator('.image-plane').boundingBox();
  assert.ok(planeAfter.x > planeBefore.x + 35, 'Panning moves the image and its crop together');
  await editor.getByRole('button', { name: 'Pan image', exact: true }).click();
  await editor.getByRole('button', { name: 'Fit', exact: true }).click();
  await editor.screenshot({ path: resolve(artifacts, 'crop-desktop.png') });
  const beforeWheel = await editor.locator('.image-plane').boundingBox();
  const wheelX = beforeWheel.x + beforeWheel.width * 0.4;
  const wheelY = beforeWheel.y + beforeWheel.height * 0.4;
  await page.mouse.move(wheelX, wheelY);
  await page.mouse.wheel(0, -100);
  await expect.poll(async () => Number((await editor.locator('.view-tools output').innerText()).replace('%', ''))).toBeGreaterThan(100);
  const afterWheel = await editor.locator('.image-plane').boundingBox();
  assert.ok(Math.abs((wheelX - afterWheel.x) / afterWheel.width - 0.4) < 0.01, 'Wheel zoom preserves the image point under the pointer');
  assert.ok(Math.abs((wheelY - afterWheel.y) / afterWheel.height - 0.4) < 0.01);
  await editor.getByRole('button', { name: 'Fit', exact: true }).click();
  await editor.getByRole('button', { name: 'Fit selection', exact: true }).click();
  assert.ok(Number((await editor.locator('.view-tools output').innerText()).replace('%', '')) > 100);
  await editor.getByRole('button', { name: 'Fit', exact: true }).click();
  await editor.getByRole('button', { name: 'Toggle full screen', exact: true }).click();
  await expect.poll(() => page.evaluate(() => document.fullscreenElement?.tagName)).toBe('NH-MEDIA-EDITOR');
  await editor.getByRole('button', { name: 'Toggle full screen', exact: true }).click();
  await expect.poll(() => page.evaluate(() => document.fullscreenElement)).toBeNull();
  const cdp = await page.context().newCDPSession(page);
  const stage = await editor.locator('nh-editor-viewport .stage').boundingBox();
  const cx = stage.x + stage.width / 2;
  const cy = stage.y + stage.height / 2;
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ x: cx - 40, y: cy, id: 1 }, { x: cx + 40, y: cy, id: 2 }] });
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [{ x: cx - 70, y: cy, id: 1 }, { x: cx + 70, y: cy, id: 2 }] });
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
  await expect(editor.locator('.view-tools output')).toHaveText('175%');
  await expect(selectionSize).toHaveText('180 × 180 px');
  await editor.getByRole('button', { name: 'Fit', exact: true }).click();
  await cdp.detach();
  await editor.getByRole('button', { name: 'Frame image', exact: true }).click();
  const fixedBefore = await cropBox.boundingBox();
  await editor.getByRole('button', { name: 'Zoom in', exact: true }).click();
  await expect(selectionSize).toHaveText('144 × 144 px');
  const fixedAfter = await cropBox.boundingBox();
  assert.ok(Math.abs(fixedAfter.x - fixedBefore.x) < 1 && Math.abs(fixedAfter.width - fixedBefore.width) < 1, 'Framing zoom keeps the frame fixed');
  // Allow the grouped wheel/button gesture to commit before undoing it.
  await expect(editor.getByText('Draft saved on this device.', { exact: true })).toBeVisible();
  await page.waitForTimeout(250);
  await editor.getByRole('button', { name: 'Undo', exact: true }).click();
  await expect(selectionSize).toHaveText('180 × 180 px');
  await editor.getByRole('slider', { name: 'Straighten', exact: true }).fill('12');
  await editor.getByRole('slider', { name: 'Straighten', exact: true }).dispatchEvent('change');
  await editor.getByRole('button', { name: 'Undo', exact: true }).click();
  await expect(editor.getByRole('slider', { name: 'Straighten', exact: true })).toHaveValue('0');
  await editor.getByRole('button', { name: 'Adjustments', exact: true }).click();
  assert.deepEqual(await dimensions(), [180, 180], 'Other tools preview only the selected output');
  await editor.getByRole('button', { name: 'Mono', exact: true }).click();
  const pixel = await editor.locator('canvas').evaluate(canvas => [...canvas.getContext('2d').getImageData(10, 10, 1, 1).data]);
  assert.equal(pixel[0], pixel[1]);
  assert.equal(pixel[1], pixel[2]);
  await editor.getByRole('slider', { name: 'Brightness', exact: true }).evaluate(input => {
    for (const value of [1.1, 1.2, 1.3]) {
      input.value = String(value);
      input.dispatchEvent(new Event('input', { bubbles: true }));
    }
    input.dispatchEvent(new Event('change', { bubbles: true }));
  });
  await editor.getByRole('button', { name: 'Undo', exact: true }).click();
  await expect(editor.getByRole('slider', { name: 'Brightness', exact: true })).toHaveValue('1');
  await editor.getByText('Advanced color', { exact: true }).click();
  await editor.getByRole('slider', { name: 'Exposure', exact: true }).fill('0.5');
  await editor.getByRole('slider', { name: 'Exposure', exact: true }).dispatchEvent('change');
  await editor.getByRole('button', { name: 'Annotations', exact: true }).click();
  await editor.getByRole('button', { name: 'Add annotation', exact: true }).click();
  const overlay = editor.locator('nh-editor-overlay');
  const overlayTouch = await page.context().newCDPSession(page);
  const touchObject = await overlay.locator('.hit').boundingBox();
  const touchPlane = await editor.locator('.image-plane').boundingBox();
  const tx = touchObject.x + touchObject.width / 2;
  const ty = touchObject.y + touchObject.height / 2;
  await overlayTouch.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ x: tx, y: ty, id: 1 }, { x: tx + 150, y: ty + 100, id: 2 }] });
  await overlayTouch.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [{ x: tx + 20, y: ty + 20, id: 1 }, { x: tx + 200, y: ty + 100, id: 2 }] });
  await overlayTouch.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
  const touchedObject = await overlay.locator('.hit').boundingBox();
  assert.ok(Math.abs(touchedObject.x - touchObject.x - 20) < 2, 'Only the owning pointer moves the annotation');
  assert.ok(Math.abs((await editor.locator('.image-plane').boundingBox()).x - touchPlane.x) < 1, 'A second finger must not pan during an annotation gesture');
  await editor.getByRole('button', { name: 'Undo', exact: true }).click();
  await overlayTouch.detach();
  await overlay.locator('.hit').dblclick();
  await overlay.getByRole('textbox').fill('Edited on canvas');
  await overlay.getByRole('button', { name: 'Finish', exact: true }).click();
  await editor.getByRole('button', { name: 'Duplicate', exact: true }).click();
  const drag = async (target, dx, dy) => {
    await target.scrollIntoViewIfNeeded();
    const box = await target.boundingBox();
    await page.mouse.move(box.x + box.width / 2, box.y + box.height / 2);
    await page.mouse.down();
    await page.mouse.move(box.x + box.width / 2 + dx, box.y + box.height / 2 + dy, { steps: 8 });
    await page.mouse.up();
  };
  await drag(overlay.locator('.selected .hit'), 45, 35);
  await drag(overlay.locator('.selected .resize'), 30, 20);
  await drag(overlay.locator('.selected .rotate'), 30, 20);
  await editor.getByRole('button', { name: 'Send backward', exact: true }).click();
  for (const tool of ['Draw', 'Blur', 'Pixelate']) {
    await editor.getByRole('button', { name: tool, exact: true }).click();
    await drag(overlay.locator('.surface'), 50, 35);
  }
  await editor.screenshot({ path: resolve(artifacts, 'annotations-desktop.png') });
  await editor.getByRole('button', { name: 'Export', exact: true }).click();
  let pending = page.waitForEvent('download');
  await editor.getByRole('button', { name: 'Save project', exact: true }).click();
  const projectDownload = await pending;
  const projectBytes = await readFile(await projectDownload.path());
  const project = JSON.parse(projectBytes);
  assert.equal(project.edit.annotations.length, 3);
  assert.equal(project.edit.exposure, .5);
  assert.equal(project.edit.annotations[0].text, 'Edited on canvas');
  assert.ok(Math.abs(project.edit.annotations[0].angle) > 1);
  assert.equal(project.edit.annotations[2].kind, 'freehand');
  assert.ok(project.edit.annotations[2].points.length > 2);
  assert.deepEqual(project.edit.regions.map(region => region.kind), ['blur', 'pixelate']);
  assert.equal(project.source.sha256.length, 64);
  [0.21875, 0, 0.5625, 1].forEach((value, index) => assert.ok(Math.abs(project.edit.crop[index] - value) < 1e-9));
  await editor.getByRole('button', { name: 'Reset edits', exact: true }).click();
  await editor.locator('input[type=file]').nth(1).setInputFiles({ name: 'project.json', mimeType: 'application/json', buffer: projectBytes });
  await expect.poll(dimensions).toEqual([180, 180]);
  const wrongProject = { ...project, source: { ...project.source, sha256: 'wrong-file' } };
  await editor.locator('input[type=file]').nth(1).setInputFiles({ name: 'wrong.json', mimeType: 'application/json', buffer: Buffer.from(JSON.stringify(wrongProject)) });
  await editor.getByRole('alert').waitFor();
  assert.deepEqual(await dimensions(), [180, 180]);
  pending = page.waitForEvent('download');
  await editor.getByRole('button', { name: 'Download result', exact: true }).click();
  const output = await pending;
  assert.match(output.suggestedFilename(), /-edited\.png$/);
  const bytes = await readFile(await output.path());
  assert.equal(bytes.readUInt32BE(16), 180);
  assert.equal(bytes.readUInt32BE(20), 180);
  await editor.getByRole('button', { name: 'Save to media library', exact: true }).click();
  await page.getByText('Saved edited-copy.png.', { exact: false }).waitFor();
  assert.equal(uploads, 1);
  await editor.screenshot({ path: resolve(artifacts, 'image-desktop.png') });
  await page.reload();
  await input.setInputFiles(fixture);
  await expect(editor.getByText('Draft restored from this device.', { exact: true })).toBeVisible();
  await editor.getByRole('button', { name: 'Annotations', exact: true }).click();
  await expect(editor.locator('.annotation-list button')).toHaveCount(3);
  await expect(editor.locator('nh-editor-overlay .region')).toHaveCount(2);

  // Generate a moving video with a real audio track using browser APIs.
  const videoBytes = await page.evaluate(async () => {
    const canvas = document.createElement('canvas');
    canvas.width = 320;
    canvas.height = 180;
    const context = canvas.getContext('2d');
    const stream = canvas.captureStream(20);
    const audio = new AudioContext();
    await audio.resume();
    const tone = audio.createOscillator();
    const gain = audio.createGain();
    gain.gain.value = 0.05;
    const destination = audio.createMediaStreamDestination();
    tone.connect(gain).connect(destination);
    tone.start();
    stream.addTrack(destination.stream.getAudioTracks()[0]);
    const recorder = new MediaRecorder(stream, { mimeType: 'video/webm;codecs=vp8,opus' });
    const chunks = [];
    const finished = new Promise(resolve => { recorder.onstop = resolve; });
    recorder.ondataavailable = event => chunks.push(event.data);
    let x = 0;
    const timer = setInterval(() => {
      context.fillStyle = '#022962';
      context.fillRect(0, 0, 320, 180);
      context.fillStyle = '#ff6700';
      context.fillRect((x++ * 4) % 240, 40, 80, 80);
    }, 50);
    recorder.start(100);
    await new Promise(resolve => setTimeout(resolve, 4000));
    recorder.stop();
    await finished;
    clearInterval(timer);
    tone.stop();
    stream.getTracks().forEach(track => track.stop());
    await audio.close();
    return Array.from(new Uint8Array(await new Blob(chunks, { type: 'video/webm' }).arrayBuffer()));
  });
  await input.setInputFiles({ name: 'video-fixture.webm', mimeType: 'video/webm', buffer: Buffer.from(videoBytes) });
  await editor.getByRole('button', { name: 'Play / pause', exact: true }).waitFor();
  await editor.getByRole('button', { name: 'Crop & rotate', exact: true }).click();
  await expect(editor.locator('nh-editor-timeline img')).toHaveCount(8);
  await editor.getByRole('slider', { name: 'Start (seconds)', exact: true }).focus();
  await page.keyboard.press('ArrowRight');
  await expect(editor.getByRole('spinbutton', { name: 'Start (seconds)', exact: true })).toHaveValue('0.05');
  await drag(editor.locator('nh-editor-timeline .start'), 35, 0);
  assert.ok(Number(await editor.getByRole('spinbutton', { name: 'Start (seconds)', exact: true }).inputValue()) > .05);
  await editor.getByRole('spinbutton', { name: 'Start (seconds)', exact: true }).fill('0.5');
  await editor.getByRole('spinbutton', { name: 'End (seconds)', exact: true }).fill('2.5');
  await editor.getByRole('button', { name: 'Export', exact: true }).click();
  pending = page.waitForEvent('download', { timeout: 15000 });
  await editor.getByRole('button', { name: 'Download result', exact: true }).click();
  const videoDownload = await pending;
  assert.match(videoDownload.suggestedFilename(), /-edited\.(webm|mp4)$/);
  const renderedVideo = await readFile(await videoDownload.path());
  assert.ok(renderedVideo.length > 1000);
  const sound = await page.evaluate(async bytes => {
    const audio = new AudioContext();
    try {
      const decoded = await audio.decodeAudioData(new Uint8Array(bytes).buffer);
      let peak = 0;
      for (const sample of decoded.getChannelData(0)) {
        peak = Math.max(peak, Math.abs(sample));
      }
      return { duration: decoded.duration, peak };
    } finally {
      await audio.close();
    }
  }, [...renderedVideo]);
  assert.ok(sound.duration > 1.7 && sound.duration < 2.7, `Trimmed audio duration: ${sound.duration}`);
  assert.ok(sound.peak > 0.005, 'The exported audio must contain the source tone');
  await editor.getByRole('button', { name: 'Download result', exact: true }).click();
  await editor.getByRole('button', { name: 'Cancel export', exact: true }).click();
  await editor.getByText('Export cancelled.', { exact: true }).waitFor();
  await editor.screenshot({ path: resolve(artifacts, 'video-desktop.png') });

  await input.setInputFiles(fixture);
  await editor.getByRole('button', { name: 'Crop & rotate', exact: true }).click();
  await editor.getByRole('button', { name: 'Square', exact: true }).click();
  for (const colorScheme of ['light', 'dark']) {
    await page.emulateMedia({ colorScheme, reducedMotion: 'reduce' });
    await page.setViewportSize({ width: 390, height: 844 });
    await page.screenshot({ path: resolve(artifacts, `mobile-${colorScheme}.png`), fullPage: true });
    await editor.screenshot({ path: resolve(artifacts, `crop-mobile-${colorScheme}.png`) });
    const mobileStage = await editor.locator('nh-editor-viewport .stage').boundingBox();
    const mobileCrop = await cropBox.boundingBox();
    assert.ok(mobileCrop.x >= mobileStage.x && mobileCrop.x + mobileCrop.width <= mobileStage.x + mobileStage.width);
    const overflow = await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth);
    assert.equal(overflow, false, `${colorScheme} mobile document must not overflow`);
  }
  assert.deepEqual(errors, [], 'No uncaught browser errors');
  console.log('Editor browser checks passed: crop handles/ratio, drag cancellation, keyboard, zoom/pan/pinch, grouped undo, image pixels, project restore, copy upload, audio/video export and responsive themes.');
} catch (error) {
  await page.screenshot({ path: resolve(artifacts, 'failure.png'), fullPage: true });
  console.error((await page.locator('nh-media-editor').innerText().catch(() => page.locator('body').innerText())).slice(0, 6000));
  throw error;
} finally {
  await browser.close();
}
