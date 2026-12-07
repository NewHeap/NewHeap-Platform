import { execFileSync } from 'node:child_process';
import { copyFileSync, existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { resolve, dirname } from 'node:path';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '../..');
const workspace = resolve(root, 'src/Editors');
const packageRoot = resolve(root, 'src/Front-end/projects/nh-editors');
const generated = resolve(packageRoot, 'src/lib/generated');
const metadata = JSON.parse(execFileSync('cargo', ['metadata', '--locked', '--format-version', '1'], { cwd: workspace, encoding: 'utf8' }));
const notices = ['# Third-party notices', 'The generated Rust/Wasm engine uses the following dependencies.'];
for (const dependency of metadata.packages.filter(item => item.source)) {
  const directory = dirname(dependency.manifest_path);
  notices.push(`## ${dependency.name} ${dependency.version}`, `License: ${dependency.license}`);
  for (const name of ['LICENSE', 'LICENSE-MIT', 'LICENSE-APACHE', 'LICENSE-UNICODE']) {
    if (existsSync(resolve(directory, name))) {
      notices.push(readFileSync(resolve(directory, name), 'utf8'));
    }
  }
}
writeFileSync(resolve(packageRoot, 'THIRD-PARTY-NOTICES.md'), notices.join('\n\n') + '\n');
execFileSync('cargo', ['build', '--locked', '--release', '--target', 'wasm32-unknown-unknown'], { cwd: workspace, stdio: 'inherit' });
execFileSync('wasm-bindgen', [resolve(workspace, 'target/wasm32-unknown-unknown/release/nh_editor_core.wasm'),
  '--target', 'web', '--out-dir', generated], { stdio: 'inherit' });
// ng-packagr bundles TypeScript sources; preserve the generated bridge without hand edits.
writeFileSync(resolve(generated, 'runtime.ts'), '// @ts-nocheck\n' + readFileSync(resolve(generated, 'nh_editor_core.js'), 'utf8'));
mkdirSync(resolve(packageRoot, 'wasm'), { recursive: true });
copyFileSync(resolve(generated, 'nh_editor_core_bg.wasm'), resolve(packageRoot, 'wasm/nh_editor_core_bg.wasm'));
