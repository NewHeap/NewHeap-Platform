# NewHeap media editor

An independent Angular image/video editor with a Rust engine.

Install the package:

```bash
npm install @newheap/platform-media-editor
```

View available versions on [npmjs.org](https://www.npmjs.com/package/@newheap/platform-media-editor).
For NuGet, npm and AI-plugin installation, see
[Consume public packages](../../../../docs/how-to/consume-public-packages.md).

Peer dependencies: Angular `^20.3.28` (`@angular/core`, `@angular/common`,
`@angular/forms`).

## Build

Install Rust, Node and the repository frontend dependencies. Install the matching
WebAssembly bridge once:

```sh
rustup target add wasm32-unknown-unknown
cargo install wasm-bindgen-cli --version 0.2.130 --locked
cd src/Front-end
npm run editors:build
npm run editors:test
```

`src/Editors/Cargo.lock` locks the Rust dependencies. The build generates the
bridge and Wasm artifact; generated files are not source-controlled. Building
the sample front end runs the same step: it skips the engine while the outputs
are newer than the Rust sources, so only the first build and engine changes need
the toolchain. A missing or different `wasm-bindgen` stops the build with these
prerequisites. Pass `--force` to `tools/editors/build-wasm.mjs` to rebuild. Both the
native Rust tests and the browser use the same crop, transform, adjustment,
validation and history implementation. Browser APIs handle decoding, encoding,
audio routing and annotation text/shape drawing.

## Consume

Import `NhMediaEditorComponent` from `@newheap/platform-media-editor` into a standalone
component. Configure an Angular asset copy from
`node_modules/@newheap/platform-media-editor/wasm` to `nh-editors`. The default
`wasmUrl` is `/nh-editors/nh_editor_core_bg.wasm`; override it for subpath hosting.
Serve Wasm with `application/wasm` and allow same-origin WebAssembly in the CSP.

```html
<nh-media-editor [source]="originalFile" [saveEnabled]="true"
  [draftKey]="userAndAssetKey" [initialProject]="savedProject"
  [labels]="translatedLabels" (saveRequested)="saveCopy($event)" />
```

`source` is an optional `File`; users can also open a local file. `exported`
emits every successful export. `saveRequested` emits a `NhEditorExport` only
when the user selects save. The host owns upload, authorization, progress and
retry. Preserve the original, save `result.file` as a new media asset and store
`result.project` with an immutable original-asset link when durable projects are
required. Reopen using the original bytes and `initialProject`; the source SHA-256
must match. A user/resource-scoped `draftKey` enables localStorage recovery; an
empty key disables it. Draft status reports storage failure. Local drafts do not
sync between devices or store original media.

The component is independent of NewHeap Common and the media server. English
labels are built in; override dash-case keys through `labels`. The sample keeps
its translation object under `media-editor`. Interface icons use the host's
Phosphor icon stylesheet; all actions also have text labels.

## Implemented behavior

- JPEG, PNG, WebP and browser-decodable MP4/WebM inputs, up to 256 MB and 4096
  pixels per edge. Export does not upscale; the maximum output edge is 4096 for
  images and 1920 for video.
- Normalized crop with numeric controls and aspect presets, quarter-turn
  rotation, horizontal/vertical flips, brightness, contrast, saturation, sepia
  and vignette; original/mono/warm/vivid presets.
- Direct crop frame with eight handles, a dimmed outside area, composition grid
  and live pixel dimensions. Drag the selection to move it; choose a locked
  aspect ratio or hold Shift while resizing. Arrow keys adjust a focused handle
  by one source pixel (Shift: ten). Escape cancels a gesture without history.
- Pointer-centered wheel zoom, touch pinch zoom, a pan tool, Space-drag panning,
  fit image and fit selection. Preview zoom is separate from exported crop and
  output size. In explicit **Frame image** mode, pan and zoom change the saved
  crop under a fixed frame. Full-screen editing uses native focus/Escape behavior.
- A compact tool rail, contextual controls, rendered filter thumbnails and
  collapsible precise crop fields. Crop editing shows the oriented full image;
  other tools show the final cropped output. Crop gestures and adjustment-slider
  drags each create one undo step; Ctrl/Cmd+Z and Ctrl/Cmd+Shift+Z undo/redo.
- Text, rectangle, ellipse, line and freehand overlays, with direct move, resize,
  rotation, center snapping guides, double-click text editing, duplication and
  layer ordering. Numeric controls remain available. Overlays use output-frame
  coordinates; text fits its box width.
- Straighten from -45 to +45 degrees with a ruler and zoom-to-cover geometry.
  Exposure, temperature, tint, shadows, highlights and gamma complement basic
  adjustments. Rectangular blur/pixelate regions use the same Rust rendering path.
- Collapsible controls, advanced color fields, reduced-motion support and a
  thumbnail timeline with draggable and keyboard-adjustable trim handles.
- Bounded undo/redo, reset, original comparison, PNG/JPEG/WebP export. JPEG
  flattens transparency on white. Animated image input is not an animation editor.
- Video playback, seeking, start/end trim, volume/mute and realtime browser
  export with progress and cancellation. Export selects a supported WebM/MP4
  recorder; the extension follows the actual returned MIME type.
- Versioned project JSON with a SHA-256 original-file fingerprint. Restore
  requires the same original. Invalid settings leave the previous edit intact.
- SampleProjectManagement `/management/media` opens stored assets and saves
  a uniquely named edited copy through `ProjectMediaApiService`. Project JSON
  is downloaded separately; saving the rendered copy does not persist the project.

## Explicit limits and next stages

This is the first image/video implementation, not feature parity with a mature
editor. There are no arbitrary masks, multi-clip timelines, transitions,
external audio tracks, project collaboration or
native render worker yet. Document and page-layout engines are not implemented.

Video export uses Canvas capture and MediaRecorder in real time. Timing is
approximate and frame rate depends on the device; keep the tab visible. Hidden
tabs, stalled playback, decoding/recording errors and cancellation fail without
publishing a partial result. Native offline rendering and frame-accurate video
export require a future worker; no server capability is simulated here.

Preview is sampled to at most 960 pixels per edge. Export rerenders from the
source at its supported resolution. Color processing uses browser-decoded sRGB
pixels; ICC/HDR workflows and source metadata preservation are not supported.
Browser annotation typography may differ between systems.
Freehand strokes allow 1,024 points each and 2,000 total; projects allow 128 KB,
100 annotations and 20 retouch regions. New v1 fields are optional in older
projects and default to neutral values. The undo stack is session-local; saved
projects and drafts restore the final editable state.

## Verification

Run `cargo test --locked --manifest-path src/Editors/Cargo.toml`, build both
sample apps, then run `npm run test:editors` in the sample frontend with the
management development server at `http://127.0.0.1:4210`. The browser test uses
an isolated test identity and mocked media HTTP contracts; it does not prove
database-provider behavior. It generates its own image and audio/video fixtures,
checks actual rendered pixels and downloads, cancellation and project restore,
and inspects desktop/mobile layout and both color schemes.
