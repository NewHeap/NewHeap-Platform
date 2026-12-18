import {
  AdminAgent,
  NH_ASSISTANT_WITHOUT_APPROVAL_REPORT_MAX_RUNS,
  WithoutApprovalFallback,
  WithoutApprovalOutcome,
  WithoutApprovalReport,
  WithoutApprovalReportDay,
  WithoutApprovalReportRun,
  WithoutApprovalReportSwitch,
  WithoutApprovalSetting,
  WithoutApprovalSwitchChange,
  NH_ASSISTANT_WITHOUT_APPROVAL_REPORT_MAX_CHANGES
} from '@newheap/platform-ai-chat';
import { NhAssistantMockResult, mockFailure as failure } from './nh-assistant-mock-admin-shared';
import { NhAssistantMockWithoutApprovalReport } from './nh-assistant-mock.models';

const dayMs = 24 * 60 * 60 * 1000;
const maxDays = 366;
const defaultMaxRuns = 200;
const datePattern = /^\d{4}-\d{2}-\d{2}$/;

/** The example's tools: a routine completion the agent runs itself, and a follow-up the application executes. */
const completeTool = 'projects.complete-task';
const followUpTool = 'projects.schedule-follow-up';

/**
 * `GET admin/without-approval/report` of the mock API (AO-12, "Ran on its own"). The mock records no runs of
 * its own, so it answers the scenario's `withoutApproval.report`, or else a fixed example over the mock's first
 * agent: a routine completion that ran live on the last two days, one run failed and one still pending, and a
 * follow-up the application executes whose three failed runs two days ago returned its switch to shadow, with the
 * history of both switches (AO-30): each raised to shadow and put live, and the follow-up's fallback. The
 * application's setting is the scenario's. The period, `agentId`, `toolId` and `maxRuns` narrow it as on the
 * server, and a refused filter answers `400 assistant-run-filter-invalid` with the refused fields.
 */
export function mockWithoutApprovalReport(
  method: string,
  agents: AdminAgent[],
  setting: WithoutApprovalSetting,
  preset: NhAssistantMockWithoutApprovalReport | undefined,
  query: URLSearchParams,
  now: string
): NhAssistantMockResult {
  if (method !== 'GET') {
    return { status: 405 };
  }

  const today = now.slice(0, 10);
  const agentId = query.get('agentId');
  const toolId = query.get('toolId');
  const maxRunsText = query.get('maxRuns');
  const maxRuns = maxRunsText === null ? defaultMaxRuns : Number(maxRunsText);
  const fromText = query.get('from');
  const toText = query.get('to');
  const errors: Record<string, string[]> = {};
  if (agentId !== null && (agentId.trim().length === 0 || agentId.length > 128)) {
    errors['agentId'] = ['invalid'];
  }
  if (toolId !== null && (toolId.trim().length === 0 || toolId.length > 256)) {
    errors['toolId'] = ['invalid'];
  }
  if (!Number.isInteger(maxRuns) || maxRuns < 1 || maxRuns > NH_ASSISTANT_WITHOUT_APPROVAL_REPORT_MAX_RUNS) {
    errors['maxRuns'] = ['invalid'];
  }
  const to = toText ?? today;
  const from = fromText ?? addDays(to, -29);
  if (!isDate(from) || !isDate(to) || from > to || daysBetween(from, to) >= maxDays) {
    errors['from'] = ['invalid'];
  }
  if (Object.keys(errors).length > 0) {
    return failure('assistant-run-filter-invalid', errors);
  }

  const data = preset ?? example(agents, today);
  const inScope = (item: { agentId: string; toolId: string }) =>
    (agentId === null || item.agentId === agentId) && (toolId === null || item.toolId === toolId);
  const runs = (data.runs ?? [])
    .filter(run => inScope(run) && run.day >= from && run.day <= to)
    .sort((left, right) => right.ranAt.localeCompare(left.ranAt));
  const body: WithoutApprovalReport = {
    setting: { ...setting },
    from,
    to,
    days: (data.days ?? [])
      .filter(day => inScope(day) && day.day >= from && day.day <= to)
      .sort((left, right) => right.day.localeCompare(left.day) || left.agentId.localeCompare(right.agentId) || left.toolId.localeCompare(right.toolId)),
    runs: runs.slice(0, maxRuns),
    runsTruncated: runs.length > maxRuns,
    switches: (data.switches ?? []).filter(inScope),
    fallbacks: (data.fallbacks ?? [])
      .filter(fallback => inScope(fallback) && fallback.at.slice(0, 10) >= from && fallback.at.slice(0, 10) <= to)
      .sort((left, right) => right.at.localeCompare(left.at))
  };
  // AO-30: the history of the switches within the period, newest first, at most the server's bound.
  const changes = (data.changes ?? [])
    .filter(change => inScope(change) && change.changedAt.slice(0, 10) >= from && change.changedAt.slice(0, 10) <= to)
    .sort((left, right) => right.changedAt.localeCompare(left.changedAt) || right.version - left.version);
  body.changes = changes.slice(0, NH_ASSISTANT_WITHOUT_APPROVAL_REPORT_MAX_CHANGES);
  body.changesTruncated = changes.length > NH_ASSISTANT_WITHOUT_APPROVAL_REPORT_MAX_CHANGES;
  return { status: 200, body };
}

/** The fixed example over the first agent; nothing without agents. */
function example(agents: AdminAgent[], today: string): Required<NhAssistantMockWithoutApprovalReport> {
  const agent = agents[0];
  if (!agent) {
    return { days: [], runs: [], switches: [], fallbacks: [], changes: [] };
  }

  const yesterday = addDays(today, -1);
  const twoDaysAgo = addDays(today, -2);
  let next = 0;
  const run = (toolId: string, day: string, number: number, hour: number, outcome: WithoutApprovalOutcome, code: string | null, switchVersion: number): WithoutApprovalReportRun => {
    next++;
    const executed = toolId === followUpTool;
    const ranAt = `${day}T${String(hour).padStart(2, '0')}:00:00.000Z`;
    return {
      id: mockId(next, 1),
      agentId: agent.id,
      toolId,
      day,
      number,
      switchVersion,
      source: 'rule-script',
      executedByApplication: executed,
      ranAt,
      outcome,
      outcomeCode: code,
      closedAt: outcome === 'pending' ? null : `${day}T${String(hour).padStart(2, '0')}:01:00.000Z`,
      conversationId: mockId(next, 2),
      invocationId: mockId(next, 3),
      approvalId: executed ? mockId(next, 4) : null,
      runId: mockId(next, 5),
      ruleScriptHash: 'sha256:routine-round-v3',
      ruleScriptVersion: 3
    };
  };
  const runs = [
    run(completeTool, today, 1, 18, 'succeeded', null, 2),
    run(completeTool, today, 2, 19, 'succeeded', null, 2),
    run(completeTool, today, 3, 20, 'pending', null, 2),
    run(completeTool, yesterday, 1, 18, 'succeeded', null, 2),
    run(completeTool, yesterday, 2, 19, 'succeeded', null, 2),
    run(completeTool, yesterday, 3, 20, 'failed', 'task-locked', 2),
    run(completeTool, yesterday, 4, 21, 'succeeded', null, 2),
    run(followUpTool, twoDaysAgo, 1, 18, 'failed', 'project-on-hold', 3),
    run(followUpTool, twoDaysAgo, 2, 19, 'failed', 'project-on-hold', 3),
    run(followUpTool, twoDaysAgo, 3, 20, 'failed', 'project-on-hold', 3)
  ];
  const days = [today, yesterday, twoDaysAgo]
    .flatMap(day => [completeTool, followUpTool].map(toolId => dayOf(agent.id, toolId, day, runs)))
    .filter((day): day is WithoutApprovalReportDay => day !== null);
  const switches: WithoutApprovalReportSwitch[] = [
    { agentId: agent.id, toolId: completeTool, version: 2, setMode: 'live', changedBy: 'admin-1', changedAt: `${addDays(today, -6)}T09:00:00.000Z`, maxRunsPerDayInEffect: 5, reasonCode: null },
    { agentId: agent.id, toolId: followUpTool, version: 4, setMode: 'shadow', changedBy: 'assistant-system', changedAt: `${twoDaysAgo}T20:01:00.000Z`, maxRunsPerDayInEffect: null, reasonCode: 'repeated-failures' }
  ];
  const fallbacks: WithoutApprovalFallback[] = [
    { agentId: agent.id, toolId: followUpTool, version: 4, reasonCode: 'repeated-failures', at: `${twoDaysAgo}T20:01:00.000Z`, liveVersion: 3 }
  ];
  const change = (toolId: string, version: number, kind: WithoutApprovalSwitchChange['kind'], fromMode: WithoutApprovalSwitchChange['fromMode'], toMode: WithoutApprovalSwitchChange['toMode'], changedBy: string, changedAt: string, maxRunsPerDay: number | null, previousMaxRunsPerDay: number | null): WithoutApprovalSwitchChange => ({
    agentId: agent.id,
    toolId,
    version,
    kind,
    fromMode,
    toMode,
    changedBy,
    changedAt,
    reasonCode: kind === 'fell-back' ? 'repeated-failures' : null,
    reason: kind === 'fell-back' ? null : 'Routine work of the evening round.',
    maxRunsPerDay,
    previousMaxRunsPerDay
  });
  const changes: WithoutApprovalSwitchChange[] = [
    change(completeTool, 1, 'raised-to-shadow', 'off', 'shadow', 'admin-1', `${addDays(today, -13)}T09:00:00.000Z`, null, null),
    change(completeTool, 2, 'went-live', 'shadow', 'live', 'admin-1', `${addDays(today, -6)}T09:00:00.000Z`, 5, null),
    change(followUpTool, 1, 'raised-to-shadow', 'off', 'shadow', 'admin-1', `${addDays(today, -10)}T09:00:00.000Z`, null, null),
    change(followUpTool, 2, 'went-live', 'shadow', 'live', 'admin-1', `${addDays(today, -5)}T09:00:00.000Z`, null, null),
    change(followUpTool, 3, 'changed', 'live', 'live', 'admin-1', `${addDays(today, -3)}T09:00:00.000Z`, null, null),
    change(followUpTool, 4, 'fell-back', 'live', 'shadow', 'assistant-system', `${twoDaysAgo}T20:01:00.000Z`, null, null)
  ];
  return { days, runs, switches, fallbacks, changes };
}

/** The runs of one agent, tool and day added up by outcome; `null` without runs. */
function dayOf(agentId: string, toolId: string, day: string, runs: WithoutApprovalReportRun[]): WithoutApprovalReportDay | null {
  const ofDay = runs.filter(run => run.agentId === agentId && run.toolId === toolId && run.day === day);
  if (ofDay.length === 0) {
    return null;
  }

  const count = (outcome: WithoutApprovalOutcome) => ofDay.filter(run => run.outcome === outcome).length;
  return {
    agentId,
    toolId,
    day,
    runs: ofDay.length,
    succeeded: count('succeeded'),
    failed: count('failed'),
    stale: count('stale'),
    uncertain: count('uncertain'),
    refused: count('refused'),
    pending: count('pending')
  };
}

/** A stable id of the example: the run's number and the kind of id. */
function mockId(run: number, kind: number): string {
  return `00000000-0000-4000-8${kind}00-${String(run).padStart(12, '0')}`;
}

function isDate(value: string): boolean {
  return datePattern.test(value) && !Number.isNaN(Date.parse(`${value}T00:00:00Z`));
}

function addDays(day: string, days: number): string {
  return new Date(Date.parse(`${day}T00:00:00Z`) + days * dayMs).toISOString().slice(0, 10);
}

function daysBetween(from: string, to: string): number {
  return Math.round((Date.parse(`${to}T00:00:00Z`) - Date.parse(`${from}T00:00:00Z`)) / dayMs);
}
