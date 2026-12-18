import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateService, provideTranslateService } from '@ngx-translate/core';
import {
  NhAssistantMockBackend,
  NhAssistantMockSchedule,
  NhAssistantMockScenario,
  provideNhAssistantMockApi
} from '@newheap/platform-ai-chat/testing';
import { firstValueFrom } from 'rxjs';
import {
  NhAssistantAdminComponent,
  NhAssistantAdminLocation,
  NhAssistantAdminScheduleComponent,
  NhAssistantScheduleTriggerTarget
} from '../../../admin/src/public-api';
import { ScheduleReport, ScheduleTrigger } from '../models/assistant-admin.models';
import { provideNhAssistant } from '../provide-nh-assistant';
import { NhAssistantAdminApiService } from '../services/nh-assistant-admin-api.service';
import { NhAssistantPanelService } from '../services/nh-assistant-panel.service';
import { settleAdmin as settle } from './nh-assistant-admin-navigation';

/**
 * AO-12, the view "Schedule" across agents: every trigger in effect with its next tick, live or shadow with a
 * candidate marked, what keeps it from firing and its last run, which opens as the runs view opens a run.
 * Schedules by their next tick, events grouped by their event, webhooks with their address, and any other source
 * by its name. Filters on agent, source and live or shadow; a trigger opens in its agent's run configuration. The
 * mock API answers a fixed example, or the scenario's schedule.
 */

const runId = '00000000-0000-4000-8500-000000000888';

function scenario(options: { canAdminister?: boolean; schedule?: NhAssistantMockSchedule; publicBaseUrl?: string } = {}): NhAssistantMockScenario {
  return {
    agents: [],
    turns: [],
    subjectTypes: [{ id: 'project', names: { en: 'Project', nl: 'Project' }, subjects: [{ id: 'p-1', displayName: 'Office move' }] }],
    runs: [{ id: runId, agentId: 'planner', subjectType: 'project', subjectId: 'p-1', result: 'Counted 4 open projects.' }],
    admin: {
      canAdminister: options.canAdminister ?? true,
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
      schedule: options.schedule,
      ...(options.publicBaseUrl ? { publicBaseUrl: options.publicBaseUrl } : {})
    }
  };
}

async function configure(options: { canAdminister?: boolean; schedule?: NhAssistantMockSchedule; language?: string; publicBaseUrl?: string } = {}): Promise<void> {
  TestBed.configureTestingModule({
    providers: [
      provideTranslateService({ fallbackLang: 'en' }),
      provideNhAssistant({ apiBaseUrl: '/api/assistant', getAccessToken: () => 'token' }),
      provideNhAssistantMockApi(scenario(options))
    ]
  });
  await firstValueFrom(TestBed.inject(TranslateService).use(options.language ?? 'en'));
}

async function render(): Promise<{ fixture: ComponentFixture<NhAssistantAdminScheduleComponent>; element: HTMLElement }> {
  const fixture = TestBed.createComponent(NhAssistantAdminScheduleComponent);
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

/** A trigger of the scenario's own schedule, in code and live unless it says otherwise. */
function trigger(fields: Partial<ScheduleTrigger> & Pick<ScheduleTrigger, 'triggerId' | 'source'>): ScheduleTrigger {
  return {
    agentId: 'planner', origin: 'code', skillId: null, shadow: false, shadowReason: null, candidate: false, version: null,
    blockedBy: null, subjectType: null, event: null, cron: null, timeZone: null, subjectSet: null, nextTick: null,
    webhookPath: null, lastRun: null, ...fields
  };
}

/** A schedule whose last run can be opened. */
function countWithRun(): ScheduleTrigger {
  return trigger({
    triggerId: 'daily-count', source: 'schedule', subjectType: 'nh-system', cron: '0 7 * * *', timeZone: 'UTC',
    nextTick: '2030-01-02T07:00:00.000Z',
    lastRun: {
      runId, conversationId: 'conversation-1', status: 'completed', failureCode: null, shadow: false,
      createdAt: '2030-01-01T07:00:00.000Z', endedAt: '2030-01-01T07:01:00.000Z', subjectType: 'project', subjectId: 'p-1',
      subjectDisplayName: 'Office move', proposalCount: 0, triggerVersion: null
    }
  });
}

describe('The view "Schedule" in the administration', () => {
  it('says it is loading until the schedule is read', async () => {
    await configure();
    const fixture = TestBed.createComponent(NhAssistantAdminScheduleComponent);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    expect(text(element.querySelector('.state[role="status"]'))).toBe('Loading');
    expect(element.querySelector('[data-schedule]')?.getAttribute('aria-busy')).toBe('true');

    await settle(fixture);
    expect(element.querySelector('.state[role="status"]')).toBeNull();
    expect(element.querySelector('[data-schedule]')?.getAttribute('aria-busy')).toBe('false');
  });

  it('shows the schedules by their next tick, events by their event and webhooks, with mode, state and last run', async () => {
    await configure();
    const { element } = await render();

    // Schedules first, by their next tick; the candidate of a data schedule sits among them, marked.
    const schedules = Array.from(element.querySelectorAll('[data-schedule-schedules] [data-schedule-trigger]')) as HTMLElement[];
    expect(schedules.map(item => item.getAttribute('data-schedule-trigger'))).toEqual(
      jasmine.arrayContaining(['daily-count', 'weekly-review', 'monthly-review', 'deadline-check']));
    const ticks = schedules.map(item => Date.parse(item.querySelector('time[data-schedule-next-tick]')!.getAttribute('datetime')!));
    expect(ticks).toEqual([...ticks].sort((left, right) => left - right));
    const daily = element.querySelector('[data-schedule-trigger="daily-count"]') as HTMLElement;
    expect(text(daily.querySelector('[data-schedule-cron]'))).toBe('Cron 0 7 * * * (UTC)');
    expect(text(daily.querySelector('[data-schedule-subjects]'))).toBe('The whole application');
    expect(text(daily.querySelector('[data-schedule-origin]'))).toBe('In code');
    expect(daily.getAttribute('data-schedule-mode')).toBe('live');
    const candidate = element.querySelector('[data-schedule-trigger="monthly-review"][data-schedule-candidate="true"]') as HTMLElement;
    expect(candidate.getAttribute('data-schedule-mode')).toBe('shadow');
    expect(text(candidate.querySelector('[data-schedule-candidate-badge]'))).toBe('Candidate version 2');
    expect(text(candidate.querySelector('[data-schedule-shadow-reason]'))).toContain('A candidate version always works in shadow');
    expect(text(candidate.querySelector('[data-schedule-subjects]'))).toBe('Subjects: active-projects');
    const weekly = element.querySelector('[data-schedule-trigger="weekly-review"]') as HTMLElement;
    expect(weekly.querySelector('[data-schedule-run-status="failed"]')).not.toBeNull();
    expect(weekly.querySelector('[data-schedule-failure]')).not.toBeNull();
    expect(text(weekly.querySelector('[data-schedule-subjects]'))).toBe('Subjects chosen in code');

    // The second agent is paused: its trigger is marked, with what that means.
    const paused = element.querySelector('[data-schedule-trigger="deadline-check"]') as HTMLElement;
    expect(paused.getAttribute('data-schedule-agent-id')).toBe('reviewer');
    expect(text(paused.querySelector('[data-schedule-blocked]'))).toBe('Agent paused');
    expect(text(paused.querySelector('[data-schedule-blocked-hint]'))).toBe('The agent is paused: events wait and ticks are skipped.');
    expect(text(paused)).toContain('Project reviewer');

    // Events grouped by their event, a data trigger in shadow; the webhook with its address.
    const events = Array.from(element.querySelectorAll('[data-schedule-events] [data-schedule-event]')) as HTMLElement[];
    expect(events.map(group => group.getAttribute('data-schedule-event'))).toEqual(['project.status-changed', 'project.task-completed']);
    const statusChanged = element.querySelector('[data-schedule-trigger="status-changed"]') as HTMLElement;
    expect(text(statusChanged.querySelector('[data-schedule-shadow-reason]'))).toBe('The trigger is in shadow.');
    expect(text(statusChanged.querySelector('[data-schedule-origin]'))).toBe('Defined as data, version 1');
    expect(text(statusChanged.querySelector('[data-schedule-last-run]'))).toBe('Not run yet');
    expect(text(element.querySelector('[data-schedule-webhooks] [data-schedule-webhook-path]'))).toBe('triggers/review-board');
    expect(element.querySelector('[data-schedule-truncated]')).toBeNull();
  });

  it('shows a webhook\'s full address when the server has a public address (AO-25)', async () => {
    await configure({ publicBaseUrl: 'https://api.example.com/api/assistant/' });
    const { element } = await render();

    expect(text(element.querySelector('[data-schedule-webhooks] [data-schedule-webhook-path]'))).toBe('https://api.example.com/api/assistant/triggers/review-board');
  });

  it('shows a source it does not know by its name, in a section and a filter of its own', async () => {
    await configure({ schedule: { triggers: [trigger({ triggerId: 'inbox-message', source: 'mail', origin: 'data', version: 1 })] } });
    const { element } = await render();

    const section = element.querySelector('[data-schedule-other-source="mail"]') as HTMLElement;
    expect(text(section.querySelector('h4'))).toBe('Source mail');
    expect(text(section.querySelector('[data-schedule-trigger="inbox-message"] .card-header strong'))).toBe('mail');
    const source = element.querySelector('[data-schedule-source]') as HTMLSelectElement;
    expect(Array.from(source.options).map(option => option.text.trim())).toEqual(['Every source', 'Schedule', 'Event', 'Webhook', 'mail']);
  });

  it('says what the host tells about its schedules, its agent work and triggers out of effect', async () => {
    await configure({ schedule: { triggers: [countWithRun()], runsSchedules: false, agentWork: false, outOfEffect: 2 } });
    const { element } = await render();

    expect(text(element.querySelector('[data-schedule-agent-work-off]'))).toContain('Agent work is off on this host');
    expect(text(element.querySelector('[data-schedule-not-run-here]'))).toContain('This host does not run the schedules');
    expect(text(element.querySelector('[data-schedule-out-of-effect]'))).toContain('2 trigger(s) defined as data no longer fit the code');
  });

  it('says nothing starts an agent when no trigger matches', async () => {
    await configure({ schedule: {} });
    const { element } = await render();

    expect(text(element.querySelector('[data-schedule-empty]'))).toBe('No trigger starts an agent: no agent has a trigger in effect that matches these filters.');
    expect(element.querySelector('[data-schedule-schedules]')).toBeNull();
  });

  it('says why the schedule could not be read and reads it again', async () => {
    await configure({ canAdminister: false });
    const { fixture, element } = await render();
    const admin = TestBed.inject(NhAssistantAdminApiService);
    const read = spyOn(admin, 'getSchedule').and.callThrough();

    const failure = element.querySelector('[data-schedule-error]') as HTMLElement;
    expect(failure.getAttribute('role')).toBe('alert');
    expect(text(failure.querySelector('p'))).not.toBe('');

    TestBed.inject(NhAssistantMockBackend).setCanAdminister(true);
    (failure.querySelector('[data-schedule-retry]') as HTMLButtonElement).click();
    await settle(fixture);

    expect(read).toHaveBeenCalledTimes(1);
    expect(element.querySelector('[data-schedule-error]')).toBeNull();
    expect(element.querySelector('[data-schedule-schedules]')).not.toBeNull();
  });

  it('narrows to an agent, a source and live or shadow', async () => {
    await configure();
    const admin = TestBed.inject(NhAssistantAdminApiService);
    const read = spyOn(admin, 'getSchedule').and.callThrough();
    const { fixture, element } = await render();
    expect(read.calls.mostRecent().args[0]).toEqual({ agentId: undefined, source: undefined, mode: undefined, maxTriggers: 200 });

    const agent = element.querySelector('[data-schedule-agent]') as HTMLSelectElement;
    expect(Array.from(agent.options).map(option => option.text.trim())).toEqual(['Every agent', 'Project planner', 'Project reviewer']);
    await choose(fixture, agent, 'reviewer');
    expect(read.calls.mostRecent().args[0]).toEqual(jasmine.objectContaining({ agentId: 'reviewer' }));
    expect(Array.from(element.querySelectorAll('[data-schedule-trigger]')).map(item => item.getAttribute('data-schedule-trigger'))).toEqual(['deadline-check']);

    await choose(fixture, agent, '');
    await choose(fixture, element.querySelector('[data-schedule-source]') as HTMLSelectElement, 'event');
    expect(element.querySelector('[data-schedule-schedules]')).toBeNull();
    expect(element.querySelectorAll('[data-schedule-events] [data-schedule-trigger]').length).toBe(2);

    await choose(fixture, element.querySelector('[data-schedule-mode]') as HTMLSelectElement, 'shadow');
    expect(read.calls.mostRecent().args[0]).toEqual(jasmine.objectContaining({ source: 'event', mode: 'shadow' }));
    expect(Array.from(element.querySelectorAll('[data-schedule-trigger]')).map(item => item.getAttribute('data-schedule-trigger'))).toEqual(['status-changed']);
  });

  it('shows a refused filter at its field', async () => {
    await configure();
    const admin = TestBed.inject(NhAssistantAdminApiService);
    const { fixture, element } = await render();
    // An agent id longer than the server takes, as a host's link could name.
    const read = admin.getSchedule.bind(admin);
    spyOn(admin, 'getSchedule').and.callFake(filter => read({ ...filter, agentId: 'a'.repeat(129) }));

    await choose(fixture, element.querySelector('[data-schedule-mode]') as HTMLSelectElement, 'live');

    const agent = element.querySelector('[data-schedule-agent]') as HTMLSelectElement;
    expect(agent.getAttribute('aria-invalid')).toBe('true');
    expect(text(element.querySelector(`#${agent.getAttribute('aria-describedby')}`))).toBe('This filter is not valid.');
    expect(element.querySelector('[data-schedule-error]')).not.toBeNull();
  });

  it('opens the last run as the runs view does and the conversation in the panel, by keyboard', async () => {
    await configure({ schedule: { triggers: [countWithRun()] } });
    const panel = TestBed.inject(NhAssistantPanelService);
    const opened = spyOn(panel, 'open');
    const { fixture, element } = await render();

    const show = element.querySelector(`[data-schedule-open-run="${runId}"]`) as HTMLButtonElement;
    expect(show.tagName).toBe('BUTTON');
    show.focus();
    show.click();
    await settle(fixture);

    // The run's whole result replaces the view, and the focus moves to the way back.
    expect(text(element.querySelector('[data-schedule-run]'))).toContain('Counted 4 open projects.');
    expect(document.activeElement).toBe(element.querySelector('[data-schedule-back]'));
    (element.querySelector('[data-schedule-back]') as HTMLButtonElement).click();
    await settle(fixture);
    expect(document.activeElement).toBe(element.querySelector(`[data-schedule-open-run="${runId}"]`));

    (element.querySelector('[data-schedule-open-conversation="conversation-1"]') as HTMLButtonElement).click();
    expect(opened).toHaveBeenCalledWith('conversation-1');
  });

  it('lists more triggers when more match than it shows', async () => {
    const triggers = Array.from({ length: 3 }, (_, index) => trigger({ triggerId: `event-${index}`, source: 'event', event: 'project.changed' }));
    await configure({ schedule: { triggers } });
    const admin = TestBed.inject(NhAssistantAdminApiService);
    const original = admin.getSchedule.bind(admin);
    // The view lists 200 triggers first; here the first page holds two of the three.
    const read = spyOn(admin, 'getSchedule').and.callFake(filter => original({ ...filter, maxTriggers: filter?.maxTriggers === 200 ? 2 : filter?.maxTriggers }));
    const { fixture, element } = await render();

    expect(element.querySelectorAll('[data-schedule-trigger]').length).toBe(2);
    expect(text(element.querySelector('[data-schedule-truncated] p'))).toBe('The view lists 2 of 3 triggers.');
    (element.querySelector('[data-schedule-more]') as HTMLButtonElement).click();
    await settle(fixture);

    expect(read.calls.mostRecent().args[0]?.maxTriggers).toBe(1000);
    expect(element.querySelectorAll('[data-schedule-trigger]').length).toBe(3);
    expect(element.querySelector('[data-schedule-truncated]')).toBeNull();
  });

  it('asks to open a trigger in its agent run configuration with a named button', async () => {
    await configure();
    const fixture = TestBed.createComponent(NhAssistantAdminScheduleComponent);
    const asked: NhAssistantScheduleTriggerTarget[] = [];
    fixture.componentInstance.openTrigger.subscribe(target => asked.push(target));
    await settle(fixture);

    const open = (fixture.nativeElement as HTMLElement).querySelector('[data-schedule-trigger="deadline-check"] [data-schedule-open-trigger]') as HTMLButtonElement;
    expect(open.tagName).toBe('BUTTON');
    expect(open.getAttribute('aria-label')).toBe('Open deadline-check of Project reviewer in the agent\'s run configuration');
    open.click();
    expect(asked).toEqual([{ agentId: 'reviewer', triggerId: 'deadline-check' }]);
  });

  it('opens the trigger on the agent Build from the administration page and reports the location', async () => {
    await configure();
    const fixture = TestBed.createComponent(NhAssistantAdminComponent);
    const reported: NhAssistantAdminLocation[] = [];
    fixture.componentInstance.locationChange.subscribe(location => reported.push(location));
    fixture.componentRef.setInput('initialTab', 'schedule');
    await settle(fixture);
    const element = fixture.nativeElement as HTMLElement;
    const tab = (name: string) => element.querySelector(`.admin > .tabs [role="tab"][id$="-tab-${name}"]`) as HTMLElement;
    expect(tab('schedule').getAttribute('aria-selected')).toBe('true');
    expect(text(tab('schedule'))).toBe('Schedule');

    (element.querySelector('[data-schedule-trigger="daily-count"] [data-schedule-open-trigger]') as HTMLButtonElement).click();
    await settle(fixture);

    expect(tab('agents').getAttribute('aria-selected')).toBe('true');
    expect(document.activeElement).toBe(tab('agents'));
    expect(element.querySelector('[data-agent-page="planner"]')).not.toBeNull();
    expect(element.querySelector('[data-agent-panel]')?.getAttribute('data-agent-panel')).toBe('build');
    expect(reported.at(-1)).toEqual({ tab: 'agents', agentId: 'planner', agentTab: 'build' });
  });

  it('reads in Dutch', async () => {
    await configure({ language: 'nl' });
    const { element } = await render();

    expect(text(element.querySelector('h3'))).toBe('Planning');
    expect(text(element.querySelector('[data-schedule-events] h4'))).toBe('Gebeurtenissen');
    expect(text(element.querySelector('[data-schedule-trigger="deadline-check"] [data-schedule-blocked]'))).toBe('Agent gepauzeerd');
  });

  it('is answered by the mock API as by the server: the example in order within the filters, refused filters with their fields', async () => {
    await configure();
    const backend = TestBed.inject(NhAssistantMockBackend);
    const call = async (path: string) => {
      const response = await backend.fetch(`/api/assistant/${path}`, { method: 'GET' });
      return { status: response.status, body: JSON.parse(await response.text()) };
    };

    const all = (await call('admin/schedule')).body as ScheduleReport;
    expect([all.total, all.triggers.length, all.runsSchedules, all.agentWork]).toEqual([8, 8, true, true]);
    // Five schedules by their next tick, then the events by agent and id, then the webhook.
    expect(all.triggers.slice(0, 5).every(item => item.source === 'schedule')).toBeTrue();
    const ticks = all.triggers.slice(0, 5).map(item => Date.parse(item.nextTick!));
    expect(ticks).toEqual([...ticks].sort((left, right) => left - right));
    expect(all.triggers.slice(5).map(item => item.triggerId)).toEqual(['status-changed', 'task-completed', 'review-board']);
    const bounded = (await call('admin/schedule?source=schedule&maxTriggers=2')).body as ScheduleReport;
    expect([bounded.total, bounded.triggers.length]).toEqual([5, 2]);
    expect((await call('admin/schedule?mode=shadow')).body.triggers.map((item: ScheduleTrigger) => item.triggerId)).toEqual(['monthly-review', 'status-changed']);
    expect((await call('admin/schedule?source=carrier-pigeon')).body.total).toBe(0);

    const refused = await call(`admin/schedule?agentId=&source=${'s'.repeat(33)}&mode=paused&maxTriggers=0`);
    expect(refused.status).toBe(400);
    expect(refused.body.code).toBe('assistant-run-filter-invalid');
    expect(Object.keys(refused.body.errors).sort()).toEqual(['agentId', 'maxTriggers', 'mode', 'source']);

    backend.setCanAdminister(false);
    expect((await call('admin/schedule')).status).toBe(403);
  });
});
