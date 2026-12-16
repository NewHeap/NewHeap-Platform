/**
 * Agent packages as a folder of files (AO-13) in the mock API, with the layout of the server: `package.json`
 * is the package with every part replaced by a reference to its file (`{ "$file": "path" }`), next to the
 * layout and its version; per agent under `agents/{agentId}/` the definition `agent.json` with
 * `instructions.md`, `run-settings.json` with `memory-schema.json`, `rules.json` with `rules.js`, a skill
 * `skills/{id}/skill.json` with its `instructions.md`, `rules.json` and `rules.js`, a trigger
 * `triggers/{id}.json`, a consultation `consultations/{subjectType}/consultation.json`, a hand-off
 * `hand-offs/{subjectType}.json` and a metadata value `metadata/{name}.json`. A part this layout does not
 * name travels as a JSON file named after its property. Texts with a carriage return stay in the part's
 * JSON. The ZIP stores its entries uncompressed; reading also takes deflated entries, as the server writes
 * them.
 */

/** A file of a package folder. */
export interface NhAssistantMockPackageFile {
  path: string;
  content: string;
}

/** A failure of reading a folder, with the server's code. */
export interface NhAssistantMockFolderFailure {
  code: 'assistant-package-files-invalid' | 'assistant-package-too-large' | 'assistant-package-format-unsupported';
}

/** The `layout` of a folder's `package.json`. */
export const mockPackageFilesLayout = 'newheap.assistant.agent-package-files';

/** The bounds of a folder and its ZIP, as the server's. */
export const mockPackageFilesBounds = { maxZipBytes: 4_194_304, maxFiles: 5_000, maxTotalBytes: 2_097_152, maxPathLength: 260 } as const;

type Json = null | boolean | number | string | Json[] | { [key: string]: Json };
type JsonObject = { [key: string]: Json };

const fileReference = '$file';
/** Properties of an agent that stay in `package.json`. */
const inlineProperties = new Set(['id', 'source', 'groups', 'locks', 'hashes']);
/** Properties of an agent that hold a map of parts. */
const mapProperties = new Set(['metadata']);

/** The folder of a package's JSON, ordered by path. */
export function mockFolderOf(agentPackage: JsonObject, hashesOf: (agent: JsonObject) => Record<string, string>): NhAssistantMockPackageFile[] {
  const files = new Map<string, string>();
  const taken = new Set<string>();
  const reserve = (path: string): string => {
    let candidate = path;
    for (let number = 2; taken.has(candidate.toLowerCase()); number++) {
      const slash = path.lastIndexOf('/');
      const name = path.slice(slash + 1);
      const dot = name.lastIndexOf('.');
      const numbered = dot <= 0 ? `${name}-${number}` : `${name.slice(0, dot)}-${number}${name.slice(dot)}`;
      candidate = `${path.slice(0, slash + 1)}${numbered}`;
    }
    taken.add(candidate.toLowerCase());
    return candidate;
  };
  const manifestPath = reserve('package.json');

  const writePart = (path: string, ownsFolder: boolean, value: Json, texts: boolean): string => {
    const folder = path.slice(0, path.lastIndexOf('/'));
    const stem = path.slice(path.lastIndexOf('/') + 1).replace(/\.[^.]*$/, '');
    let content = value;
    if (texts && isObject(value)) {
      const written: JsonObject = {};
      for (const [name, child] of Object.entries(value)) {
        const fileName = textFileName(name, stem, ownsFolder);
        if (fileName && typeof child === 'string' && isTextFile(child)) {
          const textPath = reserve(`${folder}/${fileName}`);
          files.set(textPath, `${child}\n`);
          written[name] = { [fileReference]: textPath.slice(folder.length + 1) };
        } else {
          written[name] = child;
        }
      }
      content = written;
    }
    files.set(path, jsonText(content));
    return path;
  };

  const writeAgent = (agent: JsonObject): JsonObject => {
    const folder = reserve(`agents/${safeName(typeof agent['id'] === 'string' ? agent['id'] : null)}`);
    const skillFolders = new Map<string, string>();
    const skillFolder = (skillId: string): string => {
      let path = skillFolders.get(skillId);
      if (!path) {
        path = reserve(`${folder}/skills/${safeName(skillId)}`);
        skillFolders.set(skillId, path);
      }
      return path;
    };
    const partFile = (property: string, key: string | null): [string, boolean] => {
      switch (property) {
        case 'definition': return [reserve(`${folder}/agent.json`), true];
        case 'runSettings': return [reserve(`${folder}/run-settings.json`), true];
        case 'skills': return [reserve(`${skillFolder(key ?? '')}/skill.json`), true];
        case 'ruleScripts': return [reserve(`${key === null ? folder : skillFolder(key)}/rules.json`), false];
        case 'consultations': return [reserve(`${reserve(`${folder}/consultations/${safeName(key)}`)}/consultation.json`), true];
        case 'triggers': return [reserve(`${folder}/triggers/${safeName(key)}.json`), false];
        case 'handOffs': return [reserve(`${folder}/hand-offs/${safeName(key)}.json`), false];
        case 'metadata': return [reserve(`${folder}/metadata/${safeName(key)}.json`), false];
        default:
          return key === null
            ? [reserve(`${folder}/${kebab(property)}.json`), false]
            : [reserve(`${folder}/${kebab(property)}/${safeName(key)}.json`), false];
      }
    };

    const entry: JsonObject = {};
    for (const [name, value] of Object.entries(agent)) {
      if (value === null || value === undefined) {
        continue;
      }
      if (inlineProperties.has(name)) {
        entry[name] = value;
      } else if (mapProperties.has(name) && isObject(value)) {
        entry[name] = Object.fromEntries(Object.entries(value).map(([key, item]) => {
          const [path, owns] = partFile(name, key);
          return [key, { [fileReference]: writePart(path, owns, item, false) }];
        }));
      } else if (Array.isArray(value) && value.every(isObject)) {
        entry[name] = value.map((item, index) => {
          const [path, owns] = partFile(name, keyOf(name, item as JsonObject, index));
          return { [fileReference]: writePart(path, owns, item, true) };
        });
      } else if (isObject(value)) {
        const [path, owns] = partFile(name, null);
        entry[name] = { [fileReference]: writePart(path, owns, value, true) };
      } else {
        entry[name] = value;
      }
    }
    if (!('hashes' in entry)) {
      entry['hashes'] = hashesOf(agent);
    }
    return entry;
  };

  const manifest: JsonObject = { layout: mockPackageFilesLayout, layoutVersion: 1 };
  for (const [name, value] of Object.entries(agentPackage)) {
    if (name === 'agents' && Array.isArray(value)) {
      manifest[name] = value.map(agent => isObject(agent) ? writeAgent(agent) : agent);
    } else if (value !== undefined) {
      manifest[name] = value;
    }
  }
  files.set(manifestPath, jsonText(manifest));
  return [...files.entries()].sort(([left], [right]) => compareOrdinal(left, right)).map(([path, content]) => ({ path, content }));
}

/**
 * The package JSON a folder describes, with every part and text in place of its reference, checked as the
 * server checks a folder; the format is checked by the caller.
 */
export function mockPackageOfFolder(files: readonly NhAssistantMockPackageFile[]): { package: JsonObject } | NhAssistantMockFolderFailure {
  const folder = new Map<string, string>();
  const seen = new Set<string>();
  let total = 0;
  if (files.length > mockPackageFilesBounds.maxFiles) {
    return { code: 'assistant-package-too-large' };
  }
  for (const file of files) {
    total += new TextEncoder().encode(file.content).length;
    if (total > mockPackageFilesBounds.maxTotalBytes) {
      return { code: 'assistant-package-too-large' };
    }
    const path = normalizedPath(file.path);
    if (path === null || seen.has(path.toLowerCase())) {
      return { code: 'assistant-package-files-invalid' };
    }
    seen.add(path.toLowerCase());
    if (!isIgnored(path)) {
      folder.set(path, file.content.startsWith('﻿') ? file.content.slice(1) : file.content);
    }
  }

  const used = new Set<string>(['package.json']);
  const take = (path: string | null): string => {
    const content = path === null ? undefined : folder.get(path);
    if (content === undefined || path === null) {
      throw new FolderError();
    }
    used.add(path);
    return content;
  };
  const parse = (text: string): Json => {
    try {
      return JSON.parse(text) as Json;
    } catch {
      throw new FolderError();
    }
  };
  const readPart = (value: Json, texts: boolean): Json => {
    const reference = referenceOf(value);
    let content: Json = value;
    let partFolder = '';
    if (reference !== null) {
      const path = normalizedPath(reference);
      content = parse(take(path));
      partFolder = (path ?? '').includes('/') ? (path ?? '').slice(0, (path ?? '').lastIndexOf('/')) : '';
    }
    if (texts && isObject(content)) {
      const read: JsonObject = {};
      for (const [name, child] of Object.entries(content)) {
        const textReference = referenceOf(child);
        read[name] = textReference === null
          ? child
          : textOf(take(normalizedPath(partFolder ? `${partFolder}/${textReference}` : textReference)));
      }
      content = read;
    }
    return content;
  };

  try {
    const manifest = parse(take('package.json'));
    if (!isObject(manifest) || manifest['layout'] !== mockPackageFilesLayout || typeof manifest['layoutVersion'] !== 'number' || manifest['layoutVersion'] < 1) {
      return { code: 'assistant-package-files-invalid' };
    }
    if (manifest['layoutVersion'] > 1) {
      return { code: 'assistant-package-format-unsupported' };
    }

    const agentPackage: JsonObject = {};
    for (const [name, value] of Object.entries(manifest)) {
      if (name === 'layout' || name === 'layoutVersion') {
        continue;
      }
      agentPackage[name] = name === 'agents' && Array.isArray(value)
        ? value.map(agent => isObject(agent) ? readAgent(agent) : agent)
        : value;
    }
    if ([...folder.keys()].some(path => !used.has(path))) {
      return { code: 'assistant-package-files-invalid' };
    }
    return { package: agentPackage };
  } catch (error) {
    if (error instanceof FolderError) {
      return { code: 'assistant-package-files-invalid' };
    }
    throw error;
  }

  function readAgent(entry: JsonObject): JsonObject {
    const agent: JsonObject = {};
    for (const [name, value] of Object.entries(entry)) {
      if (inlineProperties.has(name)) {
        agent[name] = value;
      } else if (mapProperties.has(name) && isObject(value)) {
        agent[name] = Object.fromEntries(Object.entries(value).map(([key, item]) => [key, readPart(item, false)]));
      } else if (Array.isArray(value)) {
        agent[name] = value.map(item => referenceOf(item) !== null || isObject(item) ? readPart(item, true) : item);
      } else if (isObject(value)) {
        agent[name] = readPart(value, true);
      } else {
        agent[name] = value;
      }
    }
    return agent;
  }
}

/** A ZIP of the files, ordered by path, its entries stored uncompressed with UTF-8 names. */
export function mockZip(files: readonly NhAssistantMockPackageFile[]): Uint8Array {
  const encoder = new TextEncoder();
  const chunks: Uint8Array[] = [];
  const central: Uint8Array[] = [];
  let offset = 0;
  const sorted = [...files].sort((left, right) => compareOrdinal(left.path, right.path));
  for (const file of sorted) {
    const name = encoder.encode(file.path);
    const data = encoder.encode(file.content);
    const crc = crc32(data);
    const local = new DataView(new ArrayBuffer(30));
    local.setUint32(0, 0x04034b50, true);
    local.setUint16(4, 20, true);
    local.setUint16(6, 0x0800, true);
    local.setUint16(8, 0, true);
    local.setUint16(10, 0, true);
    local.setUint16(12, 0x2821, true);
    local.setUint32(14, crc, true);
    local.setUint32(18, data.length, true);
    local.setUint32(22, data.length, true);
    local.setUint16(26, name.length, true);
    local.setUint16(28, 0, true);
    chunks.push(new Uint8Array(local.buffer), name, data);

    const entry = new DataView(new ArrayBuffer(46));
    entry.setUint32(0, 0x02014b50, true);
    entry.setUint16(4, 20, true);
    entry.setUint16(6, 20, true);
    entry.setUint16(8, 0x0800, true);
    entry.setUint16(10, 0, true);
    entry.setUint16(12, 0, true);
    entry.setUint16(14, 0x2821, true);
    entry.setUint32(16, crc, true);
    entry.setUint32(20, data.length, true);
    entry.setUint32(24, data.length, true);
    entry.setUint16(28, name.length, true);
    entry.setUint32(42, offset, true);
    central.push(new Uint8Array(entry.buffer), name);
    offset += 30 + name.length + data.length;
  }

  const centralSize = central.reduce((sum, chunk) => sum + chunk.length, 0);
  const end = new DataView(new ArrayBuffer(22));
  end.setUint32(0, 0x06054b50, true);
  end.setUint16(8, sorted.length, true);
  end.setUint16(10, sorted.length, true);
  end.setUint32(12, centralSize, true);
  end.setUint32(16, offset, true);
  const all = [...chunks, ...central, new Uint8Array(end.buffer)];
  const zip = new Uint8Array(all.reduce((sum, chunk) => sum + chunk.length, 0));
  let position = 0;
  for (const chunk of all) {
    zip.set(chunk, position);
    position += chunk.length;
  }
  return zip;
}

/**
 * The files of a ZIP of a package folder, within the server's bounds: its files at the root or in one
 * folder that holds `package.json`. Stored and deflated entries; a path outside the folder refuses it.
 */
export async function mockUnzip(zip: Uint8Array): Promise<NhAssistantMockPackageFile[] | NhAssistantMockFolderFailure> {
  if (zip.length > mockPackageFilesBounds.maxZipBytes) {
    return { code: 'assistant-package-too-large' };
  }
  const view = new DataView(zip.buffer, zip.byteOffset, zip.byteLength);
  let end = -1;
  for (let index = zip.length - 22; index >= Math.max(0, zip.length - 22 - 65_535); index--) {
    if (view.getUint32(index, true) === 0x06054b50) {
      end = index;
      break;
    }
  }
  if (end < 0) {
    return { code: 'assistant-package-files-invalid' };
  }

  const count = view.getUint16(end + 10, true);
  if (count > mockPackageFilesBounds.maxFiles) {
    return { code: 'assistant-package-too-large' };
  }
  const decoder = new TextDecoder('utf-8', { fatal: true });
  const files: NhAssistantMockPackageFile[] = [];
  let position = view.getUint32(end + 16, true);
  let total = 0;
  try {
    for (let index = 0; index < count; index++) {
      if (view.getUint32(position, true) !== 0x02014b50) {
        return { code: 'assistant-package-files-invalid' };
      }
      const method = view.getUint16(position + 10, true);
      const compressed = view.getUint32(position + 20, true);
      const size = view.getUint32(position + 24, true);
      const nameLength = view.getUint16(position + 28, true);
      const extraLength = view.getUint16(position + 30, true);
      const commentLength = view.getUint16(position + 32, true);
      const local = view.getUint32(position + 42, true);
      const rawName = decoder.decode(zip.subarray(position + 46, position + 46 + nameLength)).replace(/\\/g, '/');
      position += 46 + nameLength + extraLength + commentLength;

      const directory = rawName.endsWith('/');
      const path = normalizedPath(directory ? rawName.replace(/\/+$/, '') : rawName);
      if (path === null) {
        return { code: 'assistant-package-files-invalid' };
      }
      if (directory) {
        continue;
      }
      total += size;
      if (total > mockPackageFilesBounds.maxTotalBytes) {
        return { code: 'assistant-package-too-large' };
      }

      const start = local + 30 + view.getUint16(local + 26, true) + view.getUint16(local + 28, true);
      const data = zip.subarray(start, start + compressed);
      const bytes = method === 0 ? data : method === 8 ? await inflate(data) : null;
      if (bytes === null || bytes.length !== size) {
        return { code: 'assistant-package-files-invalid' };
      }
      files.push({ path, content: decoder.decode(bytes) });
    }
  } catch {
    return { code: 'assistant-package-files-invalid' };
  }

  return withoutTopFolder(files);
}

/** The JSON of a file of the layout: two spaces of indentation and a final newline. */
function jsonText(value: Json): string {
  return `${JSON.stringify(value, null, 2)}\n`;
}

function textFileName(name: string, stem: string, ownsFolder: boolean): string | null {
  if (name === 'script') {
    return `${stem}.js`;
  }
  const file = name === 'instructions'
    ? 'instructions.md'
    : name.length > 6 && name.endsWith('Schema') ? `${kebab(name)}.json` : null;
  return file === null ? null : ownsFolder ? file : `${stem}.${file}`;
}

/** Whether a text survives a text file as it is: no carriage return, no byte order mark at its start. */
function isTextFile(text: string): boolean {
  return !text.includes('\r') && !text.startsWith('﻿') && !/[\uD800-\uDFFF]/.test(text.replace(/[\uD800-\uDBFF][\uDC00-\uDFFF]/g, ''));
}

/** The text of a text file: `\n` line endings, without the final newline the layout writes. */
function textOf(content: string): string {
  const text = content.replace(/\r\n/g, '\n');
  return text.endsWith('\n') ? text.slice(0, -1) : text;
}

function keyOf(property: string, item: JsonObject, index: number): string | null {
  const text = (name: string): string | null => typeof item[name] === 'string' && (item[name] as string).length > 0 ? item[name] as string : null;
  const position = String(index + 1);
  switch (property) {
    case 'skills':
    case 'triggers':
      return text('id') ?? position;
    case 'consultations':
    case 'handOffs':
      return text('subjectType') ?? position;
    case 'ruleScripts':
      return text('skill');
    default:
      return text('id') ?? text('name') ?? text('key') ?? text('subjectType') ?? text('type') ?? position;
  }
}

function referenceOf(value: Json | undefined): string | null {
  return isObject(value) && Object.keys(value).length === 1 && typeof value[fileReference] === 'string' ? value[fileReference] as string : null;
}

/** A path relative to the folder with `/` between folders, or `null` for one that leaves it. */
function normalizedPath(path: string | null): string | null {
  if (!path || path.length > mockPackageFilesBounds.maxPathLength) {
    return null;
  }
  const value = path.replace(/\\/g, '/');
  // eslint-disable-next-line no-control-regex
  if (value.startsWith('/') || value.includes(':') || /[\u0000-\u001f\u007f]/.test(value)) {
    return null;
  }
  const segments = value.split('/');
  return segments.some(segment => segment.length === 0 || segment === '.' || segment === '..' || segment.endsWith('.') || segment.endsWith(' '))
    ? null
    : segments.join('/');
}

function isIgnored(path: string): boolean {
  return path.startsWith('__MACOSX/') || path.split('/').some(segment => segment.startsWith('.'));
}

function withoutTopFolder(files: NhAssistantMockPackageFile[]): NhAssistantMockPackageFile[] {
  const relevant = files.filter(file => !isIgnored(file.path));
  if (relevant.length === 0 || relevant.some(file => file.path === 'package.json')) {
    return files;
  }
  const tops = [...new Set(relevant.map(file => file.path.split('/')[0]))];
  if (tops.length !== 1 || !relevant.some(file => file.path === `${tops[0]}/package.json`)) {
    return files;
  }
  const prefix = `${tops[0]}/`;
  return files.filter(file => file.path.startsWith(prefix)).map(file => ({ path: file.path.slice(prefix.length), content: file.content }));
}

const reservedNames = new Set(['con', 'prn', 'aux', 'nul', ...Array.from({ length: 10 }, (_, digit) => `com${digit}`), ...Array.from({ length: 10 }, (_, digit) => `lpt${digit}`)]);

function safeName(value: string | null): string {
  let name = (value ?? '').replace(/[^A-Za-z0-9._-]/g, '-').replace(/^\.+|\.+$/g, '');
  if (name.length > 64) {
    name = name.slice(0, 64).replace(/\.+$/, '');
  }
  if (name.length === 0) {
    name = 'part';
  }
  return reservedNames.has(name.split('.')[0].toLowerCase()) ? `_${name}` : name;
}

function kebab(name: string): string {
  return safeName(name.replace(/[A-Z]/g, (letter, index: number) => `${index > 0 ? '-' : ''}${letter.toLowerCase()}`));
}

function isObject(value: Json | undefined): value is JsonObject {
  return value !== null && typeof value === 'object' && !Array.isArray(value);
}

function compareOrdinal(left: string, right: string): number {
  return left < right ? -1 : left > right ? 1 : 0;
}

async function inflate(data: Uint8Array): Promise<Uint8Array> {
  const stream = new Blob([data as BlobPart]).stream().pipeThrough(new DecompressionStream('deflate-raw'));
  return new Uint8Array(await new Response(stream).arrayBuffer());
}

let crcTable: Uint32Array | null = null;

function crc32(data: Uint8Array): number {
  if (crcTable === null) {
    crcTable = new Uint32Array(256);
    for (let index = 0; index < 256; index++) {
      let value = index;
      for (let bit = 0; bit < 8; bit++) {
        value = value & 1 ? 0xedb88320 ^ (value >>> 1) : value >>> 1;
      }
      crcTable[index] = value >>> 0;
    }
  }
  let crc = 0xffffffff;
  for (const byte of data) {
    crc = crcTable[(crc ^ byte) & 0xff] ^ (crc >>> 8);
  }
  return (crc ^ 0xffffffff) >>> 0;
}

/** A folder this layout cannot read. */
class FolderError extends Error {
}
