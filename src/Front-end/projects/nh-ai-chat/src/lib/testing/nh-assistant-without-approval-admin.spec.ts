import { Type } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateService, provideTranslateService } from '@ngx-translate/core';
import { NhAssistantMockBackend, NhAssistantMockScenario, NhAssistantMockWithoutApprovalSetup, provideNhAssistantMockApi } from '@newheap/platform-ai-chat/testing';
import { firstValueFrom } from 'rxjs';
import { NhAssistantAdminAgentsComponent, NhAssistantAdminComponent } from '../../../admin/src/public-api';
import { AgentWithoutApproval, ToolCatalogEntry, WithoutApprovalSwitch, WithoutApprovalVersion } from '../models/assistant-admin.models';
import { provideNhAssistant } from '../provide-nh-assistant';
import { openAdminAgent as openAgent, settleAdmin as settle } from './nh-assistant-admin-navigation';

/**
 * FB82: the kinds of action an agent may run without approval, on the agent's Rollout. A tool whose code
 * allows it lists with its switch; it goes to shadow first, and only from shadow live, with a note, and it
 * goes back to shadow or off at any time. The mock API keeps the versions and refuses what the server refuses.
 */

function scenario(canAdminister = true, kinds = false, withoutApproval?: NhAssistantMockWithoutApprovalSetup): NhAssistantMockScenario {
  return {
    agents: [{ id: 'chat-helper', version: 1, displayNameKey: 'Chat helper', descriptionKey: 'Helps in the chat.', canMutate: false }],
    turns: [],
    subjectTypes: [{ id: 'project', names: { en: 'Project', nl: 'Project' }, subjects: [] }],
    admin: {
      canAdminister,
      tools: [
        { id: 'projects.complete-task', source: 'local', effect: 'idempotent-mutation', description: 'Complete a task.', allowWithoutApproval: true },
        { id: 'projects.change-status', source: 'local', effect: 'mutation', description: 'Change the status.', allowWithoutApproval: kinds },
        { id: 'projects.add-task', source: 'local', effect: 'mutation', description: 'Add a task.', allowWithoutApproval: kinds }
      ],
      agents: [
        {
          source: 'code', id: 'planner', displayName: 'Project planner', description: 'Plans projects.', instructions: 'Plan.',
          toolSelectors: ['projects.*'], mcpServerIds: [], requiredPolicy: null, autonomy: 'execute', isEnabled: true,
          worksOnSubjectTypes: ['project'], worksOnAllSubjects: false,
          skills: [{ skillId: 'notes', description: 'Writes notes.' }]
        },
        {
          source: 'code', id: 'chat-helper', displayName: 'Chat helper', description: 'Helps in the chat.', instructions: 'Help.',
          toolSelectors: ['projects.*'], mcpServerIds: [], requiredPolicy: null, autonomy: 'execute', isEnabled: true,
          chatOnly: true
        }
      ],
      runCatalog: { triggerEvents: [], subjectSets: [], ruleHandlers: [], approvalPolicies: [], profiles: [] },
      withoutApproval
    }
  };
}

async function configure(canAdminister = true, language = 'en', kinds = false, withoutApproval?: NhAssistantMockWithoutApprovalSetup): Promise<void> {
  TestBed.configureTestingModule({
    providers: [
      provideTranslateService({ fallbackLang: 'en' }),
      provideNhAssistant({ apiBaseUrl: '/api/assistant', getAccessToken: () => 'token' }),
      provideNhAssistantMockApi(scenario(canAdminister, kinds, withoutApproval))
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

async function choose(fixture: ComponentFixture<unknown>, row: HTMLElement, mode: string, note?: string): Promise<void> {
  (row.querySelector(`[data-without-approval-action="${mode}"]`) as HTMLButtonElement).click();
  await settle(fixture);
  if (note !== undefined) {
    const input = row.querySelector('[data-without-approval-reason]') as HTMLInputElement;
    input.value = note;
    input.dispatchEvent(new Event('input'));
  }
  (row.querySelector('[data-without-approval-confirm]') as HTMLButtonElement).click();
  await settle(fixture);
}

describe('Running a kind of action without approval in the administration', () => {
  it('lists the tools that allow it on the rollout and goes to shadow first, then live, then off', async () => {
    await configure();
    const { fixture, element } = await render(NhAssistantAdminAgentsComponent);
    const page = await openAgent(fixture, element, 'planner', 'rollout');
    const section = page.querySelector('[data-without-approval]') as HTMLElement;
    const row = () => section.querySelector('[data-without-approval-tool="projects.complete-task"]') as HTMLElement;

    // Only the tool whose code allows it lists, asking for approval, with shadow as its only way on.
    expect(section.querySelectorAll('[data-without-approval-tool]').length).toBe(1);
    expect(row().getAttribute('data-without-approval-mode')).toBe('off');
    expect(text(row().querySelector('[data-without-approval-status]'))).toBe('Asks for approval');
    expect(Array.from(row().querySelectorAll('[data-without-approval-action]')).map(item => item.getAttribute('data-without-approval-action'))).toEqual(['shadow']);

    // Shadow explains that proposals still wait and keeps the note.
    (row().querySelector('[data-without-approval-action="shadow"]') as HTMLButtonElement).click();
    await settle(fixture);
    expect(text(row().querySelector('[data-without-approval-form] p'))).toContain('still wait for approval');
    (row().querySelector('[data-without-approval-confirm]') as HTMLButtonElement).click();
    await settle(fixture);
    expect(row().getAttribute('data-without-approval-mode')).toBe('shadow');
    expect(text(row().querySelector('[data-without-approval-changed]'))).toContain('Version 1');
    expect(Array.from(row().querySelectorAll('[data-without-approval-action]')).map(item => item.getAttribute('data-without-approval-action'))).toEqual(['live', 'off']);

    await choose(fixture, row(), 'live', 'Approved as a rule for a month');
    expect(row().getAttribute('data-without-approval-mode')).toBe('live');
    expect(text(row().querySelector('[data-without-approval-status]'))).toBe('Runs without approval');
    expect(text(row())).toContain('Approved as a rule for a month');

    await choose(fixture, row(), 'off');
    expect(row().getAttribute('data-without-approval-mode')).toBe('off');

    const versions = (await call('GET', 'admin/agents/planner/tools/projects.complete-task/without-approval/versions')).body as WithoutApprovalVersion[];
    expect(versions.map(version => [version.version, version.mode])).toEqual([[3, 'off'], [2, 'live'], [1, 'shadow']]);
  });

  it('shows why a refused switch did not apply', async () => {
    await configure();
    const { fixture, element } = await render(NhAssistantAdminAgentsComponent);
    const page = await openAgent(fixture, element, 'planner', 'rollout');
    // Someone else switched it in the meantime, so the version the page read is stale.
    await call('PUT', 'admin/agents/planner/tools/projects.complete-task/without-approval', { mode: 'shadow', expectedVersion: 0 });
    const row = page.querySelector('[data-without-approval-tool="projects.complete-task"]') as HTMLElement;

    await choose(fixture, row, 'shadow');

    expect(row.querySelector('[data-without-approval-error]')).not.toBeNull();
    expect(text(row.querySelector('[data-without-approval-error]'))).not.toBe('');
  });

  it('reads in Dutch', async () => {
    await configure(true, 'nl');
    const { fixture, element } = await render(NhAssistantAdminAgentsComponent);
    const page = await openAgent(fixture, element, 'planner', 'rollout');
    const section = page.querySelector('[data-without-approval]') as HTMLElement;

    expect(text(section.querySelector('h4'))).toBe('Soorten acties zonder goedkeuring');
    expect(text(section.querySelector('[data-without-approval-status]'))).toBe('Vraagt om goedkeuring');
    expect(section.querySelector('[data-without-approval-not-applicable]')).toBeNull();
  });

  it('is refused by the mock API as by the server: live only from shadow, the code key and the administration policy', async () => {
    await configure();
    const route = 'admin/agents/planner/tools/projects.complete-task/without-approval';

    const listed = (await call('GET', 'admin/agents/planner/without-approval')).body as AgentWithoutApproval;
    const tools = (await call('GET', 'admin/tools')).body as ToolCatalogEntry[];
    expect(listed.applies).toBeTrue();
    expect(listed.tools.map(tool => [tool.toolId, tool.mode, tool.version])).toEqual([['projects.complete-task', 'off', 0]]);
    expect(tools.find(tool => tool.id === 'projects.change-status')?.allowWithoutApproval).toBeFalse();

    const liveFirst = await call('PUT', route, { mode: 'live', expectedVersion: 0 });
    const withoutKey = await call('PUT', 'admin/agents/planner/tools/projects.change-status/without-approval', { mode: 'shadow', expectedVersion: 0 });
    const chatOnly = await call('PUT', 'admin/agents/chat-helper/tools/projects.complete-task/without-approval', { mode: 'shadow', expectedVersion: 0 });
    const invalid = await call('PUT', route, { mode: 'sometimes', expectedVersion: 0 });
    const shadow = await call('PUT', route, { mode: 'shadow', expectedVersion: 0 });
    const stale = await call('PUT', route, { mode: 'live', expectedVersion: 0 });

    expect([liveFirst.status, liveFirst.body.code]).toEqual([409, 'assistant-without-approval-shadow-first']);
    expect([withoutKey.status, withoutKey.body.code]).toEqual([409, 'assistant-without-approval-not-allowed']);
    expect([chatOnly.status, chatOnly.body.code]).toEqual([409, 'assistant-without-approval-not-allowed']);
    expect(invalid.status).toBe(400);
    expect((shadow.body as WithoutApprovalSwitch).version).toBe(1);
    expect([stale.status, stale.body.code]).toEqual([409, 'assistant-version-conflict']);
  });

  it('offers the switch next to the numbers of the view per kind of action and warns before a kind that is no candidate goes live', async () => {
    await configure(true, 'en', true);
    const fixture = TestBed.createComponent(NhAssistantAdminComponent);
    fixture.componentRef.setInput('initialTab', 'proposal-kinds');
    await settle(fixture);
    const element = fixture.nativeElement as HTMLElement;
    const action = (agentId: string, toolId: string) =>
      element.querySelector(`tr[data-agent-id="${agentId}"][data-tool-id="${toolId}"] [data-without-approval-action-for]`) as HTMLElement;

    // The routine status change of the planner, a candidate: its switch sits in the row's last column.
    const planner = () => action('planner', 'projects.change-status').querySelector('[data-without-approval-switch]') as HTMLElement;
    expect(planner().getAttribute('data-without-approval-switch-mode')).toBe('off');
    // The chat helper does no work of its own: its row shows the switch without changes.
    expect(action('chat-helper', 'projects.change-status').querySelector('[data-without-approval-action]')).toBeNull();

    await choose(fixture, planner(), 'shadow');
    (planner().querySelector('[data-without-approval-action="live"]') as HTMLButtonElement).click();
    await settle(fixture);
    // A candidate goes live without a warning.
    expect(planner().querySelector('[data-without-approval-not-candidate]')).toBeNull();
    (planner().querySelector('[data-without-approval-confirm]') as HTMLButtonElement).click();
    await settle(fixture);
    expect(planner().getAttribute('data-without-approval-switch-mode')).toBe('live');

    // The task kind misses thresholds: going live names them first, and the administrator decides.
    (element.querySelector('tbody[data-kind="projects.add-task"] .kind-toggle') as HTMLButtonElement).click();
    await settle(fixture);
    const task = () => action('planner', 'projects.add-task').querySelector('[data-without-approval-switch]') as HTMLElement;
    await choose(fixture, task(), 'shadow');
    (task().querySelector('[data-without-approval-action="live"]') as HTMLButtonElement).click();
    await settle(fixture);
    const warning = task().querySelector('[data-without-approval-not-candidate]');
    expect(warning).not.toBeNull();
    expect(Array.from(warning!.querySelectorAll('[data-reason]')).map(item => item.getAttribute('data-reason')))
      .toEqual(['too-few-decisions', 'approval-rate-too-low', 'recent-rejection']);
    (task().querySelector('[data-without-approval-confirm]') as HTMLButtonElement).click();
    await settle(fixture);
    expect(task().getAttribute('data-without-approval-switch-mode')).toBe('live');
  });

  it('answers 403 to someone outside the administration', async () => {
    await configure(false);

    const read = await call('GET', 'admin/agents/planner/without-approval');
    const write = await call('PUT', 'admin/agents/planner/tools/projects.complete-task/without-approval', { mode: 'shadow', expectedVersion: 0 });

    expect([read.status, read.body.code]).toEqual([403, 'assistant-forbidden']);
    expect([write.status, write.body.code]).toEqual([403, 'assistant-forbidden']);
  });
});

/**
 * AO-1, AO-2, AO-3 and AO-5: the application's setting caps every switch, the agent's rules use the switches,
 * a new rule script and repeated failures put a switch back in shadow, a tool the application executes says so,
 * and an administrator sets a daily maximum lower than the application's.
 */
describe('Running without approval within the application\'s setting and bounds', () => {
  const route = 'admin/agents/planner/tools/projects.complete-task/without-approval';

  it('shows a setting that allows shadow only, keeps a live switch in shadow and offers no step beyond it', async () => {
    await configure(true, 'en', false, {
      setting: { mode: 'shadow-only', maxRunsPerDay: 20, fallbackAfterFailures: 3, fallbackPeriodHours: 24 },
      rules: { planner: { ruleScripts: true, rules: true } },
      switches: [{ agentId: 'planner', toolId: 'projects.complete-task', mode: 'live', runsToday: 4 }]
    });
    const { fixture, element } = await render(NhAssistantAdminAgentsComponent);
    const page = await openAgent(fixture, element, 'planner', 'rollout');
    const section = page.querySelector('[data-without-approval]') as HTMLElement;
    const row = section.querySelector('[data-without-approval-tool="projects.complete-task"]') as HTMLElement;

    expect(section.querySelector('[data-without-approval-setting]')?.getAttribute('data-setting')).toBe('shadow-only');
    expect(text(section.querySelector('[data-without-approval-bounds]'))).toContain('At most 20 runs');
    expect(text(section.querySelector('[data-without-approval-bounds]'))).toContain('After 3 failed, stale or uncertain outcomes within 24 hours');
    expect(section.querySelector('[data-without-approval-rule-scripts]')).not.toBeNull();
    expect(section.querySelector('[data-without-approval-code-rules]')).not.toBeNull();
    // Set live, it reads as shadow under the setting; live is not offered, off and back to shadow are.
    expect(row.getAttribute('data-without-approval-mode')).toBe('shadow');
    expect(text(row.querySelector('[data-without-approval-held]'))).toContain('keeps it at: In shadow');
    expect(text(row.querySelector('[data-without-approval-runs-today]'))).toBe('4 of 20 runs without approval today');
    expect(Array.from(row.querySelectorAll('[data-without-approval-action]')).map(item => item.getAttribute('data-without-approval-action'))).toEqual(['off']);

    // The mock refuses a step beyond the setting as the server does, naming the layer that lowered it (AO-24).
    const live = await call('PUT', route, { mode: 'live', expectedVersion: 1 });
    expect([live.status, live.body.code, live.body.errors?.loweredBy]).toEqual([409, 'assistant-without-approval-setting', ['configuration']]);
    expect(text(section.querySelector('[data-without-approval-lowered-by]'))).toBe('Lowered by this installation\'s configuration.');
  });

  it('names the application\'s own setting that lowered running without approval (AO-24)', async () => {
    await configure(true, 'en', false, {
      setting: { mode: 'shadow-only', loweredBy: 'installation-autonomy' },
      switches: [{ agentId: 'planner', toolId: 'projects.complete-task', mode: 'live' }]
    });
    const { fixture, element } = await render(NhAssistantAdminAgentsComponent);
    const page = await openAgent(fixture, element, 'planner', 'rollout');
    const lowered = page.querySelector('[data-without-approval-lowered-by]') as HTMLElement;

    expect(lowered.getAttribute('data-layer')).toBe('installation-autonomy');
    expect(text(lowered)).toBe('Lowered by the application\'s own setting installation-autonomy.');
    const live = await call('PUT', route, { mode: 'live', expectedVersion: 1 });
    expect(live.body.errors?.loweredBy).toEqual(['installation-autonomy']);
  });

  it('lets nothing on under a setting that is off', async () => {
    await configure(true, 'en', false, { setting: { mode: 'off' } });
    const { fixture, element } = await render(NhAssistantAdminAgentsComponent);
    const page = await openAgent(fixture, element, 'planner', 'rollout');
    const row = page.querySelector('[data-without-approval-tool="projects.complete-task"]') as HTMLElement;

    expect(page.querySelector('[data-without-approval-setting]')?.getAttribute('data-setting')).toBe('off');
    expect(row.querySelectorAll('[data-without-approval-action]').length).toBe(0);
    const shadow = await call('PUT', route, { mode: 'shadow', expectedVersion: 0 });
    expect([shadow.status, shadow.body.code]).toEqual([409, 'assistant-without-approval-setting']);
  });

  it('says why a switch reads as shadow after a new rule script or repeated failures, and names a tool the application carries out', async () => {
    await configure(true, 'en', true, {
      switches: [
        { agentId: 'planner', toolId: 'projects.complete-task', mode: 'live', scriptChanged: true },
        { agentId: 'planner', toolId: 'projects.change-status', mode: 'shadow', reasonCode: 'repeated-failures', executedByApplication: true },
        { agentId: 'planner', toolId: 'projects.add-task', mode: 'off', executedByApplication: true, applies: false }
      ]
    });
    const { fixture, element } = await render(NhAssistantAdminAgentsComponent);
    const page = await openAgent(fixture, element, 'planner', 'rollout');
    const row = (toolId: string) => page.querySelector(`[data-without-approval-tool="${toolId}"]`) as HTMLElement;

    expect(row('projects.complete-task').getAttribute('data-without-approval-mode')).toBe('shadow');
    expect(text(row('projects.complete-task').querySelector('[data-without-approval-script-changed]'))).toContain('Another rule script');
    expect(Array.from(row('projects.complete-task').querySelectorAll('[data-without-approval-action]')).map(item => item.getAttribute('data-without-approval-action'))).toEqual(['live', 'off']);
    expect(text(row('projects.change-status').querySelector('[data-without-approval-fell-back]'))).toContain('Returned to shadow by the platform');
    expect(text(row('projects.change-status').querySelector('[data-without-approval-application]'))).toContain('approves its proposals in place of a person');
    // A tool the application carries out without allowing a switch shows no way on.
    expect(text(row('projects.add-task').querySelector('[data-without-approval-application]'))).toContain('always asks for approval');
    expect(row('projects.add-task').querySelectorAll('[data-without-approval-action]').length).toBe(0);
  });

  it('sets a daily maximum with the switch, never above the application\'s, and keeps it when only the mode changes', async () => {
    await configure(true, 'en', false, { setting: { maxRunsPerDay: 5 } });
    const { fixture, element } = await render(NhAssistantAdminAgentsComponent);
    const page = await openAgent(fixture, element, 'planner', 'rollout');
    const row = () => page.querySelector('[data-without-approval-tool="projects.complete-task"]') as HTMLElement;

    (row().querySelector('[data-without-approval-action="shadow"]') as HTMLButtonElement).click();
    await settle(fixture);
    expect(text(row().querySelector('[data-without-approval-form] .hint'))).toContain('At most 5');
    const maximum = row().querySelector('[data-without-approval-max]') as HTMLInputElement;
    maximum.value = '2';
    maximum.dispatchEvent(new Event('input'));
    (row().querySelector('[data-without-approval-confirm]') as HTMLButtonElement).click();
    await settle(fixture);
    await choose(fixture, row(), 'live');

    expect(row().getAttribute('data-without-approval-mode')).toBe('live');
    expect(text(row().querySelector('[data-without-approval-runs-today]'))).toBe('0 of 2 runs without approval today');
    const versions = (await call('GET', `${route}/versions`)).body as WithoutApprovalVersion[];
    expect(versions.map(version => [version.mode, version.maxRunsPerDay])).toEqual([['live', 2], ['shadow', 2]]);
    const tooHigh = await call('PUT', route, { mode: 'live', expectedVersion: 2, maxRunsPerDay: 6 });
    expect([tooHigh.status, tooHigh.body.errors?.maxRunsPerDay]).toEqual([400, ['not-allowed']]);
  });

  it('reads the setting in Dutch', async () => {
    await configure(true, 'nl', false, { setting: { mode: 'shadow-only' } });
    const { fixture, element } = await render(NhAssistantAdminAgentsComponent);
    const page = await openAgent(fixture, element, 'planner', 'rollout');

    expect(text(page.querySelector('[data-without-approval-setting]'))).toContain('Deze applicatie staat alleen schaduw toe');
    expect(text(page.querySelector('[data-without-approval-lowered-by]'))).toBe('Verlaagd door de configuratie van deze installatie.');
  });
});

/**
 * AO-19: a switch goes to shadow, stays live or goes live only for someone who may approve the tool themselves.
 * The form says so before the change, the refusal explains why, and lowering stays open.
 */
describe('Running without approval only for someone who could approve the kind of action', () => {
  const route = 'admin/agents/planner/tools/projects.complete-task/without-approval';
  const notApprover: NhAssistantMockWithoutApprovalSetup = {
    notApproverOf: ['projects.complete-task'],
    switches: [{ agentId: 'planner', toolId: 'projects.complete-task', mode: 'live' }]
  };

  it('explains a refused step and still lets the administrator lower the switch', async () => {
    await configure(true, 'en', false, notApprover);
    const { fixture, element } = await render(NhAssistantAdminAgentsComponent);
    const page = await openAgent(fixture, element, 'planner', 'rollout');
    const row = () => page.querySelector('[data-without-approval-tool="projects.complete-task"]') as HTMLElement;

    // Back to shadow lowers the switch: no hint, and it goes through.
    (row().querySelector('[data-without-approval-action="shadow"]') as HTMLButtonElement).click();
    await settle(fixture);
    expect(row().querySelector('[data-without-approval-approver-hint]')).toBeNull();
    (row().querySelector('[data-without-approval-confirm]') as HTMLButtonElement).click();
    await settle(fixture);
    expect(row().getAttribute('data-without-approval-mode')).toBe('shadow');

    // Live again needs the rights to approve the tool: the form says so, and the refusal explains why.
    (row().querySelector('[data-without-approval-action="live"]') as HTMLButtonElement).click();
    await settle(fixture);
    expect(text(row().querySelector('[data-without-approval-approver-hint]'))).toContain('Only a person who may approve projects.complete-task themselves');
    (row().querySelector('[data-without-approval-confirm]') as HTMLButtonElement).click();
    await settle(fixture);
    expect(text(row().querySelector('[data-without-approval-error]'))).toContain('Only someone who may approve this kind of action themselves');
    expect(row().getAttribute('data-without-approval-mode')).toBe('shadow');

    // Switching off stays open, once the refused change is closed.
    (row().querySelector('[data-without-approval-form] button.secondary[type="button"]') as HTMLButtonElement).click();
    await settle(fixture);
    (row().querySelector('[data-without-approval-action="off"]') as HTMLButtonElement).click();
    await settle(fixture);
    (row().querySelector('[data-without-approval-confirm]') as HTMLButtonElement).click();
    await settle(fixture);
    expect(row().getAttribute('data-without-approval-mode')).toBe('off');
  });

  it('is refused by the mock API as by the server, with 403 and a code of its own', async () => {
    await configure(true, 'en', false, notApprover);

    const keepLive = await call('PUT', route, { mode: 'live', expectedVersion: 1, maxRunsPerDay: 3 });
    const lowered = await call('PUT', route, { mode: 'shadow', expectedVersion: 1 });
    const raised = await call('PUT', route, { mode: 'live', expectedVersion: 2 });
    const off = await call('PUT', route, { mode: 'off', expectedVersion: 2 });
    const shadowAgain = await call('PUT', route, { mode: 'shadow', expectedVersion: 3 });

    expect([keepLive.status, keepLive.body.code]).toEqual([403, 'assistant-without-approval-not-approver']);
    expect((lowered.body as WithoutApprovalSwitch).mode).toBe('shadow');
    expect([raised.status, raised.body.code]).toEqual([403, 'assistant-without-approval-not-approver']);
    expect((off.body as WithoutApprovalSwitch).mode).toBe('off');
    expect([shadowAgain.status, shadowAgain.body.code]).toEqual([403, 'assistant-without-approval-not-approver']);
  });

  it('explains it in Dutch', async () => {
    await configure(true, 'nl', false, { notApproverOf: ['projects.complete-task'] });
    const { fixture, element } = await render(NhAssistantAdminAgentsComponent);
    const page = await openAgent(fixture, element, 'planner', 'rollout');
    const row = () => page.querySelector('[data-without-approval-tool="projects.complete-task"]') as HTMLElement;

    (row().querySelector('[data-without-approval-action="shadow"]') as HTMLButtonElement).click();
    await settle(fixture);
    expect(text(row().querySelector('[data-without-approval-approver-hint]'))).toContain('Alleen wie projects.complete-task zelf mag goedkeuren');
    (row().querySelector('[data-without-approval-confirm]') as HTMLButtonElement).click();
    await settle(fixture);
    expect(text(row().querySelector('[data-without-approval-error]'))).toContain('Alleen wie dit soort actie zelf mag goedkeuren');
  });
});
