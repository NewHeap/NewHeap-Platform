import { execFileSync } from 'node:child_process';
import { copyFileSync, existsSync, mkdirSync, readFileSync, readdirSync, statSync, writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { resolve, dirname, join } from 'node:path';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '../..');
const workspace = resolve(root, 'src/Editors');
const packageRoot = resolve(root, 'src/Front-end/projects/nh-editors');
const generated = resolve(packageRoot, 'src/lib/generated');
const wasmBindgenVersion = '0.2.130';
const outputs = [
  resolve(generated, 'runtime.ts'),
  resolve(packageRoot, 'wasm/nh_editor_core_bg.wasm'),
  resolve(packageRoot, 'THIRD-PARTY-NOTICES.md')
];

/** Every file under a directory, without the Cargo build output. */
function filesUnder(directory) {
  const files = [];
  for (const entry of readdirSync(directory, { withFileTypes: true })) {
    if (entry.name === 'target') {
      continue;
    }

    const path = join(directory, entry.name);
    if (entry.isDirectory()) {
      files.push(...filesUnder(path));
    } else {
      files.push(path);
    }
  }
  return files;
}

/**
 * Whether the engine is already built from the current Rust sources. Every sample build runs this script; without the check each build
 * compiled the engine again and needed the Rust toolchain even when nothing in the engine had changed.
 */
function upToDate() {
  if (process.argv.includes('--force') || outputs.some(path => !existsSync(path))) {
    return false;
  }

  const inputs = [...filesUnder(workspace), fileURLToPath(import.meta.url)];
  const newestInput = Math.max(...inputs.map(path => statSync(path).mtimeMs));
  const oldestOutput = Math.min(...outputs.map(path => statSync(path).mtimeMs));
  return newestInput <= oldestOutput;
}

/** Stops with the prerequisites when a tool is missing or has another version, instead of a bare spawn error. */
function requireTool(command, args, expectedVersion) {
  let version = '';
  try {
    version = execFileSync(command, args, { encoding: 'utf8' }).trim();
  } catch {
    version = '';
  }

  if (!version || (expectedVersion && !version.includes(expectedVersion))) {
    throw new Error(`The editor engine needs ${command}${expectedVersion ? ` ${expectedVersion}` : ''} (found: ${version || 'none'}). `
      + 'Install Rust, then run `rustup target add wasm32-unknown-unknown` and '
      + `\`cargo install wasm-bindgen-cli --version ${wasmBindgenVersion} --locked\`. `
      + 'See src/Front-end/projects/nh-editors/README.md.');
  }
}

if (upToDate()) {
  console.log('The NewHeap editor engine is up to date; pass --force to build it again.');
  process.exit(0);
}

requireTool('cargo', ['--version']);
requireTool('wasm-bindgen', ['--version'], wasmBindgenVersion);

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
