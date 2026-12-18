import {
  AdminAgent,
  AgentWithoutApproval,
  NH_ASSISTANT_WITHOUT_APPROVAL_MAX_RUNS_PER_DAY,
  ToolCatalogEntry,
  WithoutApprovalMode,
  WithoutApprovalSetting,
  WithoutApprovalSwitch,
  WithoutApprovalVersion
} from '@newheap/platform-ai-chat';
import { NhAssistantMockResult, mockFailure as failure } from './nh-assistant-mock-admin-shared';
import { NhAssistantMockWithoutApprovalSetup, NhAssistantMockWithoutApprovalSwitch } from './nh-assistant-mock.models';
import { mockWithoutApprovalReport } from './nh-assistant-mock-without-approval-report';

const modes: readonly WithoutApprovalMode[] = ['off', 'shadow', 'live'];
const maxReason = 500;

/** What a stored version of the mock also keeps beyond the server's version. */
interface MockVersion extends WithoutApprovalVersion {
  runsToday?: number;
  scriptChanged?: boolean;
  executedByApplication?: boolean;
  applies?: boolean;
}

/** What the switches of the mock read about agents and tools. */
export interface NhAssistantMockWithoutApprovalHost {
  find(agentId: string): AdminAgent | undefined;
  tools(): ToolCatalogEntry[];
  /** The refusal of changes of an agent's rights by a caller who may not make them; `null` when they may go ahead. */
  rightsRefusal(changes: readonly string[]): NhAssistantMockResult | null;
}

/**
 * The switches of the mock API that let an agent run a tool without approval (FB82):
 * `GET admin/agents/{id}/without-approval`, `PUT admin/agents/{id}/tools/{toolId}/without-approval` and
 * its versions. A tool of the catalog with `allowWithoutApproval` within the agent's selectors can be
 * switched for an agent that runs on its own; live only from shadow, with the expected version, as the
 * server does. The scenario's setting caps every switch (AO-1): under `shadow-only` a live switch reads as
 * shadow and none goes live, under `off` every switch reads as off; refusals answer
 * `assistant-without-approval-setting` with the layer that lowered the setting (`errors.loweredBy`, AO-24): the scenario's
 * `setting.loweredBy`, else `configuration`. The administrator's daily maximum (AO-5) is kept, lower than the
 * application's. The mock has no tool contracts, so a switch never reads as changed; a preset switch can read
 * as changed by a new rule script (`scriptChanged`) or as fallen back (`reasonCode`). A tool the scenario names in
 * `notApproverOf` is one the current user may not approve themselves (AO-19): keeping its switch above off or raising
 * it answers `403 assistant-without-approval-not-approver`, while switching off and lowering stay open.
 */
export class NhAssistantMockWithoutApproval {
  private readonly versions = new Map<string, MockVersion[]>();
  private readonly setting: WithoutApprovalSetting;

  constructor(
    private readonly host: NhAssistantMockWithoutApprovalHost,
    private readonly now: () => string,
    private readonly scenario?: NhAssistantMockWithoutApprovalSetup) {
    this.setting = {
      mode: scenario?.setting?.mode ?? 'allowed',
      maxRunsPerDay: scenario?.setting?.maxRunsPerDay ?? null,
      fallbackAfterFailures: scenario?.setting?.fallbackAfterFailures ?? null,
      fallbackPeriodHours: scenario?.setting?.fallbackPeriodHours ?? 168
    };
    // AO-24: the layer that lowered the setting; an installation's configuration unless the scenario names another.
    this.setting.loweredBy = this.setting.mode === 'allowed' ? null : scenario?.setting?.loweredBy ?? 'configuration';
    for (const preset of scenario?.switches ?? []) {
      this.versions.set(key(preset.agentId, preset.toolId), [versionOf(preset, now())]);
    }
  }

  /** Routes `admin/agents/{id}/...`; `null` for a route that is not one of the switches. */
  handle(method: string, agentId: string, rest: string[], body: unknown): NhAssistantMockResult | null {
    if (rest.length === 1 && rest[0] === 'without-approval') {
      return method === 'GET' ? this.list(agentId) : failure('assistant-not-found');
    }
    if (rest.length === 3 && rest[0] === 'tools' && rest[2] === 'without-approval') {
      return method === 'PUT' ? this.set(agentId, rest[1], body) : failure('assistant-not-found');
    }
    if (rest.length === 4 && rest[0] === 'tools' && rest[2] === 'without-approval' && rest[3] === 'versions') {
      return method === 'GET'
        ? { status: 200, body: [...(this.versions.get(key(agentId, rest[1])) ?? [])].reverse().map(publicVersion) }
        : failure('assistant-not-found');
    }
    return null;
  }

  /**
   * `GET admin/without-approval/report` (AO-12): the scenario's report or the fixed example over the first of
   * `agents`, under the scenario's setting, narrowed to the request's filters.
   */
  report(method: string, agents: AdminAgent[], query: URLSearchParams): NhAssistantMockResult {
    return mockWithoutApprovalReport(method, agents, this.setting, this.scenario?.report, query, this.now());
  }

  private list(agentId: string): NhAssistantMockResult {
    const agent = this.host.find(agentId);
    if (!agent) {
      return failure('assistant-agent-not-found');
    }

    const body: AgentWithoutApproval = {
      agentId,
      applies: doesOwnWork(agent),
      tools: this.allowedTools(agent).map(tool => this.switchOf(agentId, tool)),
      setting: { ...this.setting },
      ruleScripts: this.scenario?.rules?.[agentId]?.ruleScripts === true,
      rules: this.scenario?.rules?.[agentId]?.rules === true
    };
    return { status: 200, body };
  }

  private set(agentId: string, toolId: string, body: unknown): NhAssistantMockResult {
    const request = (body ?? {}) as { mode?: unknown; expectedVersion?: unknown; reason?: unknown; maxRunsPerDay?: unknown };
    if (typeof request.mode !== 'string' || !modes.includes(request.mode as WithoutApprovalMode)) {
      return failure('assistant-validation', { mode: [request.mode === undefined || request.mode === null ? 'required' : 'invalid'] });
    }
    const reason = typeof request.reason === 'string' && request.reason.trim().length > 0 ? request.reason.trim() : null;
    if (reason !== null && reason.length > maxReason) {
      return failure('assistant-validation', { reason: ['too-long'] });
    }
    const maximum = request.maxRunsPerDay;
    if (maximum !== undefined && maximum !== null
      && (typeof maximum !== 'number' || !Number.isInteger(maximum) || maximum < 0 || maximum > NH_ASSISTANT_WITHOUT_APPROVAL_MAX_RUNS_PER_DAY)) {
      return failure('assistant-validation', { maxRunsPerDay: ['invalid'] });
    }
    if (typeof maximum === 'number' && this.setting.maxRunsPerDay !== null && maximum > this.setting.maxRunsPerDay) {
      // An administrator may only lower the application's maximum.
      return failure('assistant-validation', { maxRunsPerDay: ['not-allowed'] });
    }
    const agent = this.host.find(agentId);
    if (!agent) {
      return failure('assistant-agent-not-found');
    }
    const tool = this.allowedTools(agent).find(item => item.id === toolId);
    if (!tool || !doesOwnWork(agent)) {
      return failure('assistant-without-approval-not-allowed');
    }

    const mode = request.mode as WithoutApprovalMode;
    // The application's setting caps every switch; switching off stays open (AO-1).
    if ((mode === 'live' && this.setting.mode !== 'allowed') || (mode === 'shadow' && this.setting.mode === 'off')) {
      return failure('assistant-without-approval-setting', { loweredBy: [this.setting.loweredBy ?? 'configuration'] });
    }

    const history = this.versions.get(key(agentId, toolId)) ?? [];
    const current = history.at(-1);
    const expected = typeof request.expectedVersion === 'number' ? request.expectedVersion : 0;
    if (expected !== (current?.version ?? 0)) {
      return failure('assistant-version-conflict');
    }
    // Left out, the switch keeps its maximum; 0 removes it.
    const maxRunsPerDay = typeof maximum === 'number' ? (maximum === 0 ? null : maximum) : current?.maxRunsPerDay ?? null;
    if (current?.mode === mode && (current.maxRunsPerDay ?? null) === maxRunsPerDay && current.scriptChanged !== true) {
      return { status: 200, body: this.switchOf(agentId, tool) };
    }
    const inEffect = current?.mode === 'live' && current.scriptChanged === true ? 'shadow' : current?.mode;
    if (mode === 'live' && inEffect !== 'shadow' && inEffect !== 'live') {
      return failure('assistant-without-approval-shadow-first');
    }
    // AO-19: a switch stays above off only for someone who may approve the tool; lowering stays open.
    const keepsOrRaises = mode === 'live' || (mode === 'shadow' && inEffect !== 'live');
    if (keepsOrRaises && (this.scenario?.notApproverOf ?? []).includes(toolId)) {
      return failure('assistant-without-approval-not-approver');
    }
    // Going live is what lets the tool run without a person; off and shadow stay open.
    const rightsRefused = mode === 'live' ? this.host.rightsRefusal(['mode']) : null;
    if (rightsRefused) {
      return rightsRefused;
    }

    history.push({
      version: (current?.version ?? 0) + 1,
      mode,
      changedBy: 'current-user',
      changedAt: this.now(),
      reason,
      contractHash: 'mock-contract',
      maxRunsPerDay,
      reasonCode: null,
      runsToday: current?.runsToday ?? 0,
      executedByApplication: current?.executedByApplication,
      applies: current?.applies
    });
    this.versions.set(key(agentId, toolId), history);
    return { status: 200, body: this.switchOf(agentId, tool) };
  }

  private allowedTools(agent: AdminAgent): ToolCatalogEntry[] {
    return this.host.tools()
      .filter(tool => tool.allowWithoutApproval === true && agent.toolSelectors.some(selector => matches(selector, tool.id)))
      .sort((left, right) => left.id.localeCompare(right.id));
  }

  private switchOf(agentId: string, tool: ToolCatalogEntry): WithoutApprovalSwitch {
    const current = this.versions.get(key(agentId, tool.id))?.at(-1);
    const set = current?.mode ?? 'off';
    const stored = set === 'live' && current?.scriptChanged === true ? 'shadow' : set;
    const reads = this.setting.mode === 'off' ? 'off' : this.setting.mode === 'shadow-only' && stored === 'live' ? 'shadow' : stored;
    const own = current?.maxRunsPerDay ?? null;
    const application = this.setting.maxRunsPerDay;
    return {
      toolId: tool.id,
      description: tool.description,
      effect: tool.effect === 'mutation' ? 'mutation' : 'idempotent-mutation',
      mode: reads,
      version: current?.version ?? 0,
      contractChanged: false,
      changedBy: current?.changedBy ?? null,
      changedAt: current?.changedAt ?? null,
      reason: current?.reason ?? null,
      setMode: set,
      scriptChanged: current?.scriptChanged === true && set === 'live',
      maxRunsPerDay: own,
      maxRunsPerDayInEffect: own === null ? application : application === null ? own : Math.min(own, application),
      runsToday: current?.runsToday ?? 0,
      reasonCode: current?.reasonCode ?? null,
      executedByApplication: current?.executedByApplication === true,
      applies: current?.applies !== false
    };
  }
}

/** The first version of a switch set before the mock starts. */
function versionOf(preset: NhAssistantMockWithoutApprovalSwitch, now: string): MockVersion {
  return {
    version: 1,
    mode: preset.mode,
    changedBy: preset.changedBy ?? (preset.reasonCode ? 'assistant-system' : 'admin-1'),
    changedAt: now,
    reason: preset.reason ?? null,
    contractHash: 'mock-contract',
    maxRunsPerDay: preset.maxRunsPerDay ?? null,
    reasonCode: preset.reasonCode ?? null,
    runsToday: preset.runsToday ?? 0,
    scriptChanged: preset.scriptChanged === true,
    executedByApplication: preset.executedByApplication === true,
    applies: preset.applies
  };
}

/** A version as the server lists it. */
function publicVersion(version: MockVersion): WithoutApprovalVersion {
  const { runsToday: _runsToday, scriptChanged: _scriptChanged, executedByApplication: _executed, applies: _applies, ...listed } = version;
  return listed;
}

/** Whether the agent runs on its own and is no shadow variant, where a switch can apply. */
function doesOwnWork(agent: AdminAgent): boolean {
  const runs = agent.source === 'admin' || (agent.shadow !== null && agent.shadow !== undefined);
  return runs && agent.chatOnly !== true && !agent.shadowOf;
}

function matches(selector: string, toolId: string): boolean {
  return selector === toolId || (selector.endsWith('.*') && toolId.startsWith(selector.slice(0, -1)));
}

function key(agentId: string, toolId: string): string {
  return `${agentId}\u0000${toolId}`;
}
