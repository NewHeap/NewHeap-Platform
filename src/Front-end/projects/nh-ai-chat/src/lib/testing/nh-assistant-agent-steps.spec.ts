import { Component, Type, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateService, provideTranslateService } from '@ngx-translate/core';
import { NhAssistantMockBackend, NhAssistantMockScenario, provideNhAssistantMockApi } from '@newheap/platform-ai-chat/testing';
import { firstValueFrom } from 'rxjs';
import { NhAssistantAdminAgentsComponent } from '../../../admin/src/public-api';
import { readableSchema, resultSchemaToSave } from '../../../admin/src/agents/run-config/result-schema';
import { NhAssistantRunResultComponent, formatTypedResult } from '../../../agent-runs/src/nh-assistant-run-result.component';
import { NH_ASSISTANT_SERVER_ERROR_CODES } from '../i18n/nh-assistant-error-codes';
import { NH_ASSISTANT_TRANSLATIONS } from '../i18n/nh-assistant-translations';
import { NH_ASSISTANT_PACKAGE_LOCK_FIELDS } from '../models/assistant-agent-package.models';
import { AgentRunConfiguration } from '../models/assistant-admin.models';
import { provideNhAssistant } from '../provide-nh-assistant';
import { openAdminAgent, settleAdmin as settle } from './nh-assistant-admin-navigation';

/**
 * An agent as a step of the application's own flow in the administration (AO-11): a skill defined as data
 * takes the JSON Schema of its typed result in the skill form, which checks JSON and an object schema itself,
 * maps the server's refusal of a keyword it does not enforce and sends the schema only when it changed; a
 * skill in code shows the schema of its type read-only; and a run's result shows the typed result it ended
 * with as data. The mock API checks the schema as the server does and carries it in packages.
 */

/** A form flow of several requests; generous, so it only matters when the spec fails. */
const formFlowTimeout = 20_000;

const verdictSchema = '{\n  "type": "object",\n  "properties": { "verdict": { "type": "string", "enum": ["on-time", "late"] } },\n  "required": ["verdict"],\n  "additionalProperties": false\n}';
const codeSchema = '{"type":"object","properties":{"verdict":{"type":"string"},"newDate":{"type":["string","null"],"format":"date"}},"required":["verdict"]}';

function scenario(): NhAssistantMockScenario {
  return {
    agents: [{ id: 'delivery-desk', version: 1, displayNameKey: 'Delivery desk', descriptionKey: 'Checks deliveries.', canMutate: false }],
    turns: [],
    subjectTypes: [{ id: 'order', names: { en: 'Order', nl: 'Order' }, pluralNames: { en: 'Orders' }, subjects: [{ id: 'PO-17', displayName: 'PO-17' }] }],
    runs: [
      {
        id: 'run-typed', agentId: 'delivery-desk', subjectType: 'order', subjectId: 'PO-17', result: 'The supplier confirmed a new date.',
        createdAt: '2026-12-16T07:00:00Z', resultJson: '{"verdict":"late","newDate":"2027-01-11"}'
      },
      { id: 'run-text', agentId: 'delivery-desk', subjectType: 'order', subjectId: 'PO-17', result: 'Nothing to check.', createdAt: '2026-12-15T07:00:00Z' },
      {
        id: 'run-misfit', agentId: 'delivery-desk', subjectType: 'order', subjectId: 'PO-17', status: 'failed',
        failureCode: 'assistant-run-result-invalid', result: 'The supplier answered.', createdAt: '2026-12-14T07:00:00Z',
        resultProblem: 'result.newDate: expected a date as yyyy-MM-dd.'
      }
    ],
    admin: {
      tools: [{ id: 'orders.read', source: 'local', effect: 'read-only', description: 'Reads an order.' }],
      agents: [{
        source: 'code', id: 'delivery-desk', displayName: 'Delivery desk', description: 'Checks deliveries.', instructions: 'Check.',
        toolSelectors: ['orders.read'], mcpServerIds: [], requiredPolicy: null, autonomy: 'propose', isEnabled: true,
        worksOnSubjectTypes: ['order'], worksOnAllSubjects: false,
        skills: [{ skillId: 'delivery-check', description: 'Checks a delivery by rule.', resultSchema: codeSchema }]
      }],
      runCatalog: { triggerEvents: [], subjectSets: [], ruleHandlers: [], approvalPolicies: [], profiles: [] }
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

async function call(method: string, path: string, body?: unknown): Promise<{ status: number; body: any }> {
  const response = await TestBed.inject(NhAssistantMockBackend).fetch(`/api/assistant/${path}`, {
    method,
    body: body === undefined ? undefined : JSON.stringify(body)
  });
  const content = await response.text();
  return { status: response.status, body: content ? JSON.parse(content) : null };
}

/** The bodies of the saves of the skill `delivery-review`, in order. */
function savedBodies(): Record<string, unknown>[] {
  return TestBed.inject(NhAssistantMockBackend).requests
    .filter(request => request.method === 'PUT' && request.path === 'admin/agents/delivery-desk/skills/delivery-review')
    .map(request => request.body as Record<string, unknown>);
}

describe('An agent as a step of the application\'s flow in the administration', () => {
  it('checks, keeps and removes the result schema of a data skill in the mock API, as the server does', async () => {
    await configure();
    const path = 'admin/agents/delivery-desk/skills/delivery-review';
    const skill = { description: 'Reviews a delivery.' };

    // Not JSON, no object schema, a keyword the platform does not enforce or too long: resultSchema invalid.
    expect((await call('PUT', path, { ...skill, resultSchema: '{ not json' })).body.errors).toEqual({ resultSchema: ['invalid'] });
    expect((await call('PUT', path, { ...skill, resultSchema: '{"type":"array"}' })).body.errors).toEqual({ resultSchema: ['invalid'] });
    expect((await call('PUT', path, { ...skill, resultSchema: '{"type":"object","properties":{"a":{"pattern":"^A"}}}' })).body.errors)
      .toEqual({ resultSchema: ['invalid'] });
    expect((await call('PUT', path, { ...skill, resultSchema: `{"type":"object","description":"${'x'.repeat(8_000)}"}` })).body.errors)
      .toEqual({ resultSchema: ['too-long'] });

    const saved = await call('PUT', path, { ...skill, resultSchema: `  ${verdictSchema}\n` });
    expect(saved.body.resultSchema).toBe(verdictSchema);
    const kept = await call('PUT', path, { ...skill, expectedVersion: 1, apply: 'live', reason: 'Clearer description' });
    expect([kept.body.version, kept.body.resultSchema]).toEqual([2, verdictSchema]);
    const removed = await call('PUT', path, { ...skill, expectedVersion: 2, apply: 'live', resultSchema: '' });
    expect(removed.body.resultSchema).toBeNull();

    // The code skill carries the schema of its type; packages lock and carry the schema of a data skill.
    const configuration = (await call('GET', 'admin/agents/delivery-desk/configuration')).body as AgentRunConfiguration;
    expect(configuration.codeSkills.find(item => item.skillId === 'delivery-check')?.resultSchema).toBe(codeSchema);
    expect(NH_ASSISTANT_PACKAGE_LOCK_FIELDS.skill).toContain('resultSchema');
  });

  it('takes the result schema in the skill form, checks it and sends it only when it changed', async () => {
    await configure();
    const { fixture, element } = await render(NhAssistantAdminAgentsComponent);
    await openAdminAgent(fixture, element, 'delivery-desk', 'build');
    const view = () => element.querySelector('nh-assistant-agent-run-configuration') as HTMLElement;
    const form = () => view().querySelector('[data-form="skill"]') as HTMLElement;
    const result = () => form().querySelector('[data-result-schema]') as HTMLElement;
    const schema = () => result().querySelector('[data-result-schema-input]') as HTMLTextAreaElement;

    // The skill in code shows the schema of its type, read-only.
    const code = view().querySelector('[data-code-skill-result="delivery-check"]') as HTMLElement;
    expect(text(code.querySelector('summary'))).toBe('Typed result, from the application\'s code');
    expect(text(code.querySelector('pre'))).toContain('"newDate"');
    expect(code.querySelector('textarea')).toBeNull();

    button(view(), 'Add skill').click();
    await settle(fixture);
    await type(fixture, form().querySelector('input[id$="-skill-id"]') as HTMLInputElement, 'delivery-review');
    await type(fixture, form().querySelector('input[id$="-skill-description"]') as HTMLInputElement, 'Reviews a delivery.');
    expect(text(result().querySelector('legend'))).toBe('Typed result');
    expect(schema().value).toBe('');

    // The form checks JSON and an object schema itself, before anything is sent.
    await type(fixture, schema(), '{ "type": ');
    button(form(), 'Save').click();
    await settle(fixture);
    expect(text(result().querySelector('.field-error'))).toBe('This is not valid JSON.');
    expect(schema().getAttribute('aria-invalid')).toBe('true');
    await type(fixture, schema(), '{ "type": "array" }');
    button(form(), 'Save').click();
    await settle(fixture);
    expect(text(result().querySelector('.field-error'))).toBe('A result schema describes an object: its root has "type": "object".');
    expect(savedBodies().length).toBe(0);

    // The server refuses a keyword it does not enforce; the form names the subset.
    await type(fixture, schema(), '{ "type": "object", "properties": { "code": { "type": "string", "pattern": "^A" } } }');
    button(form(), 'Save').click();
    await settle(fixture);
    expect(text(result().querySelector('.field-error'))).toBe('The platform does not enforce this schema. Use only the keywords the hint names, with valid values.');

    await type(fixture, schema(), verdictSchema);
    button(form(), 'Save').click();
    await settle(fixture);
    expect(savedBodies()[savedBodies().length - 1]['resultSchema']).toBe(verdictSchema);
    expect(view().querySelector('[data-data-skill="delivery-review"] [data-skill-result-schema]')).not.toBeNull();

    // A change of another field leaves the schema out, so the server keeps it; an emptied schema removes it.
    const skillItem = () => view().querySelector('[data-data-skill="delivery-review"]') as HTMLElement;
    button(skillItem(), 'Edit').click();
    await settle(fixture);
    expect(schema().value).toBe(readableSchema(verdictSchema));
    await type(fixture, form().querySelector('input[id$="-skill-description"]') as HTMLInputElement, 'Reviews a late delivery.');
    button(form(), 'Save').click();
    await settle(fixture);
    expect('resultSchema' in savedBodies()[savedBodies().length - 1]).toBeFalse();

    button(skillItem(), 'Edit').click();
    await settle(fixture);
    await type(fixture, schema(), '');
    expect(result().querySelector('[data-result-schema-removed]')).not.toBeNull();
    button(form(), 'Save').click();
    await settle(fixture);
    expect(savedBodies()[savedBodies().length - 1]['resultSchema']).toBe('');
  }, formFlowTimeout);

  it('shows the typed result a run ended with as data, and nothing for a run without one', async () => {
    await configure();
    const fixture = TestBed.createComponent(RunResultHost);
    await settle(fixture);
    const element = fixture.nativeElement as HTMLElement;

    const typed = element.querySelector('[data-run-typed-result]') as HTMLElement;
    expect(text(typed.querySelector('h5'))).toBe('Typed result');
    expect(typed.querySelector('pre')?.textContent).toBe('{\n  "verdict": "late",\n  "newDate": "2027-01-11"\n}');
    const page = element.querySelector('.page') as HTMLElement;
    expect(page.scrollWidth).toBeLessThanOrEqual(page.clientWidth + 1);

    fixture.componentInstance.runId.set('run-text');
    await settle(fixture);
    expect(element.querySelector('[data-run-typed-result]')).toBeNull();
    expect(element.querySelector('[data-run-result-problem]')).toBeNull();
  });

  it('shows where the typed result of a failed run did not fit, as text next to why it stopped', async () => {
    // AO-16: the run keeps the place in the schema and what fits there, never the result's values.
    await configure();
    const fixture = TestBed.createComponent(RunResultHost);
    fixture.componentInstance.runId.set('run-misfit');
    await settle(fixture);
    const element = fixture.nativeElement as HTMLElement;

    expect(text(element.querySelector('[data-run-failure]'))).toBe('The run\'s typed result does not fit the schema of its skill.');
    const problem = element.querySelector('[data-run-result-problem]') as HTMLElement;
    expect(problem.tagName).toBe('CODE');
    expect(text(problem)).toBe('result.newDate: expected a date as yyyy-MM-dd.');
    expect(text(problem.closest('div')?.querySelector('dt'))).toBe('Where the result did not fit');
    expect(element.querySelector('[data-run-typed-result]')).toBeNull();
    const page = element.querySelector('.page') as HTMLElement;
    expect(page.scrollWidth).toBeLessThanOrEqual(page.clientWidth + 1);
  });

  it('keeps its helpers and texts in line with the server', () => {
    const errors = {};
    expect(resultSchemaToSave(errors, verdictSchema, null)).toEqual({ resultSchema: verdictSchema });
    expect(resultSchemaToSave({}, ` ${verdictSchema} `, { resultSchema: verdictSchema } as never)).toEqual({});
    expect(resultSchemaToSave({}, '', { resultSchema: verdictSchema } as never)).toEqual({ resultSchema: '' });
    expect(formatTypedResult('{"a":1}')).toBe('{\n  "a": 1\n}');
    expect(formatTypedResult('not json')).toBe('not json');
    expect(formatTypedResult(null)).toBeNull();
    for (const code of ['assistant-run-result-missing', 'assistant-run-result-invalid', 'assistant-agent-start-payload-too-large']) {
      expect(NH_ASSISTANT_SERVER_ERROR_CODES).toContain(code);
      for (const language of ['en', 'nl'] as const) {
        const texts = (NH_ASSISTANT_TRANSLATIONS[language] as { 'nh-assistant': { errors: Record<string, string> } })['nh-assistant'].errors;
        expect(texts[code]).withContext(`${language} ${code}`).toBeTruthy();
      }
    }
  });
});

@Component({
  standalone: true,
  imports: [NhAssistantRunResultComponent],
  template: `
    <div class="page" style="width: 375px">
      <nh-assistant-run-result [runId]="runId()" />
    </div>
  `
})
class RunResultHost {
  readonly runId = signal('run-typed');
}
