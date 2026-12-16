/**
 * The memory schema of run settings as the mock checks it (AO-7), as the server does: JSON of at most
 * 8,000 characters, an object schema at its root, and only the keywords the platform enforces, with
 * annotations. The server's messages stay on the server; the mock answers with the same field errors.
 */
const maxMemorySchemaLength = 8_000;
const maxDepth = 16;
const annotations = new Set(['$schema', '$comment', 'title', 'description', 'default', 'examples']);
const assertions = new Set([
  'type', 'properties', 'required', 'additionalProperties', 'minProperties', 'maxProperties', 'items', 'minItems',
  'maxItems', 'uniqueItems', 'enum', 'const', 'minLength', 'maxLength', 'format', 'minimum', 'maximum',
  'exclusiveMinimum', 'exclusiveMaximum'
]);
const types = new Set(['object', 'array', 'string', 'number', 'integer', 'boolean', 'null']);
const formats = new Set(['date-time', 'date', 'uuid']);

/** The field error of a memory schema: `too-long`, `invalid`, or `null` when the platform enforces it. */
export function mockMemorySchemaRefusal(text: string): 'too-long' | 'invalid' | null {
  const schema = text.trim();
  if (schema.length > maxMemorySchemaLength) {
    return 'too-long';
  }

  let root: unknown;
  try {
    root = JSON.parse(schema);
  } catch {
    return 'invalid';
  }

  const type = isObject(root) ? root['type'] : undefined;
  const describesObject = type === 'object' || (Array.isArray(type) && type.length === 1 && type[0] === 'object');
  return describesObject && fits(root, 0) ? null : 'invalid';
}

function fits(schema: unknown, depth: number): boolean {
  if (typeof schema === 'boolean') {
    return true;
  }
  if (!isObject(schema) || depth > maxDepth) {
    return false;
  }

  return Object.entries(schema).every(([keyword, value]) => {
    if (keyword === 'default') {
      return true;
    }
    if (keyword === 'examples') {
      return Array.isArray(value);
    }
    if (annotations.has(keyword)) {
      return typeof value === 'string';
    }
    if (!assertions.has(keyword)) {
      return false;
    }

    switch (keyword) {
      case 'type': {
        const names = Array.isArray(value) ? value : [value];
        return names.length > 0 && names.every(name => typeof name === 'string' && types.has(name)) && new Set(names).size === names.length;
      }
      case 'properties':
        return isObject(value) && Object.values(value).every(child => fits(child, depth + 1));
      case 'required':
        return Array.isArray(value) && value.every(name => typeof name === 'string') && new Set(value).size === value.length;
      case 'additionalProperties':
        return fits(value, depth + 1);
      case 'items':
        return !Array.isArray(value) && fits(value, depth + 1);
      case 'uniqueItems':
        return typeof value === 'boolean';
      case 'enum':
        return Array.isArray(value) && value.length > 0;
      case 'format':
        return typeof value === 'string' && formats.has(value);
      case 'const':
        return true;
      case 'minimum':
      case 'maximum':
      case 'exclusiveMinimum':
      case 'exclusiveMaximum':
        return typeof value === 'number' && Number.isFinite(value);
      default:
        return typeof value === 'number' && Number.isInteger(value) && value >= 0;
    }
  });
}

function isObject(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}
