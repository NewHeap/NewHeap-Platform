import {
  AdminAgent,
  NH_ASSISTANT_SCHEDULE_MAX_TRIGGERS,
  ScheduleReport,
  ScheduleTrigger,
  ScheduleTriggerRun
} from '@newheap/platform-ai-chat';
import { NhAssistantMockResult, mockFailure as failure } from './nh-assistant-mock-admin-shared';
import { NhAssistantMockSchedule } from './nh-assistant-mock.models';

const hourMs = 60 * 60 * 1000;
const dayMs = 24 * hourMs;
const defaultMaxTriggers = 200;
const sourceRanks: Record<string, number> = { schedule: 0, event: 1, webhook: 2 };

/**
 * `GET admin/schedule` of the mock API (AO-12, "Schedule"). The mock runs no schedules of its own, so it answers
 * the scenario's `admin.schedule`, or else a fixed example over the mock's first two agents: a daily count for the
 * whole application, a weekly review whose last run failed, a schedule defined as data with a candidate in shadow
 * next to it, an event trigger in code and one defined as data in shadow, a webhook, and a deadline check of the
 * second agent, which is paused. Next ticks count from the mock's clock in UTC. `agentId`, `source`, `mode` and
 * `maxTriggers` narrow it as on the server, and a refused filter answers `400 assistant-run-filter-invalid` with the
 * refused fields.
 */
export function mockSchedule(
  method: string,
  agents: AdminAgent[],
  preset: NhAssistantMockSchedule | undefined,
  query: URLSearchParams,
  now: string,
  publicBaseUrl?: string
): NhAssistantMockResult {
  if (method !== 'GET') {
    return { status: 405 };
  }

  const agentId = query.get('agentId');
  const source = query.get('source');
  const mode = query.get('mode');
  const maxTriggersText = query.get('maxTriggers');
  const maxTriggers = maxTriggersText === null ? defaultMaxTriggers : Number(maxTriggersText);
  const errors: Record<string, string[]> = {};
  if (agentId !== null && (agentId.trim().length === 0 || agentId.length > 128)) {
    errors['agentId'] = ['invalid'];
  }
  if (source !== null && (source.trim().length === 0 || source.length > 32)) {
    errors['source'] = ['invalid'];
  }
  if (mode !== null && mode !== 'live' && mode !== 'shadow') {
    errors['mode'] = ['invalid'];
  }
  if (!Number.isInteger(maxTriggers) || maxTriggers < 1 || maxTriggers > NH_ASSISTANT_SCHEDULE_MAX_TRIGGERS) {
    errors['maxTriggers'] = ['invalid'];
  }
  if (Object.keys(errors).length > 0) {
    return failure('assistant-run-filter-invalid', errors);
  }

  const data = preset ?? example(agents, now, publicBaseUrl?.trim().replace(/\/+$/, '') || null);
  const matching = (data.triggers ?? [])
    .filter(trigger => (agentId === null || trigger.agentId === agentId)
      && (source === null || trigger.source === source)
      && (mode === null || trigger.shadow === (mode === 'shadow')))
    .sort(compare);
  const body: ScheduleReport = {
    now,
    runsSchedules: data.runsSchedules ?? true,
    agentWork: data.agentWork ?? true,
    total: matching.length,
    triggers: matching.slice(0, maxTriggers),
    outOfEffect: data.outOfEffect ?? 0
  };
  return { status: 200, body };
}

/** The server's order: schedules first by their next tick, then by source, agent, id and the candidate last. */
function compare(left: ScheduleTrigger, right: ScheduleTrigger): number {
  const schedule = (trigger: ScheduleTrigger) => (trigger.source === 'schedule' ? 0 : 1);
  const tick = (trigger: ScheduleTrigger) => (trigger.nextTick ? Date.parse(trigger.nextTick) : Number.MAX_SAFE_INTEGER);
  const rank = (trigger: ScheduleTrigger) => sourceRanks[trigger.source] ?? 3;
  return schedule(left) - schedule(right)
    || tick(left) - tick(right)
    || rank(left) - rank(right)
    || ordinal(left.source, right.source)
    || ordinal(left.agentId, right.agentId)
    || ordinal(left.triggerId, right.triggerId)
    || Number(left.candidate) - Number(right.candidate);
}

function ordinal(left: string, right: string): number {
  return left < right ? -1 : left > right ? 1 : 0;
}

/** The fixed example over the first two agents; nothing without agents. */
function example(agents: AdminAgent[], now: string, publicBaseUrl: string | null): NhAssistantMockSchedule {
  const first = agents[0];
  if (!first) {
    return { triggers: [] };
  }

  const at = Date.parse(now);
  const trigger = (fields: Partial<ScheduleTrigger> & Pick<ScheduleTrigger, 'triggerId' | 'source'>): ScheduleTrigger => ({
    agentId: first.id,
    origin: 'code',
    skillId: null,
    shadow: false,
    shadowReason: null,
    candidate: false,
    version: null,
    blockedBy: null,
    subjectType: null,
    event: null,
    cron: null,
    timeZone: null,
    subjectSet: null,
    nextTick: null,
    webhookPath: null,
    lastRun: null,
    ...fields
  });
  const triggers: ScheduleTrigger[] = [
    trigger({
      triggerId: 'daily-count',
      source: 'schedule',
      subjectType: 'nh-system',
      cron: '0 7 * * *',
      timeZone: 'UTC',
      nextTick: nextDaily(at, 7),
      lastRun: run(1, 'completed', null, iso(Date.parse(nextDaily(at, 7)) - dayMs), 'nh-system', 'global', 'The whole application')
    }),
    trigger({
      triggerId: 'weekly-review',
      source: 'schedule',
      cron: '0 6 * * 1',
      timeZone: 'UTC',
      nextTick: nextWeekly(at, 1, 6),
      lastRun: run(2, 'failed', 'assistant-model-unavailable', iso(Date.parse(nextWeekly(at, 1, 6)) - 7 * dayMs), 'project', 'p-1', 'Office move')
    }),
    trigger({
      triggerId: 'monthly-review',
      source: 'schedule',
      origin: 'data',
      version: 1,
      subjectType: null,
      cron: '0 5 1 * *',
      timeZone: 'UTC',
      subjectSet: 'active-projects',
      nextTick: nextMonthly(at, 5)
    }),
    trigger({
      triggerId: 'monthly-review',
      source: 'schedule',
      origin: 'data',
      version: 2,
      candidate: true,
      shadow: true,
      shadowReason: 'candidate',
      cron: '0 4 1 * *',
      timeZone: 'UTC',
      subjectSet: 'active-projects',
      nextTick: nextMonthly(at, 4)
    }),
    trigger({
      triggerId: 'task-completed',
      source: 'event',
      event: 'project.task-completed',
      subjectType: 'project',
      lastRun: { ...run(3, 'completed', null, iso(at - 2 * hourMs), 'project', 'p-1', 'Office move'), proposalCount: 1 }
    }),
    trigger({
      triggerId: 'status-changed',
      source: 'event',
      origin: 'data',
      version: 1,
      shadow: true,
      shadowReason: 'trigger',
      event: 'project.status-changed',
      subjectType: 'project'
    }),
    trigger({
      triggerId: 'review-board',
      source: 'webhook',
      subjectType: 'project',
      webhookPath: 'triggers/review-board',
      // AO-25: the full address when the server has a public address.
      webhookAddress: publicBaseUrl === null ? null : `${publicBaseUrl}/triggers/review-board`,
      lastRun: run(4, 'running', null, iso(at - 5 * 60 * 1000), 'project', 'p-2', 'New office')
    })
  ];
  const second = agents[1];
  if (second) {
    triggers.push({
      ...trigger({
        triggerId: 'deadline-check',
        source: 'schedule',
        subjectType: 'project',
        cron: '30 6 * * *',
        timeZone: 'UTC',
        nextTick: nextDaily(at, 6, 30),
        blockedBy: 'agent-paused'
      }),
      agentId: second.id
    });
  }

  return { triggers };
}

function run(
  index: number,
  status: string,
  failureCode: string | null,
  createdAt: string,
  subjectType: string,
  subjectId: string,
  subjectDisplayName: string
): ScheduleTriggerRun {
  return {
    runId: `00000000-0000-4000-8600-${String(index).padStart(12, '0')}`,
    conversationId: `00000000-0000-4000-8700-${String(index).padStart(12, '0')}`,
    status,
    failureCode,
    shadow: false,
    createdAt,
    endedAt: status === 'running' ? null : iso(Date.parse(createdAt) + 60 * 1000),
    subjectType,
    subjectId,
    subjectDisplayName,
    proposalCount: 0,
    triggerVersion: null
  };
}

/** The next time of day in UTC after `at`. */
function nextDaily(at: number, hour: number, minute = 0): string {
  const day = new Date(at);
  let next = Date.UTC(day.getUTCFullYear(), day.getUTCMonth(), day.getUTCDate(), hour, minute);
  if (next <= at) {
    next += dayMs;
  }
  return iso(next);
}

/** The next weekday (0 is Sunday) at a time of day in UTC after `at`. */
function nextWeekly(at: number, weekday: number, hour: number): string {
  let next = Date.parse(nextDaily(at, hour));
  while (new Date(next).getUTCDay() !== weekday) {
    next += dayMs;
  }
  return iso(next);
}

/** The first day of the next month that has not passed, at a time of day in UTC after `at`. */
function nextMonthly(at: number, hour: number): string {
  const day = new Date(at);
  let next = Date.UTC(day.getUTCFullYear(), day.getUTCMonth(), 1, hour);
  if (next <= at) {
    next = Date.UTC(day.getUTCFullYear(), day.getUTCMonth() + 1, 1, hour);
  }
  return iso(next);
}

function iso(time: number): string {
  return new Date(time).toISOString();
}
