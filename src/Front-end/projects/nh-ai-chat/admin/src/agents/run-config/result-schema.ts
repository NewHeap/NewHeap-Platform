import { DataSkill, DataSkillRequest, NH_ASSISTANT_MAX_RESULT_SCHEMA_LENGTH } from '@newheap/platform-ai-chat';
import { memorySchemaProblem } from './memory-schema';
import { RunConfigErrors } from './run-config-shared';

/**
 * The result schema a save of a data skill sends (AO-11), after the checks the form can make itself: the
 * schema is JSON, an object schema at its root and within the length. An unchanged schema is left out, so
 * the server keeps the live version's; an emptied schema sends an empty text, which removes it. Whether the
 * schema stays within the subset the platform enforces is the server's check, as for a memory schema.
 */
export function resultSchemaToSave(
  errors: RunConfigErrors,
  text: string,
  skill: DataSkill | null
): Pick<DataSkillRequest, 'resultSchema'> {
  const schema = text.trim();
  const stored = skill?.resultSchema?.trim() ?? '';
  if (schema === stored) {
    return {};
  }
  if (schema === '') {
    return { resultSchema: '' };
  }

  if (schema.length > NH_ASSISTANT_MAX_RESULT_SCHEMA_LENGTH) {
    errors['resultSchema'] = { code: 'too-long', params: { max: NH_ASSISTANT_MAX_RESULT_SCHEMA_LENGTH } };
  } else {
    const problem = memorySchemaProblem(schema);
    if (problem) {
      errors['resultSchema'] = { code: problem === 'memory-schema-json' ? 'result-schema-json' : 'result-schema-object' };
    }
  }

  return { resultSchema: schema };
}

/**
 * A JSON Schema as people read it: indented by two spaces, or the text as it came when it does not parse.
 */
export function readableSchema(schema: string | null | undefined): string {
  if (!schema) {
    return '';
  }

  try {
    return JSON.stringify(JSON.parse(schema), null, 2);
  } catch {
    return schema;
  }
}
