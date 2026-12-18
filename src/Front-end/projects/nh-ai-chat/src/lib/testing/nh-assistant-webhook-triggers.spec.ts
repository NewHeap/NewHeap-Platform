import { Type } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateService, provideTranslateService } from '@ngx-translate/core';
import { NhAssistantMockBackend, NhAssistantMockScenario, provideNhAssistantMockApi } from '@newheap/platform-ai-chat/testing';
import { firstValueFrom } from 'rxjs';
import { WebhookTriggerCeiling } from '../models/assistant-admin.models';
import { provideNhAssistant } from '../provide-nh-assistant';
import { NhAssistantAdminApiService } from '../services/nh-assistant-admin-api.service';
import { NhAssistantApiError } from '../services/nh-assistant-transport';
import { NhAssistantAdminAgentsComponent } from '../../../admin/src/public-api';
import { openAdminAgent } from './nh-assistant-admin-navigation';

/** Each searchable picker waits for its search, so a form flow takes several seconds. */
const formFlowTimeout = 20_000;

/** The application lets the agent `projects` have webhook triggers as data (AO-10). */
const ceiling: WebhookTriggerCeiling = {
  agents: ['projects'],
  agentsCreatedInAdministration: false,
  maxBodyBytes: 65_536,
  maxCallsPerMinute: 60,
  allowedClockSkewSeconds: 300,
  previousSecretValidForSeconds: 86_400
};

/** Two agents in code that work on projects; the ceiling, when given, names only the first. */
function scenario(webhooks: WebhookTriggerCeiling | null = ceiling, publicBaseUrl?: string): NhAssistantMockScenario {
  const agent = (id: string, displayName: string) => ({
    source: 'code' as const, id, displayName, description: displayName, instructions: 'Code instructions.',
    toolSelectors: [], mcpServerIds: [], requiredPolicy: null, autonomy: 'execute' as const, isEnabled: true,
    knownSubjectTypes: ['project']
  });
  return {
    agents: [
      { id: 'projects', version: 1, displayNameKey: 'agents.projects', descriptionKey: 'agents.projects', canMutate: true },
      { id: 'planning', version: 1, displayNameKey: 'agents.planning', descriptionKey: 'agents.planning', canMutate: true }
    ],
    turns: [],
    subjectTypes: [{ id: 'project', names: { en: 'Project', nl: 'Project' }, pluralNames: { en: 'Projects', nl: 'Projecten' } }],
    admin: {
      agents: [agent('projects', 'Project assistant'), agent('planning', 'Planning assistant')],
      runCatalog: {
        triggerEvents: [{ name: 'project.created', description: 'A project was created.', subjectType: 'project' }],
        subjectSets: [],
        approvalPolicies: []
      },
      ...(webhooks ? { webhookTriggersAsData: webhooks } : {}),
      ...(publicBaseUrl ? { publicBaseUrl } : {})
    }
  };
}

function flush(): Promise<void> {
  return new Promise(resolve => setTimeout(resolve));
}

async function configure(script = scenario()): Promise<void> {
  TestBed.configureTestingModule({
    providers: [
      provideTranslateService({ fallbackLang: 'en' }),
      provideNhAssistant({ apiBaseUrl: '/api/assistant', getAccessToken: () => 'token' }),
      provideNhAssistantMockApi(script)
    ]
  });
  await firstValueFrom(TestBed.inject(TranslateService).use('en'));
}

async function settle(fixture: ComponentFixture<unknown>): Promise<HTMLElement> {
  for (let round = 0; round < 6; round++) {
    fixture.detectChanges();
    await flush();
  }
  fixture.detectChanges();
  return fixture.nativeElement as HTMLElement;
}

async function render<T>(component: Type<T>): Promise<{ fixture: ComponentFixture<T>; element: HTMLElement }> {
  const fixture = TestBed.createComponent(component);
  return { fixture, element: await settle(fixture) };
}

function button(element: HTMLElement, text: string): HTMLButtonElement {
  const match = Array.from(element.querySelectorAll('button')).find(item => item.textContent?.trim() === text);
  if (!match) {
    throw new Error(`Button "${text}" not found.`);
  }
  return match;
}

function type(element: HTMLElement, selector: string, value: string): void {
  const input = element.querySelector(selector) as HTMLInputElement | HTMLTextAreaElement;
  input.value = value;
  input.dispatchEvent(new Event('input'));
}

/** Chooses an option of a searchable picker: opens it, types the query and clicks the option. */
async function pick(fixture: ComponentFixture<unknown>, scope: HTMLElement, selector: string, query: string, label: string): Promise<void> {
  const input = scope.querySelector(selector) as HTMLInputElement;
  input.click();
  input.value = query;
  input.dispatchEvent(new Event('input'));
  await settle(fixture);
  await new Promise(resolve => setTimeout(resolve, 300));
  await settle(fixture);
  const option = Array.from(scope.querySelectorAll<HTMLElement>('[role="option"]'))
    .find(item => item.querySelector('.nh-select-label')?.textContent?.trim() === label);
  if (!option) {
    throw new Error(`Option "${label}" not found.`);
  }
  option.click();
  await settle(fixture);
}

function requests(method: string, path: string): unknown[] {
  return TestBed.inject(NhAssistantMockBackend).requests
    .filter(item => item.method === method && item.path === path)
    .map(item => item.body);
}

/** Opens the trigger form of an agent's build page. */
async function openTriggerForm(fixture: ComponentFixture<unknown>, element: HTMLElement, agentId: string): Promise<{ view: () => HTMLElement; form: () => HTMLElement }> {
  await openAdminAgent(fixture, element, agentId, 'build');
  await settle(fixture);
  const view = () => element.querySelector('nh-assistant-agent-run-configuration') as HTMLElement;
  button(view(), 'Add trigger').click();
  await settle(fixture);
  return { view, form: () => view().querySelector('[data-form="trigger"]') as HTMLElement };
}

describe('Webhook triggers defined as data in the administration', () => {
  it('offers the webhook source only for an agent the application allows it for', async () => {
    await configure();
    const { fixture, element } = await render(NhAssistantAdminAgentsComponent);
    const projects = await openTriggerForm(fixture, element, 'projects');
    expect(projects.form().querySelector('[data-source-webhook]')).not.toBeNull();

    const other = await render(NhAssistantAdminAgentsComponent);
    const planning = await openTriggerForm(other.fixture, other.element, 'planning');
    expect(planning.form().querySelector('[data-source-webhook]')).toBeNull();
  }, formFlowTimeout);

  it('offers no webhook source without the application\'s ceiling', async () => {
    await configure(scenario(null));
    const { fixture, element } = await render(NhAssistantAdminAgentsComponent);
    const { form } = await openTriggerForm(fixture, element, 'projects');
    expect(form().querySelector('[data-source-webhook]')).toBeNull();
    expect(form().textContent).not.toContain('Webhook');
  }, formFlowTimeout);

  it('requires the message, the kind of object and a valid field before it saves', async () => {
    await configure();
    const { fixture, element } = await render(NhAssistantAdminAgentsComponent);
    const { form } = await openTriggerForm(fixture, element, 'projects');
    type(form(), 'input[id$="-trigger-id"]', 'review-board');
    (form().querySelector('[data-source-webhook] input') as HTMLInputElement).click();
    await settle(fixture);

    // The limits of every call show with the source.
    expect(form().querySelector('[data-webhook-limits]')?.textContent).toContain('at most 60 calls per minute');
    expect(form().querySelector('[data-trigger-filters]')).toBeNull();

    button(form(), 'Save').click();
    await settle(fixture);
    expect(form().querySelector('[id$="-trigger-message-error"]')?.textContent).toContain('Required.');
    expect(form().querySelector('[id$="-trigger-subject-type-error"]')?.textContent).toContain('Required.');
    expect(form().querySelector('[id$="-trigger-subject-field-error"]')?.textContent).toContain('Required.');

    type(form(), 'input[id$="-trigger-subject-field"]', 'project id');
    button(form(), 'Save').click();
    await settle(fixture);
    expect(form().querySelector('[id$="-trigger-subject-field-error"]')?.textContent).toContain('joined by dots');
    expect(requests('PUT', 'admin/agents/projects/triggers/review-board')).toEqual([]);
  }, formFlowTimeout);

  it('saves a new webhook, shows its secret once and shows a new one after a rotation', async () => {
    await configure();
    const { fixture, element } = await render(NhAssistantAdminAgentsComponent);
    const { view, form } = await openTriggerForm(fixture, element, 'projects');
    type(form(), 'input[id$="-trigger-id"]', 'review-board');
    (form().querySelector('[data-source-webhook] input') as HTMLInputElement).click();
    await settle(fixture);
    await pick(fixture, form(), 'input[id$="-trigger-subject-type"]', 'Proj', 'Project');
    type(form(), 'input[id$="-trigger-subject-field"]', 'project.id');
    type(form(), 'textarea[id$="-trigger-message"]', 'The review board answered.');
    button(form(), 'Save').click();
    await settle(fixture);
    await settle(fixture);

    expect(requests('PUT', 'admin/agents/projects/triggers/review-board')).toEqual([jasmine.objectContaining({
      source: 'webhook', subjectType: 'project', subjectField: 'project.id', message: 'The review board answered.', filters: [], expectedVersion: null
    })]);

    // The page fetched the new secret once and shows it once, with the address to call.
    const row = () => view().querySelector('[data-data-trigger="review-board"]') as HTMLElement;
    expect(requests('POST', 'admin/agents/projects/triggers/review-board/webhook-secret').length).toBe(1);
    const first = row().querySelector('[data-webhook-secret-value]')?.textContent?.trim() ?? '';
    expect(first.length).toBe(43);
    expect(row().querySelector('[data-webhook-address]')?.textContent).toContain('/api/assistant/triggers/review-board');
    expect(row().querySelector('[data-webhook-subject]')?.textContent).toContain('project.id');
    expect(row().querySelector('[data-fetch-secret]')).toBeNull();

    // Stored, it leaves the page; it is not fetched again.
    (row().querySelector('[data-close-secret]') as HTMLButtonElement).click();
    await settle(fixture);
    expect(row().querySelector('[data-webhook-secret]')).toBeNull();
    expect(row().textContent).not.toContain(first);
    expect(row().querySelector('[data-secret-to-fetch]')).toBeNull();

    // A rotation asks first, in the page, and shows the new secret once.
    (row().querySelector('[data-rotate-secret]') as HTMLButtonElement).click();
    await settle(fixture);
    expect(row().querySelector('[data-rotate-explain]')).not.toBeNull();
    expect(requests('POST', 'admin/agents/projects/triggers/review-board/webhook-secret/rotate')).toEqual([]);
    (row().querySelector('[data-confirm-rotate]') as HTMLButtonElement).click();
    await settle(fixture);
    await settle(fixture);
    const rotated = row().querySelector('[data-webhook-secret-value]')?.textContent?.trim() ?? '';
    expect(rotated.length).toBe(43);
    expect(rotated).not.toBe(first);
    expect(row().querySelector('[data-previous-secret]')?.textContent).toContain('The previous secret still works until');
    expect(requests('POST', 'admin/agents/projects/triggers/review-board/webhook-secret').length).toBe(1);
  }, formFlowTimeout);

  it('shows the server\'s public address of a webhook when it has one (AO-25)', async () => {
    await configure(scenario(ceiling, 'https://api.example.com/api/assistant'));
    const admin = TestBed.inject(NhAssistantAdminApiService);
    const saved = await firstValueFrom(admin.saveDataTrigger('projects', 'review-board', {
      source: 'webhook', subjectType: 'project', subjectField: 'project.id', message: 'The review board answered.', filters: [], expectedVersion: null
    }));
    expect(saved.webhook?.address).toBe('https://api.example.com/api/assistant/triggers/review-board');
    expect((await firstValueFrom(admin.fetchWebhookSecret('projects', 'review-board'))).address).toBe('https://api.example.com/api/assistant/triggers/review-board');

    const { fixture, element } = await render(NhAssistantAdminAgentsComponent);
    await openAdminAgent(fixture, element, 'projects', 'build');
    await settle(fixture);
    const row = element.querySelector('nh-assistant-agent-run-configuration [data-data-trigger="review-board"]') as HTMLElement;
    expect(row.querySelector('[data-webhook-address]')?.textContent?.trim()).toBe('https://api.example.com/api/assistant/triggers/review-board');
  }, formFlowTimeout);
});

describe('The mock API of webhook triggers defined as data', () => {
  async function start(): Promise<NhAssistantAdminApiService> {
    await configure();
    return TestBed.inject(NhAssistantAdminApiService);
  }

  async function failureOf(request: Promise<unknown>): Promise<NhAssistantApiError> {
    try {
      await request;
    } catch (error) {
      return error as NhAssistantApiError;
    }
    throw new Error('The request did not fail.');
  }

  const webhook = {
    source: 'webhook' as const,
    subjectType: 'project',
    subjectField: 'project.id',
    message: 'The review board answered.'
  };

  it('gives a new webhook\'s secret out once and a rotation a new one, never in the trigger', async () => {
    const admin = await start();
    const catalog = await firstValueFrom(admin.getRunCatalog());
    expect(catalog.webhookTriggers).toEqual(ceiling);

    const saved = await firstValueFrom(admin.saveDataTrigger('projects', 'review-board', webhook));
    expect(saved.shadow).toBeTrue();
    expect(saved.webhook).toEqual(jasmine.objectContaining({ path: 'triggers/review-board', secretToFetch: true, previousSecretValidUntil: null }));

    const secret = await firstValueFrom(admin.fetchWebhookSecret('projects', 'review-board'));
    expect(secret.secret).toMatch(/^[A-Za-z0-9_-]{43}$/);
    const again = await failureOf(firstValueFrom(admin.fetchWebhookSecret('projects', 'review-board')));
    expect([again.status, again.code]).toEqual([409, 'assistant-webhook-secret-fetched']);

    const rotated = await firstValueFrom(admin.rotateWebhookSecret('projects', 'review-board'));
    expect(rotated.secret).not.toBe(secret.secret);
    expect(rotated.previousSecretValidUntil).not.toBeNull();

    const configuration = await firstValueFrom(admin.getAgentConfiguration('projects'));
    const trigger = configuration.dataTriggers.find(item => item.triggerId === 'review-board')!;
    expect(trigger.webhook).toEqual(jasmine.objectContaining({ secretToFetch: false, previousSecretValidUntil: rotated.previousSecretValidUntil }));
    expect(JSON.stringify(configuration)).not.toContain(secret.secret);
    expect(JSON.stringify(configuration)).not.toContain(rotated.secret);
    expect(await firstValueFrom(admin.getDataTriggerVersions('projects', 'review-board'))).toEqual([
      jasmine.objectContaining({ source: 'webhook', subjectType: 'project', subjectField: 'project.id' })
    ]);
  });

  it('refuses a webhook the application does not allow, a change of source and an unknown trigger', async () => {
    const admin = await start();
    const refused = await failureOf(firstValueFrom(admin.saveDataTrigger('planning', 'planning-board', webhook)));
    expect([refused.status, refused.code]).toEqual([409, 'assistant-webhook-triggers-not-allowed']);

    await firstValueFrom(admin.saveDataTrigger('projects', 'review-board', webhook));
    const changed = await failureOf(firstValueFrom(admin.saveDataTrigger('projects', 'review-board', {
      source: 'event', event: 'project.created', expectedVersion: 1
    })));
    expect(changed.fieldErrors).toEqual(jasmine.objectContaining({ source: ['invalid'] }));

    const unknown = await failureOf(firstValueFrom(admin.fetchWebhookSecret('projects', 'unknown-board')));
    expect([unknown.status, unknown.code]).toEqual([404, 'assistant-trigger-not-found']);

    // Removed, its secret goes with it.
    await firstValueFrom(admin.removeDataTrigger('projects', 'review-board', { expectedVersion: 1 }));
    const removed = await failureOf(firstValueFrom(admin.rotateWebhookSecret('projects', 'review-board')));
    expect(removed.code).toBe('assistant-trigger-not-found');
  });
});
