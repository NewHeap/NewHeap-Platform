import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateService, provideTranslateService } from '@ngx-translate/core';
import {
  NhAssistantMockBackend,
  NhAssistantMockScenario,
  NhAssistantMockWithoutApprovalReport,
  provideNhAssistantMockApi
} from '@newheap/platform-ai-chat/testing';
import { firstValueFrom } from 'rxjs';
import {
  NhAssistantAdminComponent,
  NhAssistantAdminLocation,
  NhAssistantAdminWithoutApprovalReportComponent,
  NhAssistantWithoutApprovalSwitchTarget
} from '../../../admin/src/public-api';
import { WithoutApprovalReport, WithoutApprovalReportDay, WithoutApprovalReportRun, WithoutApprovalSetting } from '../models/assistant-admin.models';
import { provideNhAssistant } from '../provide-nh-assistant';
import { NhAssistantAdminApiService } from '../services/nh-assistant-admin-api.service';
import { NhAssistantPanelService } from '../services/nh-assistant-panel.service';
import { settleAdmin as settle } from './nh-assistant-admin-navigation';

/**
 * AO-12, the view "Ran on its own" across agents: the application's setting, per kind of action and agent
 * the runs without approval with their outcomes against the daily maximum, the switches that are not off,
 * the switches that fell back to shadow and the newest runs, which open as the runs view opens them. Filters
 * on agent, kind of action and period; a switch opens on its agent's Rollout. The mock API answers a fixed
 * example, or the scenario's report.
 */

const runId = '00000000-0000-4000-8500-000000000777';

function scenario(options: { canAdminister?: boolean; report?: NhAssistantMockWithoutApprovalReport; setting?: Partial<WithoutApprovalSetting> } = {}): NhAssistantMockScenario {
  return {
    agents: [],
    turns: [],
    subjectTypes: [{ id: 'project', names: { en: 'Project', nl: 'Project' }, subjects: [{ id: 'p-1', displayName: 'Office move' }] }],
    runs: [{ id: runId, agentId: 'planner', subjectType: 'project', subjectId: 'p-1', result: 'Ticked off the weekly status note.' }],
    admin: {
      canAdminister: options.canAdminister ?? true,
      tools: [
        { id: 'projects.complete-task', source: 'local', effect: 'idempotent-mutation', description: 'Complete a task.', allowWithoutApproval: true },
        { id: 'projects.schedule-follow-up', source: 'local', effect: 'mutation', description: 'Schedule a follow-up.', allowWithoutApproval: true },
        { id: 'projects.add-task', source: 'local', effect: 'mutation', description: 'Add a task.' }
      ],
      agents: [
        {
          source: 'code', id: 'planner', displayName: 'Project planner', description: 'Plans projects.', instructions: 'Plan.',
          toolSelectors: ['projects.*'], mcpServerIds: [], requiredPolicy: null, autonomy: 'execute', isEnabled: true,
          worksOnSubjectTypes: ['project'], worksOnAllSubjects: false
        },
        {
          source: 'code', id: 'reviewer', displayName: 'Project reviewer', description: 'Reviews projects.', instructions: 'Review.',
          toolSelectors: ['projects.*'], mcpServerIds: [], requiredPolicy: null, autonomy: 'execute', isEnabled: true,
          worksOnSubjectTypes: ['project'], worksOnAllSubjects: false
        }
      ],
      runCatalog: { triggerEvents: [], subjectSets: [], ruleHandlers: [], approvalPolicies: [], profiles: [] },
      withoutApproval: {
        setting: { mode: 'allowed', maxRunsPerDay: 20, fallbackAfterFailures: 3, fallbackPeriodHours: 24, ...options.setting },
        report: options.report
      }
    }
  };
}

async function configure(options: { canAdminister?: boolean; report?: NhAssistantMockWithoutApprovalReport; language?: string; setting?: Partial<WithoutApprovalSetting> } = {}): Promise<void> {
  TestBed.configureTestingModule({
    providers: [
      provideTranslateService({ fallbackLang: 'en' }),
      provideNhAssistant({ apiBaseUrl: '/api/assistant', getAccessToken: () => 'token' }),
      provideNhAssistantMockApi(scenario(options))
    ]
  });
  await firstValueFrom(TestBed.inject(TranslateService).use(options.language ?? 'en'));
}

async function render(): Promise<{ fixture: ComponentFixture<NhAssistantAdminWithoutApprovalReportComponent>; element: HTMLElement }> {
  const fixture = TestBed.createComponent(NhAssistantAdminWithoutApprovalReportComponent);
  await settle(fixture);
  return { fixture, element: fixture.nativeElement as HTMLElement };
}

function text(element: Element | null | undefined): string {
  return element?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
}

async function choose(fixture: ComponentFixture<unknown>, select: HTMLSelectElement, value: string): Promise<void> {
  select.value = value;
  select.dispatchEvent(new Event('change'));
  await settle(fixture);
}

function today(offset = 0): string {
  return new Date(Date.now() + offset * 24 * 60 * 60 * 1000).toISOString().slice(0, 10);
}

/** A run of the scenario's own report: the planner ticked a task off today, and the run can be opened. */
function ownRun(): WithoutApprovalReportRun {
  return {
    id: 'run-row-1', agentId: 'planner', toolId: 'projects.complete-task', day: today(), number: 1, switchVersion: 7,
    source: 'model', executedByApplication: false, ranAt: `${today()}T09:00:00.000Z`, outcome: 'succeeded', outcomeCode: null,
    closedAt: `${today()}T09:00:05.000Z`, conversationId: 'conversation-1', invocationId: 'invocation-1', approvalId: null,
    runId, ruleScriptHash: null, ruleScriptVersion: null
  };
}

/** The day of the scenario's own runs. */
function ownDay(runs: number): WithoutApprovalReportDay {
  return { agentId: 'planner', toolId: 'projects.complete-task', day: today(), runs, succeeded: runs, failed: 0, stale: 0, uncertain: 0, refused: 0, pending: 0 };
}

describe('The view "Ran on its own" in the administration', () => {
  it('says it is loading until the report is read', async () => {
    await configure();
    const fixture = TestBed.createComponent(NhAssistantAdminWithoutApprovalReportComponent);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    expect(text(element.querySelector('.state[role="status"]'))).toBe('Loading');
    expect(element.querySelector('[data-without-approval-report]')?.getAttribute('aria-busy')).toBe('true');

    await settle(fixture);
    expect(element.querySelector('.state[role="status"]')).toBeNull();
    expect(element.querySelector('[data-without-approval-report]')?.getAttribute('aria-busy')).toBe('false');
  });

  it('shows the setting, the runs per kind and agent against the daily maximum, the switches, a fallback and the newest runs', async () => {
    await configure();
    const { element } = await render();

    // The application's setting in effect, with its bounds.
    const setting = element.querySelector('[data-report-setting]') as HTMLElement;
    expect(setting.getAttribute('data-setting')).toBe('allowed');
    expect(text(setting.querySelector('[data-report-max-per-day]'))).toBe('At most 20 runs per agent and kind of action a day.');
    expect(text(setting.querySelector('[data-report-fallback]'))).toContain('after 3 failed, stale or uncertain runs within 24 hours');
    // Nothing lowers an allowed setting, so no layer is named (AO-24).
    expect(setting.querySelector('[data-report-lowered-by]')).toBeNull();

    // Per kind of action and agent: the runs and outcomes of the period, the busiest day against the maximum.
    const complete = element.querySelector('tr[data-report-kind="projects.complete-task"][data-report-agent-id="planner"]') as HTMLElement;
    expect(text(complete.querySelector('[data-report-runs]'))).toBe('7');
    expect(text(complete.querySelector('[data-report-succeeded]'))).toBe('5');
    expect(text(complete.querySelector('[data-report-failed]'))).toBe('1');
    expect(text(complete.querySelector('[data-report-busiest-day]'))).toBe('4 of 5');
    expect(text(complete)).toContain('Project planner');
    const followUp = element.querySelector('tr[data-report-kind="projects.schedule-follow-up"]') as HTMLElement;
    expect(text(followUp.querySelector('[data-report-failed]'))).toBe('3');
    expect(text(followUp.querySelector('[data-report-busiest-day]'))).toBe('3 of 20');

    // A switch the platform returned to shadow, with its reason, its time and the versions.
    const fallback = element.querySelector('[data-report-fallback-for="planner/projects.schedule-follow-up"]') as HTMLElement;
    expect(text(fallback)).toContain('projects.schedule-follow-up for Project planner');
    expect(text(fallback)).toContain('Returned to shadow after repeated failed, stale or uncertain runs');
    expect(text(fallback)).toContain('version 4 replaced live version 3');

    // The switches that are not off, as they were set and by whom.
    const live = element.querySelector('[data-report-switch-for="planner/projects.complete-task"]') as HTMLElement;
    expect(live.getAttribute('data-report-switch-mode')).toBe('live');
    expect(text(live)).toContain('At most 5 a day');
    const shadow = element.querySelector('[data-report-switch-for="planner/projects.schedule-follow-up"]') as HTMLElement;
    expect(text(shadow)).toContain('by the platform');

    // The newest runs first, with the switch version that let them run, their source and outcome.
    const runs = Array.from(element.querySelectorAll('[data-report-run-id]')) as HTMLElement[];
    expect(runs.length).toBe(10);
    expect(runs[0].getAttribute('data-report-outcome')).toBe('pending');
    expect(text(runs[0].querySelector('[data-report-switch-version]'))).toBe('Switch version 2');
    expect(text(runs[0])).toContain('Rule script');
    const failed = runs.find(run => run.getAttribute('data-report-outcome') === 'failed' && text(run).includes('projects.schedule-follow-up'))!;
    expect(failed.querySelector('[data-report-executed-by-application]')).not.toBeNull();
    expect(failed.querySelector('[data-report-outcome-code]')).not.toBeNull();
    expect(element.querySelector('[data-report-truncated]')).toBeNull();

    // AO-30: the history of the switches in the period, newest first, from which mode to which, by whom.
    const changes = Array.from(element.querySelectorAll('[data-report-change-kind]')) as HTMLElement[];
    expect(changes.map(item => [item.getAttribute('data-report-change-for'), item.getAttribute('data-report-change-kind'), item.getAttribute('data-report-change-version')])).toEqual([
      ['planner/projects.schedule-follow-up', 'fell-back', '4'],
      ['planner/projects.schedule-follow-up', 'changed', '3'],
      ['planner/projects.schedule-follow-up', 'went-live', '2'],
      ['planner/projects.complete-task', 'went-live', '2'],
      ['planner/projects.schedule-follow-up', 'raised-to-shadow', '1'],
      ['planner/projects.complete-task', 'raised-to-shadow', '1']
    ]);
    expect(text(changes[0])).toContain('Fell back to shadow: projects.schedule-follow-up · Project planner');
    expect(text(changes[0].querySelector('[data-report-change-detail]'))).toContain('From Live to Shadow');
    expect(text(changes[0].querySelector('[data-report-change-detail]'))).toContain('by the platform');
    expect(text(changes[0].querySelector('[data-report-change-detail]'))).toContain('Returned to shadow after repeated failed, stale or uncertain runs');
    expect(text(changes[3].querySelector('[data-report-change-detail]'))).toContain('At most 5 a day');
    expect(text(changes[3].querySelector('[data-report-change-reason]'))).toBe('Routine work of the evening round.');
    expect(element.querySelector('[data-report-changes-truncated]')).toBeNull();
  });

  it('names the layer that lowered the application\'s setting (AO-24)', async () => {
    await configure({ setting: { mode: 'shadow-only', loweredBy: 'code' } });
    const { element } = await render();
    const setting = element.querySelector('[data-report-setting]') as HTMLElement;

    expect(setting.getAttribute('data-setting')).toBe('shadow-only');
    expect(setting.querySelector('[data-report-lowered-by]')?.getAttribute('data-layer')).toBe('code');
    expect(text(setting.querySelector('[data-report-lowered-by]'))).toBe('Lowered by the application\'s code.');
  });

  it('says nothing ran when the period has no runs and no switch is on', async () => {
    await configure({ report: {} });
    const { element } = await render();

    expect(text(element.querySelector('[data-report-empty]'))).toBe('Nothing ran without approval in this period, and no switch lets anything run.');
    expect(element.querySelector('[data-report-kinds]')).toBeNull();
    // The setting still shows: it explains why nothing may run.
    expect(element.querySelector('[data-report-setting]')).not.toBeNull();
  });

  it('says why the report could not be read and reads it again', async () => {
    await configure({ canAdminister: false });
    const { fixture, element } = await render();
    const admin = TestBed.inject(NhAssistantAdminApiService);
    const read = spyOn(admin, 'getWithoutApprovalReport').and.callThrough();

    const failure = element.querySelector('[data-report-error]') as HTMLElement;
    expect(failure.getAttribute('role')).toBe('alert');
    expect(text(failure.querySelector('p'))).not.toBe('');
    expect(element.querySelector('[data-report-kinds]')).toBeNull();

    TestBed.inject(NhAssistantMockBackend).setCanAdminister(true);
    (failure.querySelector('[data-report-retry]') as HTMLButtonElement).click();
    await settle(fixture);

    expect(read).toHaveBeenCalledTimes(1);
    expect(element.querySelector('[data-report-error]')).toBeNull();
    expect(element.querySelector('[data-report-kinds]')).not.toBeNull();
  });

  it('narrows to an agent, a kind of action and a period', async () => {
    await configure();
    const admin = TestBed.inject(NhAssistantAdminApiService);
    const read = spyOn(admin, 'getWithoutApprovalReport').and.callThrough();
    const { fixture, element } = await render();
    expect(read.calls.mostRecent().args[0]).toEqual(jasmine.objectContaining({ from: today(-29), maxRuns: 200 }));

    // The filters offer the agents by name and the kinds of action whose code allows running without approval.
    const agent = element.querySelector('[data-report-agent]') as HTMLSelectElement;
    const tool = element.querySelector('[data-report-tool]') as HTMLSelectElement;
    expect(Array.from(agent.options).map(option => option.text.trim())).toEqual(['Every agent', 'Project planner', 'Project reviewer']);
    expect(Array.from(tool.options).map(option => option.value)).toEqual(['', 'projects.complete-task', 'projects.schedule-follow-up']);

    await choose(fixture, agent, 'reviewer');
    expect(read.calls.mostRecent().args[0]).toEqual(jasmine.objectContaining({ agentId: 'reviewer' }));
    expect(element.querySelector('[data-report-empty]')).not.toBeNull();

    await choose(fixture, agent, 'planner');
    await choose(fixture, tool, 'projects.schedule-follow-up');
    expect(read.calls.mostRecent().args[0]).toEqual(jasmine.objectContaining({ agentId: 'planner', toolId: 'projects.schedule-follow-up' }));
    expect(element.querySelectorAll('tr[data-report-kind]').length).toBe(1);
    expect(element.querySelectorAll('[data-report-run-id]').length).toBe(3);
    expect(element.querySelectorAll('[data-report-change-kind]').length).toBe(4);

    await choose(fixture, element.querySelector('[data-report-period]') as HTMLSelectElement, '7');
    expect(read.calls.mostRecent().args[0]).toEqual(jasmine.objectContaining({ from: today(-6), agentId: 'planner', toolId: 'projects.schedule-follow-up' }));
  });

  it('shows a refused filter at its field', async () => {
    await configure();
    const admin = TestBed.inject(NhAssistantAdminApiService);
    const { fixture, element } = await render();
    // A period the application's clock has not reached yet, as a host whose clock runs behind could ask.
    const read = admin.getWithoutApprovalReport.bind(admin);
    spyOn(admin, 'getWithoutApprovalReport').and.callFake(filter => read({ ...filter, from: today(2) }));

    await choose(fixture, element.querySelector('[data-report-period]') as HTMLSelectElement, '7');

    const period = element.querySelector('[data-report-period]') as HTMLSelectElement;
    expect(period.getAttribute('aria-invalid')).toBe('true');
    expect(text(element.querySelector(`#${period.getAttribute('aria-describedby')}`))).toContain('This period is not valid');
    expect(element.querySelector('[data-report-error]')).not.toBeNull();
  });

  it('opens a run as the runs view does and the conversation in the panel, by keyboard', async () => {
    await configure({ report: { days: [ownDay(1)], runs: [ownRun()] } });
    const panel = TestBed.inject(NhAssistantPanelService);
    const opened = spyOn(panel, 'open');
    const { fixture, element } = await render();

    // Every action is a button, so the keyboard reaches and activates it.
    const show = element.querySelector(`[data-report-open-run="run-row-1"]`) as HTMLButtonElement;
    expect(show.tagName).toBe('BUTTON');
    show.focus();
    show.click();
    await settle(fixture);

    // The run's whole result replaces the view, and the focus moves to the way back.
    expect(text(element.querySelector('[data-report-run]'))).toContain('Ticked off the weekly status note.');
    expect(document.activeElement).toBe(element.querySelector('[data-report-back]'));
    (element.querySelector('[data-report-back]') as HTMLButtonElement).click();
    await settle(fixture);
    expect(document.activeElement).toBe(element.querySelector('[data-report-open-run="run-row-1"]'));

    (element.querySelector('[data-report-open-conversation="conversation-1"]') as HTMLButtonElement).click();
    expect(opened).toHaveBeenCalledWith('conversation-1');
  });

  it('lists more runs when the period has more than it shows', async () => {
    const runs = Array.from({ length: 3 }, (_, index) => ({ ...ownRun(), id: `run-row-${index}`, number: index + 1 }));
    await configure({ report: { days: [ownDay(3)], runs } });
    const admin = TestBed.inject(NhAssistantAdminApiService);
    const original = admin.getWithoutApprovalReport.bind(admin);
    // The view lists 200 runs first; here the first page holds two of the three.
    const read = spyOn(admin, 'getWithoutApprovalReport').and.callFake(filter => original({ ...filter, maxRuns: filter?.maxRuns === 200 ? 2 : filter?.maxRuns }));
    const { fixture, element } = await render();

    expect(element.querySelectorAll('[data-report-run-id]').length).toBe(2);
    expect(text(element.querySelector('[data-report-truncated] p'))).toBe('The period has more runs than the 2 listed here.');
    (element.querySelector('[data-report-more]') as HTMLButtonElement).click();
    await settle(fixture);

    expect(read.calls.mostRecent().args[0]?.maxRuns).toBe(1000);
    expect(element.querySelectorAll('[data-report-run-id]').length).toBe(3);
    expect(element.querySelector('[data-report-truncated]')).toBeNull();
  });

  it('asks to open a switch on its agent Rollout with a named button', async () => {
    await configure();
    const fixture = TestBed.createComponent(NhAssistantAdminWithoutApprovalReportComponent);
    const asked: NhAssistantWithoutApprovalSwitchTarget[] = [];
    fixture.componentInstance.openSwitch.subscribe(target => asked.push(target));
    await settle(fixture);

    const open = (fixture.nativeElement as HTMLElement).querySelector('[data-report-fallback-for] [data-report-open-switch]') as HTMLButtonElement;
    expect(open.tagName).toBe('BUTTON');
    expect(open.getAttribute('aria-label')).toBe('Open the switch of projects.schedule-follow-up for Project planner on the agent\'s Rollout');
    open.click();
    expect(asked).toEqual([{ agentId: 'planner', toolId: 'projects.schedule-follow-up' }]);
  });

  it('opens the switch on the agent Rollout from the administration page and reports the location', async () => {
    await configure();
    const fixture = TestBed.createComponent(NhAssistantAdminComponent);
    const reported: NhAssistantAdminLocation[] = [];
    fixture.componentInstance.locationChange.subscribe(location => reported.push(location));
    fixture.componentRef.setInput('initialTab', 'without-approval');
    await settle(fixture);
    const element = fixture.nativeElement as HTMLElement;
    const tab = (name: string) => element.querySelector(`.admin > .tabs [role="tab"][id$="-tab-${name}"]`) as HTMLElement;
    expect(tab('without-approval').getAttribute('aria-selected')).toBe('true');
    expect(text(tab('without-approval'))).toBe('Ran on its own');

    (element.querySelector('[data-report-switch-for="planner/projects.complete-task"] [data-report-open-switch]') as HTMLButtonElement).click();
    await settle(fixture);

    expect(tab('agents').getAttribute('aria-selected')).toBe('true');
    expect(document.activeElement).toBe(tab('agents'));
    expect(element.querySelector('[data-agent-page="planner"]')).not.toBeNull();
    expect(element.querySelector('[data-agent-panel]')?.getAttribute('data-agent-panel')).toBe('rollout');
    expect(element.querySelector('[data-without-approval-tool="projects.complete-task"]')).not.toBeNull();
    expect(reported.at(-1)).toEqual({ tab: 'agents', agentId: 'planner', agentTab: 'rollout' });
  });

  it('reads in Dutch', async () => {
    await configure({ language: 'nl' });
    const { element } = await render();

    expect(text(element.querySelector('h3'))).toBe('Zelf uitgevoerd');
    expect(text(element.querySelector('[data-report-fallbacks] h4'))).toBe('Teruggegaan naar schaduw');
    expect(text(element.querySelector('tr[data-report-kind="projects.complete-task"] [data-report-busiest-day]'))).toBe('4 van 5');
    expect(text(element.querySelector('[data-report-changes] h4'))).toBe('Wijzigingen van de schakelaars');
    expect(text(element.querySelector('[data-report-change-kind="fell-back"] [data-report-change-detail]'))).toContain('Van Live naar Schaduw');
  });

  it('is answered by the mock API as by the server: a fixed example within the filters, refused filters with their fields', async () => {
    await configure();
    const backend = TestBed.inject(NhAssistantMockBackend);
    const call = async (path: string) => {
      const response = await backend.fetch(`/api/assistant/${path}`, { method: 'GET' });
      return { status: response.status, body: JSON.parse(await response.text()) };
    };

    const all = (await call('admin/without-approval/report')).body as WithoutApprovalReport;
    expect([all.from, all.to]).toEqual([today(-29), today()]);
    expect(all.setting.maxRunsPerDay).toBe(20);
    expect(all.fallbacks.map(item => [item.toolId, item.version, item.liveVersion])).toEqual([['projects.schedule-follow-up', 4, 3]]);
    const narrowed = (await call(`admin/without-approval/report?toolId=projects.complete-task&from=${today()}&maxRuns=2`)).body as WithoutApprovalReport;
    expect(narrowed.days.map(day => [day.toolId, day.runs])).toEqual([['projects.complete-task', 3]]);
    expect([narrowed.runs.length, narrowed.runsTruncated, narrowed.fallbacks.length]).toEqual([2, true, 0]);
    // AO-30: the history narrows to the tool and the period as on the server.
    expect((all.changes ?? []).length).toBe(6);
    expect(narrowed.changes).toEqual([]);
    const week = (await call(`admin/without-approval/report?toolId=projects.complete-task&from=${today(-6)}`)).body as WithoutApprovalReport;
    expect((week.changes ?? []).map(item => [item.version, item.kind, item.fromMode, item.toMode])).toEqual([[2, 'went-live', 'shadow', 'live']]);

    const refused = await call(`admin/without-approval/report?from=${today(1)}&maxRuns=0&agentId=`);
    expect(refused.status).toBe(400);
    expect(refused.body.code).toBe('assistant-run-filter-invalid');
    expect(Object.keys(refused.body.errors).sort()).toEqual(['agentId', 'from', 'maxRuns']);

    backend.setCanAdminister(false);
    expect((await call('admin/without-approval/report')).status).toBe(403);
  });
});
