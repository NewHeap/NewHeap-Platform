import {
  AdminAgent,
  AdminAgentInput,
  AgentSummary,
  ApplicationContext,
  ApplicationContextVersion,
  ApplicationDefaultPreferences,
  AssistantPreferenceDefaults,
  AssistantPreferences,
  McpConnectionStatus,
  NhAssistantMcpAuthorizationOutcome,
  ShadowVariantPromotion,
  ShadowVariantPromotionRequest,
  ToolCatalogEntry,
  UpdateApplicationDefaultPreferencesRequest
} from '@newheap/platform-ai-chat';
import { NhAssistantMockAdminAgent, NhAssistantMockRemoteTool, NhAssistantMockScenario } from './nh-assistant-mock.models';
import { NhAssistantMockAccounts } from './nh-assistant-mock-accounts';
import { NhAssistantMockAdminAgents } from './nh-assistant-mock-admin-agents';
import { NhAssistantMockAdminMcp } from './nh-assistant-mock-admin-mcp';
import { NhAssistantMockAgentRights } from './nh-assistant-mock-agent-rights';
import { mockCompositionActivity } from './nh-assistant-mock-compositions';
import { mockProposalKinds } from './nh-assistant-mock-proposal-kinds';
import { NhAssistantMockAlertKinds } from './nh-assistant-mock-alert-kinds';
import { NhAssistantMockHandOffs } from './nh-assistant-mock-hand-offs';
import {
  NhAssistantMockResult,
  mockFailure as failure,
  mockHashText as hashText,
  mockLimitsOf,
  mockMaxInstructions as maxInstructions,
  mockValidationFailure as validationFailure
} from './nh-assistant-mock-admin-shared';
import { NhAssistantMockRunConfiguration } from './nh-assistant-mock-run-configuration';
import { NhAssistantMockInstructionAssets } from './nh-assistant-mock-instruction-assets';
import { NhAssistantMockWithoutApproval } from './nh-assistant-mock-without-approval';
import { mockSchedule } from './nh-assistant-mock-schedule';
import { NhAssistantMockAlertModel } from './nh-assistant-mock-alert-model';
import { NhAssistantMockRuleScripts } from './nh-assistant-mock-rule-scripts';
import { NhAssistantMockHttpConnections } from './nh-assistant-mock-http-connections';
import { NhAssistantMockSubjectSets } from './nh-assistant-mock-subject-sets';
import { mockSystemSubjectType } from './nh-assistant-mock-works-on';

export type { NhAssistantMockResult } from './nh-assistant-mock-admin-shared';

const styles = ['default', 'direct', 'personal', 'detailed'];
const addressForms = ['informal', 'formal'];
const responseLengths = ['short', 'normal', 'long'];
const languageLevels = ['plain', 'professional', 'technical'];
const maxCustomInstructions = 1_000;

const defaultPreferences: AssistantPreferences = {
  style: 'default',
  addressForm: 'informal',
  responseLength: 'normal',
  customInstructions: null
};

/**
 * In-memory administration and preference endpoints of the mock API. Routes `admin/*` to its
 * areas: the agents (`nh-assistant-mock-admin-agents`), their run configuration
 * (`nh-assistant-mock-run-configuration`), the MCP servers and the caller's connections
 * (`nh-assistant-mock-admin-mcp`) and the accounts (`nh-assistant-mock-accounts`), and keeps the
 * application context and the caller's preferences itself. Follows the contract rules: secrets are
 * write-only, new MCP tools start disabled as mutations, a changed remote schema disables a tool,
 * and stale versions answer `409`.
 */
export class NhAssistantMockAdmin {
  private readonly agents: NhAssistantMockAdminAgents;
  private readonly mcp: NhAssistantMockAdminMcp;
  private readonly accounts: NhAssistantMockAccounts;
  private readonly runConfiguration: NhAssistantMockRunConfiguration;
  private readonly handOffs: NhAssistantMockHandOffs;
  /** The switches that let an agent run a tool without approval (FB82). */
  private readonly withoutApproval: NhAssistantMockWithoutApproval;
  /** The switches that let an agent's model raise alerts of a kind (FB87-9). */
  private readonly alertModel: NhAssistantMockAlertModel;
  /** The administrator's settings per alert kind and the numbers of its alerts (FB87 phase 2). */
  private readonly alertKinds: NhAssistantMockAlertKinds;
  /** The rule scripts of agents and their skills within the code's ceiling (RB-1 to RB-6). */
  private readonly ruleScripts: NhAssistantMockRuleScripts;
  /** The HTTP connections of the governed HTTP tools, when the scenario has them (AO-8). */
  private readonly httpConnections: NhAssistantMockHttpConnections;
  private readonly subjectSets: NhAssistantMockSubjectSets;
  /** The application's text assets for instructions. */
  readonly instructionAssets: NhAssistantMockInstructionAssets;
  /** Whether the caller may change an agent's rights (`UseAgentRightsPolicy`). */
  readonly agentRights: NhAssistantMockAgentRights;
  private readonly contextVersions: (ApplicationContextVersion & { text: string })[] = [];
  /** The caller's own preferences; `null` until they save any. */
  private preferences: AssistantPreferences | null;
  /** The application's default preferences; `null` while it has none. */
  private defaultPreferences: ApplicationDefaultPreferences | null = null;
  private canAdminister: boolean;
  private agentWorkOn: boolean;

  constructor(private readonly scenario: NhAssistantMockScenario, private readonly now: () => string) {
    const admin = scenario.admin ?? {};
    this.canAdminister = admin.canAdminister ?? true;
    this.agentWorkOn = scenario.agentWork ?? true;
    this.preferences = scenario.preferences ? { ...defaultPreferences, ...scenario.preferences } : null;
    if (admin.defaultPreferences !== undefined) {
      this.defaultPreferences = { ...admin.defaultPreferences, version: 1, updatedAt: now(), updatedBy: null };
    }
    this.agentRights = new NhAssistantMockAgentRights(admin.runCatalog?.mayChangeAgentRights ?? true);

    if (admin.context !== undefined) {
      this.contextVersions.push({ version: 1, hash: hashText(admin.context), updatedAt: now(), updatedBy: null, text: admin.context });
    }
    this.instructionAssets = new NhAssistantMockInstructionAssets(admin.instructionAssets);
    this.alertKinds = new NhAssistantMockAlertKinds(admin.alertKinds, now);

    this.agents = new NhAssistantMockAdminAgents(scenario, now, {
      hasServer: serverId => this.mcp.hasServer(serverId),
      agentPolicyNames: () => this.runConfiguration.agentPolicyNames,
      divisionsListed: () => this.runConfiguration.divisionsListed,
      profileNames: () => this.runConfiguration.profileNames,
      dataConsultations: agentId => this.runConfiguration.consultationsInEffect(agentId),
      shadowVariantRefusal: input => this.handOffs.shadowVariantRefusal(input),
      instructionAssets: () => this.instructionAssets,
      agentWork: () => this.agentWorkOn,
      rightsRefusal: changes => this.agentRights.refusal(changes),
      lendsRights: agent => this.runConfiguration.lendsRights(agent)
    });
    this.accounts = new NhAssistantMockAccounts(admin);
    this.runConfiguration = new NhAssistantMockRunConfiguration(
      admin,
      {
        find: agentId => this.agents.find(agentId),
        all: () => this.agents.all(),
        knownSubjectTypes: () => [...(scenario.subjectTypes ?? []).map(type => type.id), mockSystemSubjectType],
        setDataSkill: (agentId, skillId, description, startsOff) => this.agents.setDataSkill(agentId, skillId, description, startsOff),
        acceptsDataHandOffs: agentId => this.handOffs.acceptsDataHandOffs(agentId)
      },
      now,
      this.accounts,
      this.instructionAssets,
      // The kinds the application registers, as the alert kinds of the administration list them; a kind
      // an agent's model may raise has a template.
      this.alertKinds.runCatalogKinds(new Set(Object.values(admin.alertModel ?? {}).flat().map(kind => kind.kindId))),
      this.agentRights);
    this.handOffs = new NhAssistantMockHandOffs(admin, {
      find: agentId => this.agents.find(agentId),
      all: () => this.agents.all(),
      isConfigured: agent => this.runConfiguration.isConfigured(agent)
    }, now);
    this.mcp = new NhAssistantMockAdminMcp(scenario, now, {
      agents: () => this.agents.all(),
      chatAgentIds: () => this.agents.offeredAgents().map(agent => agent.id),
      removeServer: serverId => this.agents.removeServer(serverId),
      setAssignment: (serverId, agentId, assign) => this.agents.setMcpAssignment(agentId, serverId, assign),
      canAdminister: () => this.canAdminister,
      rightsRefusal: changes => this.agentRights.refusal(changes),
      hasHttpConnection: id => this.httpConnections.has(id)
    });
    this.withoutApproval = new NhAssistantMockWithoutApproval({
      find: agentId => this.agents.find(agentId),
      tools: () => this.toolCatalog(),
      rightsRefusal: changes => this.agentRights.refusal(changes)
    }, now, admin.withoutApproval);
    this.alertModel = new NhAssistantMockAlertModel(admin.alertModel, { find: agentId => this.agents.find(agentId) }, now);
    this.ruleScripts = new NhAssistantMockRuleScripts(admin.ruleScripts, {
      find: agentId => this.agents.find(agentId),
      subjectTypes: () => scenario.subjectTypes ?? [],
      limits: () => mockLimitsOf(admin),
      memorySchemaOf: agentId => this.runConfiguration.memorySchemaOf(agentId)
    }, now);
    this.httpConnections = new NhAssistantMockHttpConnections(admin.httpConnections, {
      hasServer: serverId => this.mcp.hasServer(serverId),
      rightsRefusal: changes => this.agentRights.refusal(changes)
    }, now);
    // AO-9: subject sets composed over the sources the scenario's code declares; the run catalog lists them.
    this.subjectSets = new NhAssistantMockSubjectSets(admin.subjectSets, {
      codeSets: () => this.runConfiguration.codeSubjectSets(),
      usesOf: name => this.runConfiguration.subjectSetUses(name),
      displayNameOf: () => null
    }, now);
    this.runConfiguration.useDataSubjectSets(() => this.subjectSets.catalogBlocks());
    // What the application already holds: the caller's rights only count for what the caller changes.
    this.agentRights.withoutChecks(() => this.presetRunConfigurations(admin.agents ?? []));
  }

  get administers(): boolean {
    return this.canAdminister;
  }

  setCanAdminister(value: boolean): void {
    this.canAdminister = value;
  }

  /** Whether agents work on the host (`NewHeap:AI:Assistant:AgentWork`). */
  get agentWork(): boolean {
    return this.agentWorkOn;
  }

  setAgentWork(value: boolean): void {
    this.agentWorkOn = value;
  }

  /** What the mock authorization window answers next. */
  setMcpAuthorizationOutcome(outcome: 'approve' | 'deny' | 'cancel'): void {
    this.mcp.setAuthorizationOutcome(outcome);
  }

  /**
   * Simulates what happens to a server's OAuth connections outside the application: the
   * authorization server refused a refresh (`reauthorization-required`), or the server named another
   * authorization server (`issuer-changed`).
   */
  setMcpConnectionStatus(serverId: string, status: Exclude<McpConnectionStatus, 'not-connected' | 'active'>): void {
    this.mcp.setConnectionStatus(serverId, status);
  }

  /**
   * Why the caller has to connect a server each person connects to before a turn can use it, or null
   * when the caller's connection is active.
   */
  connectionNeeded(serverId: string): { displayName: string; reason: 'not-connected' | 'reauthorization-required' | 'insufficient-scope' } | null {
    return this.mcp.connectionNeeded(serverId);
  }

  /**
   * Plays the callback of a started authorization as the authorization server and the callback page
   * would: the person approves, denies or closes the window.
   */
  authorizeFlow(flowId: string): NhAssistantMcpAuthorizationOutcome {
    return this.mcp.authorizeFlow(flowId);
  }

  /** Replaces the tool list of a simulated remote server; the next sync picks it up. */
  setRemoteTools(serverId: string, tools: NhAssistantMockRemoteTool[]): void {
    this.mcp.setRemoteTools(serverId, tools);
  }

  /**
   * The agents of a chat, as the server lists them: without `subjectType` those that do not require a
   * subject, with it those that work on the type or chat about it.
   */
  chatAgents(subjectType: string | null = null): AgentSummary[] {
    return this.agents.chatAgents(subjectType);
  }

  /** Every agent offered in the chat, whatever the chat is about. */
  offeredAgents(): AgentSummary[] {
    return this.agents.offeredAgents();
  }

  /** What refuses a new chat with an offered agent about `subjectType`, as the server answers it, or `null`. */
  chatRefusal(agentId: string, subjectType: string | null): string | null {
    return this.agents.chatRefusal(agentId, subjectType);
  }

  /** Every agent of the administration, also those kept out of the chat, for the agent runs. */
  allAgents(): AdminAgent[] {
    return this.agents.all();
  }

  /** One agent of the administration, or `undefined`. */
  findAgent(agentId: string): AdminAgent | undefined {
    return this.agents.find(agentId);
  }

  /** The definition in code of an agent in code; `null` for an agent created here. */
  codeDefinition(agentId: string): AdminAgentInput | null {
    return this.agents.codeDefinition(agentId);
  }

  /**
   * A copy of the agents and their run configuration, consultations and hand-offs, of the subject sets
   * as data (AO-9) and of the rule scripts (AO-18); the returned
   * function puts it back, for an import of an agent package that fails as a whole and for its preview.
   */
  snapshot(): () => void {
    const restores = [
      this.agents.snapshot(),
      this.runConfiguration.snapshot(),
      this.handOffs.snapshot(),
      this.subjectSets.snapshot(),
      this.ruleScripts.snapshot()
    ];
    return () => {
      for (const restore of restores) {
        restore();
      }
    };
  }

  /** The rule scripts, which an agent package's import reads and writes as its parts (AO-18). */
  get packageRuleScripts(): NhAssistantMockRuleScripts {
    return this.ruleScripts;
  }

  /** Makes the next version of an agent, as a change of its metadata does. */
  nextAgentVersion(agentId: string): AdminAgent {
    return this.agents.nextVersion(agentId);
  }

  handlePreferences(method: string, body: unknown): NhAssistantMockResult {
    if (method === 'GET') {
      return { status: 200, body: this.effectivePreferences() };
    }
    if (method !== 'PUT') {
      return { status: 405 };
    }

    const input = body as Partial<AssistantPreferences> | undefined;
    const instructions = input?.customInstructions ?? null;
    // Optional, as on the server: left out or null stores no level, another value is refused.
    const languageLevel = input?.languageLevel ?? null;
    if (languageLevel !== null && !languageLevels.includes(languageLevel)) {
      return validationFailure('languageLevel');
    }
    if (!input || !styles.includes(input.style ?? '') || !addressForms.includes(input.addressForm ?? '') ||
      !responseLengths.includes(input.responseLength ?? '') ||
      (instructions !== null && (typeof instructions !== 'string' || instructions.length > maxCustomInstructions))) {
      return validationFailure();
    }

    this.preferences = {
      style: input.style!,
      addressForm: input.addressForm!,
      responseLength: input.responseLength!,
      customInstructions: instructions && instructions.trim().length > 0 ? instructions : null,
      ...(languageLevel ? { languageLevel } : {})
    };
    return { status: 200, body: this.effectivePreferences() };
  }

  /**
   * What `GET preferences` answers, as the server composes it: the caller's own preferences once they
   * saved any, otherwise the application's defaults, otherwise the library's. A level the caller did
   * not choose is the one of the application's defaults.
   */
  private effectivePreferences(): AssistantPreferences {
    const own = this.preferences;
    const defaults = this.defaultPreferences;
    const base: AssistantPreferences = own
      ?? (defaults
        ? { style: defaults.style, addressForm: defaults.addressForm, responseLength: defaults.responseLength, customInstructions: null }
        : defaultPreferences);
    const languageLevel = own?.languageLevel ?? defaults?.languageLevel ?? null;
    const { languageLevel: _own, ...values } = base;
    return {
      ...values,
      ...(languageLevel ? { languageLevel } : {}),
      chosen: own !== null,
      languageLevelChosen: !!own?.languageLevel,
      ...(defaults ? { applicationDefaults: toPreferenceDefaults(defaults) } : {})
    };
  }

  /** `GET` and `PUT admin/default-preferences`: the application's default preferences with their version. */
  private applicationDefaultPreferences(method: string, sub: string | undefined, body: unknown): NhAssistantMockResult {
    if (sub !== undefined) {
      return failure('assistant-not-found');
    }
    const current = this.defaultPreferences;
    if (method === 'GET') {
      return { status: 200, body: current ?? { ...toPreferenceDefaults(defaultPreferences), version: 0, updatedAt: null, updatedBy: null } };
    }
    if (method !== 'PUT') {
      return { status: 405 };
    }

    const input = body as Partial<UpdateApplicationDefaultPreferencesRequest> | undefined;
    const languageLevel = input?.languageLevel ?? null;
    if (typeof input?.expectedVersion !== 'number') {
      return validationFailure('expectedVersion');
    }
    for (const [field, values, value] of [
      ['style', styles, input.style], ['addressForm', addressForms, input.addressForm],
      ['responseLength', responseLengths, input.responseLength]
    ] as const) {
      if (!values.includes(value ?? '')) {
        return validationFailure(field);
      }
    }
    if (languageLevel !== null && !languageLevels.includes(languageLevel)) {
      return validationFailure('languageLevel');
    }
    if (input.expectedVersion !== (current?.version ?? 0)) {
      return failure('assistant-version-conflict');
    }

    this.defaultPreferences = {
      style: input.style!,
      addressForm: input.addressForm!,
      responseLength: input.responseLength!,
      ...(languageLevel ? { languageLevel } : {}),
      version: (current?.version ?? 0) + 1,
      updatedAt: this.now(),
      updatedBy: 'current-user'
    };
    return { status: 200, body: this.defaultPreferences };
  }

  /**
   * `GET mcp-connections` and `PUT mcp-connections/{serverId}`: the caller's consent to background
   * use of servers that run with the caller's own account. A consent holds for the server's address
   * and authentication as they were; a change shows it as not allowed again.
   */
  handleMcpConnections(method: string, segments: string[], body: unknown): NhAssistantMockResult {
    return this.mcp.handleConnections(method, segments, body);
  }

  handleAdmin(method: string, segments: string[], body: unknown, query = new URLSearchParams()): NhAssistantMockResult {
    if (!this.canAdminister) {
      return failure('assistant-forbidden');
    }

    const [, area, id, action, child] = segments;
    switch (area) {
      case 'context':
        return this.context(method, id, body);
      case 'default-preferences':
        return this.applicationDefaultPreferences(method, id, body);
      case 'tools':
        return method === 'GET' && segments.length === 2 ? { status: 200, body: this.toolCatalog() } : failure('assistant-not-found');
      case 'run-catalog':
        return segments.length === 2 ? this.runConfiguration.runCatalog(method) : failure('assistant-not-found');
      case 'instruction-assets':
        return this.instructionAssets.handle(method, segments.slice(2));
      case 'accounts':
        return segments.length === 2 ? this.accounts.search(method, query) : failure('assistant-not-found');
      case 'proposal-kinds':
        return segments.length === 2
          ? mockProposalKinds(method, this.agents.all().filter(agent => !agent.shadowOf), query, this.now())
          : failure('assistant-not-found');
      case 'alert-kinds':
        return this.alertKinds.handle(method, segments.slice(1), body, query);
      case 'without-approval':
        // AO-12: what ran without approval across agents, the view "Ran on its own".
        return segments.length === 3 && id === 'report'
          ? this.withoutApproval.report(method, this.agents.all().filter(agent => !agent.shadowOf), query)
          : failure('assistant-not-found');
      case 'schedule':
        // AO-12: what starts the agents when across agents, the view "Schedule".
        return segments.length === 2
          ? mockSchedule(method, this.agents.all().filter(agent => !agent.shadowOf), this.scenario.admin?.schedule, query, this.now(), this.scenario.admin?.publicBaseUrl)
          : failure('assistant-not-found');
      case 'agents':
        if (id !== undefined && (action === 'without-approval' || (action === 'tools' && segments[5] === 'without-approval'))) {
          const switched = this.withoutApproval.handle(method, id, segments.slice(3), body);
          if (switched) {
            return switched;
          }
        }
        if (id !== undefined && (action === 'alert-model' || (action === 'alert-kinds' && segments[5] === 'model'))) {
          const switched = this.alertModel.handle(method, id, segments.slice(3), body);
          if (switched) {
            return switched;
          }
        }
        if (id !== undefined && (action === 'rule-script' || (action === 'skills' && segments[5] === 'rule-script'))) {
          const scripted = this.ruleScripts.handle(method, id, segments.slice(3), body, query);
          if (scripted) {
            return scripted;
          }
        }
        if (id !== undefined && action === 'compositions' && child === 'activity' && segments.length === 5) {
          return mockCompositionActivity(method, id, query);
        }
        if (id !== undefined && action === 'feedback') {
          return this.agents.agentFeedback(method, id, child, segments.length);
        }
        if (id !== undefined && action === 'evaluation') {
          return this.agents.agentEvaluation(method, id, child, segments.length, query);
        }
        if (id !== undefined && (action === 'replay' || action === 'replays') && segments.length === 4) {
          return this.agents.agentReplay(method, id, action, body);
        }
        if (id !== undefined && action === 'promote' && segments.length === 4) {
          return this.promote(method, id, body);
        }
        if (id !== undefined && (action === 'hand-offs' || action === 'shadow-variants')) {
          const handed = this.handOffs.handle(method, id, segments.slice(3), body, query);
          if (handed) {
            return handed;
          }
        }
        if (id !== undefined && action !== undefined) {
          const configured = this.runConfiguration.handle(method, id, segments.slice(3), body, query);
          if (configured) {
            return configured;
          }
        }
        if (id !== undefined && action === 'skills' && child !== undefined && segments[5] === 'state' && segments.length === 6) {
          return this.agents.skillStateEndpoint(method, id, child, body);
        }
        if (id !== undefined && action === 'skills' && child !== undefined && segments[5] === 'shadow' && segments.length === 6) {
          return this.agents.skillShadowEndpoint(method, id, child, body);
        }
        return this.agents.agentsEndpoint(method, id, action, body, segments.length);
      case 'mcp-servers':
        return this.mcp.serversEndpoint(method, id, action, child, body, segments.length);
      case 'http-connections':
        return this.httpConnections.handle(method, segments.slice(1), body);
      case 'subject-sets':
        return this.subjectSets.handle(method, segments.slice(1), body, query);
      case 'mcp-auth-modes':
        return this.mcp.authModesEndpoint(method, segments.length);
      default:
        return failure('assistant-not-found');
    }
  }

  /**
   * `POST admin/agents/{id}/promote`: a data shadow variant's definition becomes its live agent's next
   * version, its skills move along with `moveSkills`, and the variant is deleted, as on the server. A
   * stale version of either agent answers `409`; a skill the live agent has in code stops the promotion
   * before anything changes.
   */
  private promote(method: string, variantId: string, body: unknown): NhAssistantMockResult {
    if (method !== 'POST') {
      return { status: 405 };
    }
    const variant = this.agents.find(variantId);
    if (!variant) {
      return failure('assistant-agent-not-found');
    }
    if (variant.source !== 'admin' || !variant.shadowOf) {
      return failure('assistant-not-shadow-variant');
    }
    const request = body as Partial<ShadowVariantPromotionRequest> | undefined;
    if (typeof request?.expectedVersion !== 'number') {
      return failure('assistant-validation', { expectedVersion: ['required'] });
    }
    if (typeof request.reason === 'string' && request.reason.length > 500) {
      return failure('assistant-validation', { reason: ['too-long'] });
    }
    // Only a promotion as the package's version leaves linked parts behind that a link could keep.
    const uncarriedParts: unknown = request.uncarriedParts;
    if (uncarriedParts !== undefined && uncarriedParts !== null && uncarriedParts !== 'unlink' && uncarriedParts !== 'relink') {
      return failure('assistant-validation', { uncarriedParts: ['invalid'] });
    }
    if (uncarriedParts === 'relink') {
      return failure('assistant-validation', { uncarriedParts: ['not-allowed'] });
    }
    const live = this.agents.find(variant.shadowOf);
    if (!live) {
      return failure('assistant-agent-not-found');
    }
    if (request.expectedVersion !== live.version
      || (typeof request.expectedVariantVersion === 'number' && request.expectedVariantVersion !== variant.version)) {
      return failure('assistant-version-conflict');
    }
    if (request.moveSkills === true) {
      const refused = this.runConfiguration.skillsToMove(variant.id, live).failure;
      if (refused) {
        return refused;
      }
    }

    // In the server's order: the definition, the skills, then the variant leaves.
    const agent = this.agents.promote(variant.id, live.id);
    const moved = request.moveSkills === true
      ? this.runConfiguration.moveSkills(variant.id, agent, typeof request.reason === 'string' ? request.reason.trim() || null : null)
      : { moved: [], failure: null };
    if (moved.failure) {
      return moved.failure;
    }
    this.agents.agentsEndpoint('DELETE', variant.id, undefined, undefined, 3);
    const promotion: ShadowVariantPromotion = { agent: this.agents.find(agent.id)!, variantId: variant.id, movedSkills: moved.moved };
    return { status: 200, body: promotion };
  }

  private context(method: string, sub: string | undefined, body: unknown): NhAssistantMockResult {
    const current = this.contextVersions[this.contextVersions.length - 1];
    if (sub === 'versions' && method === 'GET') {
      return { status: 200, body: [...this.contextVersions].reverse().map(({ text, ...version }) => version) };
    }
    if (sub !== undefined) {
      return failure('assistant-not-found');
    }
    if (method === 'GET') {
      return current ? { status: 200, body: toContext(current) } : failure('assistant-context-not-found');
    }
    if (method !== 'PUT') {
      return { status: 405 };
    }

    const input = body as { text?: unknown; expectedVersion?: unknown } | undefined;
    if (typeof input?.text !== 'string' || typeof input.expectedVersion !== 'number' || !input.text.trim()) {
      return validationFailure();
    }
    if (input.text.length > maxInstructions) {
      return failure('assistant-instructions-too-long');
    }
    if (input.expectedVersion !== (current?.version ?? 0)) {
      return failure('assistant-version-conflict');
    }

    const next = { version: (current?.version ?? 0) + 1, hash: hashText(input.text), updatedAt: this.now(), updatedBy: 'current-user', text: input.text };
    this.contextVersions.push(next);
    return { status: 200, body: toContext(next) };
  }

  /**
   * Saves the run configuration the scenario gives agents created in the administration through the
   * mock's own endpoints, as an administrator would: the run settings, then each skill and trigger,
   * put live when the scenario says so, and then the consultations defined as data of every agent. A
   * part the mock refuses fails the scenario at once.
   */
  private presetRunConfigurations(agents: readonly NhAssistantMockAdminAgent[]): void {
    const query = new URLSearchParams();
    for (const agent of agents) {
      const preset = agent.runConfiguration;
      if (!preset) {
        continue;
      }
      if (agent.source !== 'admin') {
        throw new Error(`Mock agent '${agent.id}' runs as its code says; only an agent created in the administration has a run configuration as data.`);
      }

      presetStep(agent.id, 'run settings', this.runConfiguration.handle('PUT', agent.id, ['run-settings'], preset.runSettings, query));
      for (const { skillId, shadow, ...skill } of preset.skills ?? []) {
        presetStep(agent.id, `skill '${skillId}'`, this.runConfiguration.handle('PUT', agent.id, ['skills', skillId], skill, query));
        if (shadow === false) {
          presetStep(agent.id, `live skill '${skillId}'`, this.agents.skillShadowEndpoint('POST', agent.id, skillId, { mode: 'live' }));
        }
      }
      for (const { triggerId, shadow, ...trigger } of preset.triggers ?? []) {
        presetStep(agent.id, `trigger '${triggerId}'`, this.runConfiguration.handle('PUT', agent.id, ['triggers', triggerId], trigger, query));
        if (shadow === false) {
          presetStep(agent.id, `live trigger '${triggerId}'`, this.runConfiguration.handle('POST', agent.id, ['triggers', triggerId, 'shadow'], { mode: 'live' }, query));
        }
      }
    }
    for (const agent of agents) {
      for (const { subjectType, ...consultation } of agent.dataConsultations ?? []) {
        presetStep(agent.id, `consultation about '${subjectType}'`, this.runConfiguration.handle('PUT', agent.id, ['consultations', subjectType], consultation, query));
      }
    }
  }

  /**
   * The scenario's tools, with the object type they name as the server reports it, the generated tools
   * of the consultations defined as data in effect, read live as the server reads its catalogs, and
   * the enabled MCP tools.
   */
  private toolCatalog(): ToolCatalogEntry[] {
    return [
      ...(this.scenario.admin?.tools ?? []).map(tool => ({ ...tool, subjectType: tool.subjectType ?? null, allowWithoutApproval: tool.allowWithoutApproval ?? false })),
      ...this.runConfiguration.consultationTools(),
      ...this.mcp.catalogEntries()
    ];
  }
}

/** Fails the scenario when the mock refused a part of a preset run configuration, with the mock's answer. */
function presetStep(agentId: string, part: string, result: NhAssistantMockResult | null): void {
  if (!result || result.status >= 300) {
    throw new Error(`The mock refused the ${part} of agent '${agentId}' in the scenario's run configuration: ${JSON.stringify(result?.body ?? null)}.`);
  }
}

/** The values of default preferences, without the level while there is none. */
function toPreferenceDefaults(defaults: AssistantPreferenceDefaults): AssistantPreferenceDefaults {
  return {
    style: defaults.style,
    addressForm: defaults.addressForm,
    responseLength: defaults.responseLength,
    ...(defaults.languageLevel ? { languageLevel: defaults.languageLevel } : {})
  };
}

function toContext(version: ApplicationContextVersion & { text: string }): ApplicationContext {
  return { text: version.text, version: version.version, hash: version.hash, updatedAt: version.updatedAt, updatedBy: version.updatedBy };
}
