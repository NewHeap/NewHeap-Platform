import { Type } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateService, provideTranslateService } from '@ngx-translate/core';
import { NhAssistantMockAdminAgent, NhAssistantMockBackend, NhAssistantMockScenario, provideNhAssistantMockApi } from '@newheap/platform-ai-chat/testing';
import { firstValueFrom } from 'rxjs';
import { NhAssistantAdminAgentsComponent } from '../../../admin/src/public-api';
import { AdminAgent } from '../models/assistant-admin.models';
import { AgentPackage, AgentPackagePart, AgentPackagePreview } from '../models/assistant-agent-package.models';
import { RuleScript } from '../models/assistant-rule-script.models';
import { provideNhAssistant } from '../provide-nh-assistant';
import { openAdminAgent, settleAdmin as settle } from './nh-assistant-admin-navigation';

/**
 * AO-18: with the rule script ceiling's `importAsCandidate` (or four eyes) a rule script an agent package brings
 * arrives as the candidate in the importing administrator's name while the live version keeps running. The
 * preview says so per part (`asCandidate`), the import dialog shows "Will be saved as a candidate", the link
 * counts the candidate as the package's version, and without the option an import sets the rule script live as
 * before. The rule script section names the ceiling's choice.
 */

/** A form flow renders several times; one generous timeout covers it. */
const formFlowTimeout = 20_000;

const planner: NhAssistantMockAdminAgent = {
  source: 'code', id: 'planner', displayName: 'Planner', description: 'Plans projects.', instructions: 'Plan the project.',
  toolSelectors: ['projects.*'], mcpServerIds: [], requiredPolicy: null, autonomy: 'execute', isEnabled: true
};

/** The intake desk with its intake skill, its own rule script and the skill's, as another host exported it. */
function intakePackage(version: number, ownScript: string): AgentPackage {
  return {
    format: 'newheap.assistant.agent-package',
    formatVersion: 1,
    package: { id: 'intake', version },
    agents: [
      {
        id: 'intake-desk',
        source: 'admin',
        definition: {
          displayName: 'Intake desk', description: 'Takes in new projects.', instructions: 'Review each intake.', toolSelectors: ['projects.*'],
          autonomy: 'propose', worksOnSubjectTypes: ['project'], worksOnAllSubjects: false, worksOnApplication: false
        },
        runSettings: { accountability: 'agent' },
        skills: [{ id: 'intake', description: 'Reviews an intake.', instructions: 'Check the intake.' }],
        ruleScripts: [
          { script: ownScript },
          { script: 'done("intake checked");', skill: 'intake' }
        ]
      }
    ]
  };
}

function scenario(ceiling: { importAsCandidate?: boolean; requireFourEyes?: boolean }): NhAssistantMockScenario {
  return {
    agents: [{ id: 'planner', version: 1, displayNameKey: 'Planner', descriptionKey: 'Plans projects.', canMutate: true }],
    turns: [],
    subjectTypes: [{ id: 'project', names: { en: 'Project' }, subjects: [] }],
    admin: {
      runCatalog: { triggerEvents: [], subjectSets: [], ruleHandlers: [], approvalPolicies: [], profiles: [] },
      agents: [planner],
      ruleScripts: { ...ceiling, agents: { 'intake-desk': {} } }
    }
  };
}

async function configure(script: NhAssistantMockScenario): Promise<void> {
  TestBed.resetTestingModule();
  TestBed.configureTestingModule({
    providers: [
      provideTranslateService({ fallbackLang: 'en' }),
      provideNhAssistant({ apiBaseUrl: '/api/assistant', getAccessToken: () => 'token' }),
      provideNhAssistantMockApi(script)
    ]
  });
  await firstValueFrom(TestBed.inject(TranslateService).use('en'));
}

async function call(method: string, path: string, body?: unknown): Promise<{ status: number; body: any }> {
  const response = await TestBed.inject(NhAssistantMockBackend).fetch(`/api/assistant/${path}`, {
    method,
    body: body === undefined ? undefined : JSON.stringify(body)
  });
  const content = await response.text();
  return { status: response.status, body: content ? JSON.parse(content) : null };
}

function part(parts: readonly AgentPackagePart[], key: string): AgentPackagePart {
  const found = parts.find(item => item.agentId === 'intake-desk' && item.part === key);
  if (!found) {
    throw new Error(`Part ${key} not found.`);
  }
  return found;
}

async function ruleScript(skillId: string | null = null): Promise<RuleScript> {
  const path = skillId === null ? 'admin/agents/intake-desk/rule-script' : `admin/agents/intake-desk/skills/${skillId}/rule-script`;
  const read = await call('GET', path);
  expect(read.status).withContext(JSON.stringify(read.body)).toBe(200);
  return read.body as RuleScript;
}

async function render<T>(component: Type<T>): Promise<{ fixture: ComponentFixture<T>; element: HTMLElement }> {
  const fixture = TestBed.createComponent(component);
  await settle(fixture);
  return { fixture, element: fixture.nativeElement as HTMLElement };
}

async function click(fixture: ComponentFixture<unknown>, element: Element | null): Promise<HTMLElement> {
  expect(element).withContext('the element to click').not.toBeNull();
  (element as HTMLElement).click();
  await settle(fixture);
  return fixture.nativeElement as HTMLElement;
}

function text(element: Element | null | undefined): string {
  return element?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
}

describe('Imported rule scripts in the mock API (AO-18)', () => {
  afterEach(() => TestBed.resetTestingModule());

  it('saves new and changed rule scripts as candidates while the live version keeps running', async () => {
    await configure(scenario({ importAsCandidate: true }));

    // A new agent: the preview names both rule scripts as candidates, without a candidate's version yet.
    const first = intakePackage(1, 'done("one");');
    let preview = (await call('POST', 'admin/agent-packages/preview', { package: first })).body as AgentPackagePreview;
    expect(preview.importable).withContext(JSON.stringify(preview.parts)).toBeTrue();
    expect([part(preview.parts, 'ruleScript').outcome, part(preview.parts, 'ruleScript').asCandidate, part(preview.parts, 'ruleScript').candidateVersion ?? null])
      .toEqual(['created', true, null]);
    expect(part(preview.parts, 'ruleScript:intake').asCandidate).toBeTrue();
    expect(part(preview.parts, 'agent').asCandidate).toBeUndefined();
    // The preview changed nothing.
    expect(((await call('GET', 'admin/agents')).body as AdminAgent[]).map(agent => agent.id)).toEqual(['planner']);

    const imported = await call('POST', 'admin/agent-packages/import', { package: first });
    expect(imported.status).withContext(JSON.stringify(imported.body)).toBe(200);
    expect(part(imported.body.parts, 'ruleScript').candidateVersion).toBe(1);
    let own = await ruleScript();
    expect([own.liveVersion, own.candidateVersion, own.ceiling.importAsCandidate]).toEqual([null, 1, true]);
    expect([own.versions[0].status, own.versions[0].authorActorId]).toEqual(['candidate', 'current-user']);
    expect((await ruleScript('intake')).candidateVersion).toBe(1);

    // An administrator sets the candidate live through the normal flow.
    const live = await call('POST', 'admin/agents/intake-desk/rule-script/versions/1/live', { expectedRevision: own.revision });
    expect(live.status).withContext(JSON.stringify(live.body)).toBe(200);

    // A changed script waits as the candidate; the skill's, still the candidate of the first import, is unchanged.
    const second = intakePackage(2, 'done("two");');
    preview = (await call('POST', 'admin/agent-packages/preview', { package: second })).body as AgentPackagePreview;
    expect([part(preview.parts, 'ruleScript').outcome, part(preview.parts, 'ruleScript').changedLocally, part(preview.parts, 'ruleScript').asCandidate])
      .toEqual(['changed', false, true]);
    expect([part(preview.parts, 'ruleScript:intake').outcome, part(preview.parts, 'ruleScript:intake').asCandidate]).toEqual(['unchanged', true]);
    expect((await call('POST', 'admin/agent-packages/import', { package: second })).status).toBe(200);
    own = await ruleScript();
    expect([own.liveVersion, own.candidateVersion]).toEqual([1, 2]);
    expect(own.versions.find(version => version.version === 1)?.script).toBe('done("one");');
    expect(own.versions.find(version => version.version === 2)?.script).toBe('done("two");');
    expect((await ruleScript('intake')).versions.length).toBe(1);

    // The link holds the package's version, which waits as the candidate: no local change.
    const agent = ((await call('GET', 'admin/agents')).body as AdminAgent[]).find(item => item.id === 'intake-desk')!;
    expect(agent.package?.parts.find(item => item.part === 'ruleScript')?.changedLocally).toBeFalse();
  });

  it('sets the rule script live without the option, and makes a candidate under four eyes', async () => {
    await configure(scenario({}));
    let preview = (await call('POST', 'admin/agent-packages/preview', { package: intakePackage(1, 'done("one");') })).body as AgentPackagePreview;
    expect(preview.parts.every(item => item.asCandidate === undefined)).toBeTrue();
    expect((await call('POST', 'admin/agent-packages/import', { package: intakePackage(1, 'done("one");') })).status).toBe(200);
    let own = await ruleScript();
    expect([own.liveVersion, own.candidateVersion, own.ceiling.importAsCandidate]).toEqual([1, null, false]);

    await configure(scenario({ requireFourEyes: true }));
    preview = (await call('POST', 'admin/agent-packages/preview', { package: intakePackage(1, 'done("one");') })).body as AgentPackagePreview;
    expect(part(preview.parts, 'ruleScript').asCandidate).toBeTrue();
    expect((await call('POST', 'admin/agent-packages/import', { package: intakePackage(1, 'done("one");') })).status).toBe(200);
    own = await ruleScript();
    expect([own.liveVersion, own.candidateVersion, own.ceiling.importAsCandidate]).toEqual([null, 1, false]);
  });
});

describe('The import dialog with rule scripts as candidates (AO-18)', () => {
  afterEach(() => TestBed.resetTestingModule());

  it('says per rule script that it will be saved as a candidate, and the rule script section names the choice', async () => {
    await configure(scenario({ importAsCandidate: true }));
    const { fixture, element } = await render(NhAssistantAdminAgentsComponent);
    let page = await click(fixture, element.querySelector('[data-import-package]'));
    const textArea = page.querySelector('[data-package-text]') as HTMLTextAreaElement;
    textArea.value = JSON.stringify(intakePackage(1, 'done("one");'));
    textArea.dispatchEvent(new Event('input'));
    await settle(fixture);
    page = await click(fixture, page.querySelector('[data-import-preview-action]'));

    const own = page.querySelector('[data-import-agent="intake-desk"] [data-import-part="ruleScript"]') as HTMLElement;
    expect(text(own.querySelector('th'))).toBe('Rule script');
    expect(text(own.querySelector('[data-part-as-candidate] .badge'))).toBe('Will be saved as a candidate');
    expect(text(own.querySelector('[data-part-as-candidate] .muted'))).toBe('The live version keeps running until an administrator sets the candidate live.');
    const skill = page.querySelector('[data-import-agent="intake-desk"] [data-import-part="ruleScript:intake"]') as HTMLElement;
    expect(text(skill.querySelector('th'))).toBe('Rule script of skill intake');
    expect(skill.querySelector('[data-part-as-candidate]')).not.toBeNull();
    expect(page.querySelector('[data-import-agent="intake-desk"] [data-import-part="agent"] [data-part-as-candidate]')).toBeNull();

    page = await click(fixture, page.querySelector('[data-import-apply-action]'));
    expect(text(page.querySelector('[data-import-result] [data-import-part="ruleScript"] [data-part-as-candidate] .badge'))).toBe('Saved as a candidate');
    page = await click(fixture, page.querySelector('[data-import-close]'));

    page = await openAdminAgent(fixture, page, 'intake-desk', 'build');
    const section = page.querySelector('[data-rule-scripts]') as HTMLElement;
    expect(text(section.querySelector('[data-rule-script-import-as-candidate]'))).toContain('arrives as the candidate');
  }, formFlowTimeout);
});
