import { Type } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateService, provideTranslateService } from '@ngx-translate/core';
import { NhAssistantMockBackend, NhAssistantMockScenario, provideNhAssistantMockApi } from '@newheap/platform-ai-chat/testing';
import { firstValueFrom } from 'rxjs';
import { NhAssistantAdminAgentsComponent } from '../../../admin/src/public-api';
import { memorySchemaProblem } from '../../../admin/src/agents/run-config/memory-schema';
import { ruleScriptMemorySnippet } from '../../../admin/src/agents/rule-scripts/rule-scripts';
import { NH_ASSISTANT_PACKAGE_LOCK_FIELDS } from '../models/assistant-agent-package.models';
import { AgentRunConfiguration } from '../models/assistant-admin.models';
import { RuleScriptRunRecord } from '../models/assistant-rule-script.models';
import { provideNhAssistant } from '../provide-nh-assistant';
import { NhAssistantAdminApiService } from '../services/nh-assistant-admin-api.service';
import { openAdminAgent, settleAdmin as settle } from './nh-assistant-admin-navigation';

/**
 * The working memory of rule scripts in the administration (AO-7): the run settings form of an agent created
 * in the administration takes a JSON Schema of its memory with a version, checks JSON and an object schema
 * itself and maps the server's refusal of a keyword it does not enforce; the rule script editor shows the
 * schema next to what the script sees with a helper that inserts reading and changing the memory; and a dry
 * run's record shows each patch with what the memory would become. The mock API checks the schema as the
 * server does.
 */

/** A form flow of several requests; generous, so it only matters when the spec fails. */
const formFlowTimeout = 20_000;

const cursorSchema = '{\n  "type": "object",\n  "properties": { "cursor": { "type": "integer", "minimum": 0 } },\n  "additionalProperties": false\n}';
const cursorScript = 'const cursor = memory?.cursor ?? 0;\nconst saved = await updateMemory({ "cursor": 2 });\ndone("Moved to " + saved.memory?.cursor);';

function scenario(): NhAssistantMockScenario {
  return {
    agents: [{ id: 'chat-helper', version: 1, displayNameKey: 'Chat helper', descriptionKey: 'Helps in the chat.', canMutate: false }],
    turns: [],
    subjectTypes: [{
      id: 'project',
      names: { en: 'Project', nl: 'Project' },
      searchable: false,
      subjects: [{ id: 'PRJ-ALPHA', displayName: 'Alpha migration' }]
    }],
    admin: {
      tools: [{ id: 'project-documents.read', source: 'local', effect: 'read-only', description: 'Reads the documents of a project.' }],
      agents: [
        {
          source: 'code', id: 'document-check', displayName: 'Document check', description: 'Checks documents before a deadline.', instructions: 'Check.',
          toolSelectors: ['project-documents.read'], mcpServerIds: [], requiredPolicy: null, autonomy: 'propose', isEnabled: true,
          worksOnSubjectTypes: ['project'], worksOnAllSubjects: false
        },
        {
          source: 'admin', id: 'intake-round', displayName: 'Intake round', description: 'Goes through new intake items.', instructions: 'Handle them.',
          toolSelectors: ['project-documents.read'], mcpServerIds: [], requiredPolicy: null, autonomy: 'propose', isEnabled: true,
          worksOnSubjectTypes: [], worksOnAllSubjects: false, worksOnApplication: true
        }
      ],
      runCatalog: { triggerEvents: [], subjectSets: [], ruleHandlers: [], approvalPolicies: [], profiles: [] },
      ruleScripts: {
        requireFourEyes: false,
        agents: {
          // An agent in code keeps the schema of Memory<TMemory>.
          'document-check': {
            tools: [{ name: 'project_documents_read_v1', toolId: 'project-documents.read' }],
            memorySchema: cursorSchema,
            memorySchemaVersion: 2,
            versions: [{ script: cursorScript, status: 'live', authorActorId: 'colleague', createdAt: '2026-12-15T08:00:00Z' }]
          },
          // An agent created in the administration takes the schema of its run settings.
          'intake-round': {
            tools: [{ name: 'project_documents_read_v1', toolId: 'project-documents.read' }],
            versions: [{ script: cursorScript, status: 'live', authorActorId: 'colleague', createdAt: '2026-12-15T08:00:00Z' }]
          }
        }
      }
    }
  };
}

async function configure(): Promise<void> {
  TestBed.configureTestingModule({
    providers: [
      provideTranslateService({ fallbackLang: 'en' }),
      provideNhAssistant({ apiBaseUrl: '/api/assistant', getAccessToken: () => 'token' }),
      provideNhAssistantMockApi(scenario())
    ]
  });
  await firstValueFrom(TestBed.inject(TranslateService).use('en'));
}

async function render<T>(component: Type<T>): Promise<{ fixture: ComponentFixture<T>; element: HTMLElement }> {
  const fixture = TestBed.createComponent(component);
  await settle(fixture);
  return { fixture, element: fixture.nativeElement as HTMLElement };
}

function text(element: Element | null | undefined): string {
  return element?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
}

function button(scope: Element, label: string): HTMLButtonElement {
  const match = Array.from(scope.querySelectorAll('button')).find(item => text(item) === label);
  if (!match) {
    throw new Error(`Button "${label}" not found.`);
  }
  return match;
}

async function type(fixture: ComponentFixture<unknown>, field: HTMLInputElement | HTMLTextAreaElement, value: string): Promise<void> {
  field.value = value;
  field.dispatchEvent(new Event('input'));
  await settle(fixture);
}

async function click(fixture: ComponentFixture<unknown>, scope: ParentNode, selector: string): Promise<void> {
  const target = scope.querySelector<HTMLElement>(selector);
  if (!target) {
    throw new Error(`"${selector}" not found.`);
  }
  target.click();
  await settle(fixture);
}

async function call(method: string, path: string, body?: unknown): Promise<{ status: number; body: any }> {
  const response = await TestBed.inject(NhAssistantMockBackend).fetch(`/api/assistant/${path}`, {
    method,
    body: body === undefined ? undefined : JSON.stringify(body)
  });
  const content = await response.text();
  return { status: response.status, body: content ? JSON.parse(content) : null };
}

/** The bodies of the run settings saves of the intake round, in order. */
function savedBodies(): Record<string, unknown>[] {
  return TestBed.inject(NhAssistantMockBackend).requests
    .filter(request => request.method === 'PUT' && request.path === 'admin/agents/intake-round/run-settings')
    .map(request => request.body as Record<string, unknown>);
}

describe('Working memory of rule scripts in the administration', () => {
  it('checks, keeps and removes the memory schema of run settings in the mock API, as the server does', async () => {
    await configure();
    const path = 'admin/agents/intake-round/run-settings';

    // Not JSON, no object schema, a keyword the platform does not enforce or too long: memorySchema invalid.
    expect((await call('PUT', path, { accountability: 'agent', memorySchema: '{ not json', memorySchemaVersion: 1 })).body.errors).toEqual({ memorySchema: ['invalid'] });
    expect((await call('PUT', path, { accountability: 'agent', memorySchema: '{"type":"array"}', memorySchemaVersion: 1 })).body.errors).toEqual({ memorySchema: ['invalid'] });
    expect((await call('PUT', path, { accountability: 'agent', memorySchema: '{"type":"object","properties":{"a":{"$ref":"#/b"}}}', memorySchemaVersion: 1 })).body.errors)
      .toEqual({ memorySchema: ['invalid'] });
    expect((await call('PUT', path, { accountability: 'agent', memorySchema: `{"type":"object","description":"${'x'.repeat(8_000)}"}`, memorySchemaVersion: 1 })).body.errors)
      .toEqual({ memorySchema: ['too-long'] });
    // The version goes with the schema.
    expect((await call('PUT', path, { accountability: 'agent', memorySchema: cursorSchema })).body.errors).toEqual({ memorySchemaVersion: ['required'] });
    expect((await call('PUT', path, { accountability: 'agent', memorySchemaVersion: 1 })).body.errors).toEqual({ memorySchemaVersion: ['invalid'] });

    const saved = await call('PUT', path, { accountability: 'agent', memorySchema: `  ${cursorSchema}\n`, memorySchemaVersion: 1 });
    expect([saved.body.memorySchema, saved.body.memorySchemaVersion]).toEqual([cursorSchema, 1]);
    const kept = await call('PUT', path, { accountability: 'agent', expectedVersion: 1, retryCount: 1 });
    expect([kept.body.memorySchema, kept.body.memorySchemaVersion]).toEqual([cursorSchema, 1]);
    const catalog = await call('GET', 'admin/agents/intake-round/rule-script/catalog');
    expect([catalog.body.memorySchema, catalog.body.memorySchemaVersion]).toEqual([cursorSchema, 1]);
    expect(catalog.body.platformFunctions).toContain('declare function updateMemory(patch: object)');
    expect(NH_ASSISTANT_PACKAGE_LOCK_FIELDS.runSettings).toContain('memorySchema');

    const removed = await call('PUT', path, { accountability: 'agent', expectedVersion: 2, memorySchema: '' });
    expect([removed.body.memorySchema, removed.body.memorySchemaVersion]).toEqual([null, null]);
    expect((await call('GET', 'admin/agents/intake-round/rule-script/catalog')).body.memorySchema).toBeNull();

    // Without a schema a dry run records every patch as refused, with the code the script sees.
    const dryRun = await call('POST', 'admin/agents/intake-round/rule-script/versions/1/dry-run', { subjects: [{ type: 'nh-system', id: 'global' }] });
    const patch = (dryRun.body as RuleScriptRunRecord).subjects[0].memoryPatches![0];
    expect([patch.outcome, patch.code, patch.memory]).toEqual(['refused', 'assistant-memory-not-configured', null]);
  });

  it('takes the schema and its version in the run settings form, checks it and sends it only when it changed', async () => {
    await configure();
    await firstValueFrom(TestBed.inject(NhAssistantAdminApiService).saveRunSettings('intake-round', { accountability: 'agent' }));
    const { fixture, element } = await render(NhAssistantAdminAgentsComponent);
    await openAdminAgent(fixture, element, 'intake-round', 'build');
    const view = () => element.querySelector('nh-assistant-agent-run-configuration') as HTMLElement;
    const form = () => view().querySelector('[data-form="settings"]') as HTMLElement;
    const memory = () => form().querySelector('[data-memory]') as HTMLElement;
    const schema = () => memory().querySelector('[data-memory-schema]') as HTMLTextAreaElement;

    button(view(), 'Change run settings').click();
    await settle(fixture);
    expect(text(memory().querySelector('legend'))).toBe('Working memory');
    expect(schema().value).toBe('');
    expect(memory().querySelector('[data-memory-version]')).toBeNull();
    const savesBefore = savedBodies().length;

    // The form checks JSON and an object schema itself, before anything is sent.
    await type(fixture, schema(), '{ "type": ');
    button(form(), 'Save').click();
    await settle(fixture);
    expect(text(memory().querySelector('.field-error'))).toBe('This is not valid JSON.');
    expect(schema().getAttribute('aria-invalid')).toBe('true');
    await type(fixture, schema(), '{ "type": "array" }');
    button(form(), 'Save').click();
    await settle(fixture);
    expect(text(memory().querySelector('.field-error'))).toBe('A memory schema describes an object: its root has "type": "object".');
    expect(savedBodies().length).toBe(savesBefore);

    // The version goes with the schema; the server refuses a keyword it does not enforce.
    await type(fixture, schema(), '{ "type": "object", "properties": { "code": { "type": "string", "pattern": "^A" } } }');
    button(form(), 'Save').click();
    await settle(fixture);
    expect(text(memory().querySelector('[data-memory-version]')?.closest('.field')?.querySelector('.field-error'))).toBe('Required.');
    await type(fixture, memory().querySelector('[data-memory-version]') as HTMLInputElement, '1');
    button(form(), 'Save').click();
    await settle(fixture);
    expect(text(memory().querySelector('.field-error'))).toBe('The platform does not enforce this schema. Use only the keywords the hint names, with valid values.');

    await type(fixture, schema(), cursorSchema);
    button(form(), 'Save').click();
    await settle(fixture);
    let configuration = (await call('GET', 'admin/agents/intake-round/configuration')).body as AgentRunConfiguration;
    expect([configuration.runSettings?.memorySchema, configuration.runSettings?.memorySchemaVersion]).toEqual([cursorSchema, 1]);

    // A save of another field leaves the schema out, so the server keeps it.
    button(view(), 'Change run settings').click();
    await settle(fixture);
    expect(schema().value).toBe(cursorSchema);
    expect((memory().querySelector('[data-memory-version]') as HTMLInputElement).value).toBe('1');
    await type(fixture, form().querySelector('input[id$="-retries"]') as HTMLInputElement, '2');
    button(form(), 'Save').click();
    await settle(fixture);
    expect('memorySchema' in savedBodies()[savedBodies().length - 1]).toBeFalse();

    // An emptied schema says it removes the memory, and does.
    button(view(), 'Change run settings').click();
    await settle(fixture);
    await type(fixture, schema(), '');
    expect(memory().querySelector('[data-memory-removed]')).not.toBeNull();
    button(form(), 'Save').click();
    await settle(fixture);
    expect(savedBodies()[savedBodies().length - 1]['memorySchema']).toBe('');
    configuration = (await call('GET', 'admin/agents/intake-round/configuration')).body as AgentRunConfiguration;
    expect(configuration.runSettings?.memorySchema).toBeNull();

    expect(memorySchemaProblem('{"type":["object"]}')).toBeNull();
    expect(memorySchemaProblem('[]')).toBe('memory-schema-object');
  }, formFlowTimeout);

  it('shows the memory schema next to what the script sees, with a helper that inserts reading and changing it', async () => {
    await configure();
    const { fixture, element } = await render(NhAssistantAdminAgentsComponent);
    const section = (await openAdminAgent(fixture, element, 'document-check', 'build')).querySelector('[data-rule-scripts]') as HTMLElement;

    await click(fixture, section, '[data-rule-script-new]');
    const editor = section.querySelector('[data-rule-script-editor]') as HTMLElement;
    const memory = editor.querySelector('[data-rule-script-memory]') as HTMLElement;
    expect(memory.getAttribute('data-rule-script-memory-kept')).toBe('true');
    expect(text(memory)).toContain('version 2');
    expect(text(memory.querySelector('[data-rule-script-memory-schema]'))).toContain('"cursor"');
    expect(text(editor.querySelector('[data-rule-script-platform]'))).toContain('declare const memory');

    const textarea = editor.querySelector('[data-rule-script-text]') as HTMLTextAreaElement;
    textarea.setSelectionRange(textarea.value.length, textarea.value.length);
    await click(fixture, memory, '[data-rule-script-insert-memory]');
    expect(textarea.value.endsWith(ruleScriptMemorySnippet())).toBeTrue();
    expect(ruleScriptMemorySnippet()).toContain('await updateMemory({ })');

    // An agent without a working memory says so.
    (element.querySelector('[data-agent-page] [data-back]') as HTMLButtonElement).click();
    await settle(fixture);
    const intake = (await openAdminAgent(fixture, element, 'intake-round', 'build')).querySelector('[data-rule-scripts]') as HTMLElement;
    await click(fixture, intake, '[data-rule-script-new]');
    expect(intake.querySelector('[data-rule-script-memory-none]')).not.toBeNull();
  }, formFlowTimeout);

  it('shows each patch a dry run recorded with what the memory would become, and that nothing was kept', async () => {
    await configure();
    const { fixture, element } = await render(NhAssistantAdminAgentsComponent);
    const section = (await openAdminAgent(fixture, element, 'document-check', 'build')).querySelector('[data-rule-scripts]') as HTMLElement;
    const live = section.querySelector('[data-rule-script-version="1"]') as HTMLElement;

    await click(fixture, live, '[data-rule-script-action="dry-run"]');
    const panel = live.querySelector('[data-rule-script-panel="dry-run"]') as HTMLElement;
    const field = panel.querySelector<HTMLInputElement>('[data-rule-script-dry-run-subject] input')!;
    field.value = 'PRJ-ALPHA';
    field.dispatchEvent(new Event('input'));
    field.dispatchEvent(new Event('change'));
    await settle(fixture);
    await click(fixture, panel, '[data-rule-script-dry-run-add]');
    await click(fixture, panel, '[data-rule-script-dry-run-start]');

    const subject = panel.querySelector('[data-rule-script-subject="project/PRJ-ALPHA"]') as HTMLElement;
    const patch = subject.querySelector('[data-rule-script-memory-patch="1"]') as HTMLElement;
    expect(patch.getAttribute('data-rule-script-memory-outcome')).toBe('would-update');
    expect(text(patch)).toContain('Would be kept');
    expect(text(patch.querySelector('[data-rule-script-memory-would-be]'))).toBe('{"cursor":2}');
    expect(Array.from(subject.querySelectorAll('h6')).map(heading => text(heading))).toContain('Working memory');
    expect(text(panel.querySelector('.run-record > .muted'))).toBe('Nothing of this happened: it is what the version would do.');
  }, formFlowTimeout);
});
