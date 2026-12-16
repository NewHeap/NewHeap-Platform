import { AgentRunSettings, AgentRunSettingsRequest, NH_ASSISTANT_MAX_MEMORY_SCHEMA_LENGTH } from '@newheap/platform-ai-chat';
import { RunConfigErrors, checkWhole, numberText, toNumber } from './run-config-shared';

/**
 * The memory schema and version a save of run settings sends (AO-7), after the checks the form can make
 * itself: the schema is JSON, an object schema at its root and within the length, and a version from 1 goes
 * with it. An unchanged schema and version are left out, so the server keeps them; an emptied schema sends
 * an empty text, which removes the working memory. Whether the schema stays within the subset the platform
 * enforces is the server's check.
 */
export function memorySchemaToSave(
  errors: RunConfigErrors,
  text: string,
  versionText: string,
  settings: AgentRunSettings | null
): Pick<AgentRunSettingsRequest, 'memorySchema' | 'memorySchemaVersion'> {
  const schema = text.trim();
  const version = versionText.trim();
  const stored = settings?.memorySchema?.trim() ?? '';
  if (schema === stored && (schema === '' || version === numberText(settings?.memorySchemaVersion))) {
    return {};
  }
  if (schema === '') {
    return { memorySchema: '' };
  }

  if (schema.length > NH_ASSISTANT_MAX_MEMORY_SCHEMA_LENGTH) {
    errors['memorySchema'] = { code: 'too-long' };
  } else {
    const problem = memorySchemaProblem(schema);
    if (problem) {
      errors['memorySchema'] = { code: problem };
    }
  }
  checkWhole(errors, 'memorySchemaVersion', version, 1, undefined, true);
  return { memorySchema: schema, memorySchemaVersion: toNumber(version) };
}

/**
 * Why a text is no memory schema at a glance: not JSON (`memory-schema-json`), or no object schema at its
 * root (`memory-schema-object`); `null` when the server should check the rest.
 */
export function memorySchemaProblem(schema: string): 'memory-schema-json' | 'memory-schema-object' | null {
  let parsed: unknown;
  try {
    parsed = JSON.parse(schema);
  } catch {
    return 'memory-schema-json';
  }

  const type = typeof parsed === 'object' && parsed !== null && !Array.isArray(parsed)
    ? (parsed as Record<string, unknown>)['type']
    : undefined;
  const describesObject = type === 'object' || (Array.isArray(type) && type.length === 1 && type[0] === 'object');
  return describesObject ? null : 'memory-schema-object';
}
