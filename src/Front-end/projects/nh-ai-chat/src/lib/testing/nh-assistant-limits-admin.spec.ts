import { Type } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateService, provideTranslateService } from '@ngx-translate/core';
import { NhAssistantMockBackend, NhAssistantMockScenario, provideNhAssistantMockApi } from '@newheap/platform-ai-chat/testing';
import { firstValueFrom } from 'rxjs';
import { NhAssistantAdminAgentsComponent } from '../../../admin/src/public-api';
import { NhAssistantTriggerFormComponent } from '../../../admin/src/agents/run-config/nh-assistant-trigger-form.component';
import { startNhAssistantAdminTranslations } from '../../../admin/src/i18n/nh-assistant-admin-translations';
import { AssistantLimitsInEffect, NH_ASSISTANT_DEFAULT_LIMITS, RuleScript } from '../models/assistant-rule-script.models';
import { RunCatalog } from '../models/assistant-admin.models';
import { provideNhAssistant } from '../provide-nh-assistant';
import { NhAssistantAdminApiService } from '../services/nh-assistant-admin-api.service';
import { openAdminAgent, settleAdmin as settle } from './nh-assistant-admin-navigation';

/**
 * AO-6 in the administration: the limits of agent work in effect on the server where they matter. The rule
 * script section names the longest script, the writes of one run and the subjects of a dry run; the editor
 * counts against the script length in effect and the dry run takes as many subjects as it allows; the trigger
 * form says how large the event's payload may be when it reaches the rules. An older server without limits
 * reads as today's values. The mock API returns the scenario's limits and refuses what is beyond them.
 * AO-14: the limits carry their floor, today's values, and a section whose limits are raised says what every
 * installation allows, since a longer script may not work where they are not raised.
 */

/** A form flow of several requests; generous, so it only matters when the spec fails. */
const formFlowTimeout = 20_000;

const raised: Partial<AssistantLimitsInEffect> = {
  maxScriptLength: 20_000,
  maxRuleScriptWritesPerRun: 32,
  maxDryRunSubjects: 30,
  maxInputPayloadCharacters: 16_000
};

function scenario(limits?: Partial<AssistantLimitsInEffect>): NhAssistantMockScenario {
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
      limits,
      tools: [{ id: 'projects.request-review', source: 'local', effect: 'mutation', description: 'Asks the review board.' }],
      agents: [{
        source: 'code', id: 'document-check', displayName: 'Document check', description: 'Checks documents.', instructions: 'Check.',
        toolSelectors: ['projects.request-review'], mcpServerIds: [], requiredPolicy: null, autonomy: 'propose', isEnabled: true,
        worksOnSubjectTypes: ['project'], worksOnAllSubjects: false
      }],
      runCatalog: {
        triggerEvents: [{ name: 'project.created', description: 'A project was created.' }],
        subjectSets: [],
        ruleHandlers: [],
        approvalPolicies: [],
        profiles: []
      },
      ruleScripts: {
        requireFourEyes: false,
        agents: {
          'document-check': {
            writes: ['projects.request-review'],
            // More than today's limit of 16: the limits in effect cut it.
            maxWritesPerRun: 24,
            tools: [{ name: 'projects_request_review_v1', toolId: 'projects.request-review', write: true }],
            versions: [{ script: 'done("v1");', status: 'live', authorActorId: 'colleague', createdAt: '2026-11-01T08:00:00Z' }]
          }
        }
      }
    }
  };
}

async function configure(limits?: Partial<AssistantLimitsInEffect>, language = 'en'): Promise<void> {
  TestBed.configureTestingModule({
    providers: [
      provideTranslateService({ fallbackLang: 'en' }),
      provideNhAssistant({ apiBaseUrl: '/api/assistant', getAccessToken: () => 'token' }),
      provideNhAssistantMockApi(scenario(limits))
    ]
  });
  await firstValueFrom(TestBed.inject(TranslateService).use(language));
}

async function render<T>(component: Type<T>): Promise<{ fixture: ComponentFixture<T>; element: HTMLElement }> {
  const fixture = TestBed.createComponent(component);
  await settle(fixture);
  return { fixture, element: fixture.nativeElement as HTMLElement };
}

function text(element: Element | null | undefined): string {
  return element?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
}

async function call(method: string, path: string, body?: unknown): Promise<{ status: number; body: any }> {
  const response = await TestBed.inject(NhAssistantMockBackend).fetch(`/api/assistant/${path}`, {
    method,
    body: body === undefined ? undefined : JSON.stringify(body)
  });
  const content = await response.text();
  return { status: response.status, body: content ? JSON.parse(content) : null };
}

async function openRuleScripts(fixture: ComponentFixture<unknown>, element: HTMLElement): Promise<HTMLElement> {
  const page = await openAdminAgent(fixture, element, 'document-check', 'build');
  return page.querySelector('[data-rule-scripts]') as HTMLElement;
}

/** A valid script of exactly `length` characters: a comment and the end of the run. */
function script(length: number): string {
  const end = '\ndone("ok");';
  return '// ' + 'x'.repeat(length - 3 - end.length) + end;
}

describe('Limits of agent work in the administration', () => {
  it('names the limits in effect in the rule script section and counts the editor against the raised script length', async () => {
    await configure(raised);
    const { fixture, element } = await render(NhAssistantAdminAgentsComponent);
    const section = await openRuleScripts(fixture, element);

    expect(text(section.querySelector('[data-rule-script-limits-in-effect]')))
      .toMatch(/^Scripts of at most 20000 characters, at most 32 write\(s\) per run, dry runs on at most 30 subjects /);
    expect(text(section.querySelector('[data-rule-script-limits-floor]')))
      .toBe('Raised on this installation. Every installation allows 10000 characters, 16 write(s) and 20 subjects.');
    // The ceiling's 24 writes per run fit the raised limit.
    expect(text(section.querySelector('[data-rule-script-ceiling]'))).toContain('At most 24 write(s) per run');

    (section.querySelector('[data-rule-script-new]') as HTMLButtonElement | null)?.click();
    await settle(fixture);
    const counter = section.querySelector('[data-rule-script-length]');
    expect(text(counter)).toContain('20000');
  }, formFlowTimeout);

  it('reads an older server without limits as today\'s values and cuts the ceiling to them', async () => {
    await configure();
    const { fixture, element } = await render(NhAssistantAdminAgentsComponent);
    const section = await openRuleScripts(fixture, element);

    expect(text(section.querySelector('[data-rule-script-limits-in-effect]')))
      .toBe('Scripts of at most 10000 characters, at most 16 write(s) per run, dry runs on at most 20 subjects');
    // Nothing raised: no word about other installations.
    expect(section.querySelector('[data-rule-script-limits-floor]')).toBeNull();
    expect(text(section.querySelector('[data-rule-script-ceiling]'))).toContain('At most 16 write(s) per run');
  }, formFlowTimeout);

  it('says nothing about other installations when only limits the section does not name are raised', async () => {
    await configure({ maxInputPayloadCharacters: 16_000 });
    const { fixture, element } = await render(NhAssistantAdminAgentsComponent);
    const section = await openRuleScripts(fixture, element);

    expect(text(section.querySelector('[data-rule-script-limits-in-effect]')))
      .toBe('Scripts of at most 10000 characters, at most 16 write(s) per run, dry runs on at most 20 subjects');
    expect(section.querySelector('[data-rule-script-limits-floor]')).toBeNull();
  }, formFlowTimeout);

  it('reads in Dutch', async () => {
    await configure(raised, 'nl');
    const { fixture, element } = await render(NhAssistantAdminAgentsComponent);
    const section = await openRuleScripts(fixture, element);

    expect(text(section.querySelector('[data-rule-script-limits-in-effect]')))
      .toMatch(/^Scripts van hoogstens 20000 tekens, hoogstens 32 wijziging\(en\) per run, proefruns op hoogstens 30 onderwerpen /);
    expect(text(section.querySelector('[data-rule-script-limits-floor]')))
      .toBe('Verhoogd op deze installatie. Elke installatie staat 10000 tekens, 16 wijziging(en) en 20 onderwerpen toe.');
  }, formFlowTimeout);

  it('says in the trigger form how large the event\'s payload may be for the rules', async () => {
    await configure(raised);
    TestBed.runInInjectionContext(() => startNhAssistantAdminTranslations());
    const catalog = await firstValueFrom(TestBed.inject(NhAssistantAdminApiService).getRunCatalog());

    const withLimits = TestBed.createComponent(NhAssistantTriggerFormComponent);
    withLimits.componentRef.setInput('agentId', 'document-check');
    withLimits.componentRef.setInput('catalog', catalog satisfies RunCatalog);
    const olderServer = TestBed.createComponent(NhAssistantTriggerFormComponent);
    olderServer.componentRef.setInput('agentId', 'document-check');
    olderServer.componentRef.setInput('catalog', { ...catalog, limits: undefined } satisfies RunCatalog);
    await settle(withLimits);
    await settle(olderServer);

    expect(catalog.limits?.maxInputPayloadCharacters).toBe(16_000);
    expect(text((withLimits.nativeElement as HTMLElement).querySelector('[data-trigger-payload-limit]')))
      .toBe('The event\'s data reaches the agent\'s rules as JSON of at most 16000 characters.');
    expect(text((olderServer.nativeElement as HTMLElement).querySelector('[data-trigger-payload-limit]')))
      .toBe('The event\'s data reaches the agent\'s rules as JSON of at most 4000 characters.');
  }, formFlowTimeout);

  it('returns the limits from the mock API and refuses what is beyond them', async () => {
    await configure(raised);
    const base = 'admin/agents/document-check/rule-script';

    const read = await call('GET', base);
    const catalog = await call('GET', `${base}/catalog`);
    const longer = await call('POST', `${base}/versions`, { script: script(15_000), writes: [], expectedRevision: (read.body as RuleScript).revision });
    const tooLong = await call('POST', `${base}/versions`, { script: script(20_001), writes: [], expectedRevision: longer.body.revision });
    const subjects = (count: number) => ({ subjects: Array.from({ length: count }, (_, index) => ({ type: 'project', id: `P-${index}` })) });
    const thirty = await call('POST', `${base}/versions/2/dry-run`, subjects(30));
    const thirtyOne = await call('POST', `${base}/versions/2/dry-run`, subjects(31));
    const runCatalog = await call('GET', 'admin/run-catalog');

    // The floor is today's values, as the server returns it (AO-14).
    expect((read.body as RuleScript).limits).toEqual({ ...NH_ASSISTANT_DEFAULT_LIMITS, floor: { ...NH_ASSISTANT_DEFAULT_LIMITS }, ...raised });
    expect((read.body as RuleScript).ceiling.maxWritesPerRun).toBe(24);
    expect([catalog.body.maxScriptLength, catalog.body.maxWritesPerRun]).toEqual([20_000, 24]);
    expect(longer.status).toBe(200);
    expect([tooLong.status, tooLong.body.errors]).toEqual([400, { script: ['too-long'] }]);
    expect([thirty.status, thirty.body.subjectCount]).toEqual([200, 30]);
    expect([thirtyOne.status, thirtyOne.body.code]).toEqual([400, 'assistant-rule-script-subjects-invalid']);
    expect(runCatalog.body.limits.maxInputPayloadCharacters).toBe(16_000);
    expect(runCatalog.body.limits.floor.maxInputPayloadCharacters).toBe(4_000);
  });
});
