import {
  SubjectSet,
  SubjectSource,
  AgentCompositionChannel,
  AgentCompositionFeature,
  CompositionCeiling,
  WebhookTriggerCeiling,
  AdminAgentInput,
  AgentPlan,
  PlanStep,
  AdminAlertKind,
  AlertModelSwitch,
  WithoutApprovalFallback,
  WithoutApprovalSwitchChange,
  WithoutApprovalMode,
  WithoutApprovalReasonCode,
  WithoutApprovalReportDay,
  WithoutApprovalReportRun,
  WithoutApprovalReportSwitch,
  WithoutApprovalSetting,
  ScheduleTrigger,
  AgentPackage,
  AgentConsultationStatus,
  AgentGrantSource,
  AgentProposalOrigin,
  AgentProposalParent,
  AgentProposalStatus,
  AgentRunMcpSkip,
  McpCustomAuthMode,
  AgentRunSettingsRequest,
  AgentRunStatus,
  AgentSummary,
  AgentTriggerReceipt,
  Alert,
  AlertStatus,
  AssistantDataClassification,
  AssistantPreferenceDefaults,
  AssistantPreferences,
  AssistantStatus,
  ClientContext,
  CodeRunSettings,
  Conversation,
  DataConsultationRequest,
  DataSkillRequest,
  DataTriggerRequest,
  McpDiscovery,
  McpServerInput,
  NotificationAlertKind,
  NotificationSubjectMute,
  AssistantAccount,
  ApprovalPresentation,
  ApprovalPresentationField,
  NhAssistantConsultationLeaveRoute,
  NhAssistantConsultationRoute,
  RunCatalog,
  AssistantLimitsInEffect,
  ToolCatalogEntry,
  ToolResultPresentation,
  HttpConnection,
  HttpConnectionSettings,
  HttpConnectionTestResult
} from '@newheap/platform-ai-chat';
import type { NhAssistantMockUpload } from './nh-assistant-mock-files';

/** Streams text as `message.delta` events, split into word-sized pieces. */
export interface NhAssistantMockTextStep {
  /** Fixed text, or text built from the page context the client sent with the message. */
  text: string | ((pageContext: ClientContext | null) => string);
}

/** Runs one tool: `tool.started` followed by `tool.completed`. */
export interface NhAssistantMockToolStep {
  tool: {
    toolId: string;
    displayName: string;
    toolVersion?: number;
    argumentsPreview?: string | null;
    resultPreview?: string | null;
    /** Default `succeeded`. */
    status?: 'succeeded' | 'failed';
    resultCode?: string | null;
    /** The application's card of what a succeeded call returned, sent on `tool.completed`. Default none. */
    resultPresentation?: ToolResultPresentation | null;
  };
}

/**
 * Pauses the turn for approval: `tool.started`, `approval.required` and
 * `turn.completed` with status `waiting-for-approval`. The decision resumes the turn with
 * the `approved` or `rejected` steps. With `consultation` the approval is a consulted agent's
 * proposal that the person who asked decides in their own chat (`asker-decides`); with its
 * `leaveRoute` the decision `leave` leaves it for the subject's approvers and resumes the turn with
 * the `left` steps.
 */
export interface NhAssistantMockApprovalStep {
  approval: {
    toolId: string;
    displayName: string;
    toolVersion?: number;
    summary: string;
    presentation?: {
      toolDisplayName: string;
      summary: string;
      /** A field of a change states its `currentValue`, and the card shows what changes. */
      fields: ApprovalPresentationField[];
      notice: string | null;
    } | null;
    argumentsPreview: string;
    targets: string[];
    /** Default 300 seconds. */
    expiresInSeconds?: number;
    /** Result preview of the tool after approval. */
    resultPreview?: string | null;
    /** The application's card of what the tool returned after approval. Default none. */
    resultPresentation?: ToolResultPresentation | null;
    approved: NhAssistantMockStep[];
    rejected: NhAssistantMockStep[];
    /** The consultation that proposed it; without it the approval is the conversation's own. */
    consultation?: NhAssistantMockApprovalConsultation;
    /** The steps after the person left the proposal for the subject's approvers. Default none. */
    left?: NhAssistantMockStep[];
  };
}

/** Where a consulted agent's proposal of a mock turn comes from. */
export interface NhAssistantMockApprovalConsultation {
  /** Default a generated id. */
  consultationId?: string;
  /** The consulted agent that proposed it. */
  agentId: string;
  subjectType: string;
  subjectId: string;
  subjectDisplayName?: string | null;
  /** The route at the subject the person may leave it for; default none, so they only approve or reject it. */
  leaveRoute?: NhAssistantConsultationLeaveRoute | null;
  /** The consulted agent's answer. Default none. */
  answer?: string | null;
}

/**
 * Asks a question with `ask_question`: `tool.started`, `question.asked` and `turn.completed` with
 * status `waiting-for-approval`, as the server's `run.AllowQuestions()` does. Only the addressee
 * answers, with `POST conversations/{id}/questions/{questionId}/answer`; the answer resumes the turn
 * with the `answered` steps, or with the steps that function returns for the chosen answer.
 */
export interface NhAssistantMockQuestionStep {
  question: {
    question: string;
    /** Two to six answers. */
    choices: string[];
    /** The person who answers; default the person whose turn asks. */
    addresseeActorId?: string;
    /** Default 900 seconds, the server's default wait. */
    expiresInSeconds?: number;
    answered: NhAssistantMockStep[] | ((answer: string, choice: number) => NhAssistantMockStep[]);
  };
}

/**
 * Sets the agent's plan as `update_plan` does on the server (`run.KeepPlan()`): `plan.updated` with the
 * whole plan, a snapshot that replaces the plan of the turn's message. It counts as a tool call of the
 * turn and shows as the plan, never as a tool call.
 */
export interface NhAssistantMockPlanStep {
  plan: {
    /** One to ten steps; at most one `in-progress`. */
    steps: PlanStep[];
  };
}

/** Ends the stream with an `error` event. */
export interface NhAssistantMockErrorStep {
  error: {
    code: string;
    messageKey: string;
  };
}

/** Ends the turn with `turn.completed` status `failed`. */
export interface NhAssistantMockFailStep {
  fail: {
    errorCode: string;
  };
}

/**
 * Needs the caller's own connection to an MCP server each person connects to (`connectionScope:
 * 'user'`). Without an active connection the mock streams `connection.required`, adds `text` and
 * ends the turn; with one the step is skipped and the next steps play.
 */
export interface NhAssistantMockConnectionStep {
  connectionRequired: {
    serverId: string;
    text?: string;
  };
}

export type NhAssistantMockStep =
  | { screenshot: { reason: string } }
  | NhAssistantMockTextStep
  | NhAssistantMockToolStep
  | NhAssistantMockApprovalStep
  | NhAssistantMockQuestionStep
  | NhAssistantMockPlanStep
  | NhAssistantMockErrorStep
  | NhAssistantMockFailStep
  | NhAssistantMockConnectionStep;

/** A scripted assistant turn, chosen by matching the user's message. */
export interface NhAssistantMockTurn {
  /** Case-insensitive substring, regular expression or predicate. Omit to match every message. */
  match?: string | RegExp | ((text: string, agentId: string, pageContext: ClientContext | null) => boolean);
  steps: NhAssistantMockStep[];
}

export interface NhAssistantMockTiming {
  /** Delay before the first event of a stream. Default 200 ms. */
  firstEventDelayMs?: number;
  /** Delay between events. Default 40 ms. */
  eventDelayMs?: number;
  /** Size of the byte chunks the stream is cut into, to exercise the client parser. Default 23. */
  chunkSize?: number;
}

/** A tool that a simulated remote MCP server lists. */
export interface NhAssistantMockRemoteTool {
  remoteName: string;
  description: string;
  /** Changing the hash between two syncs simulates a changed remote input schema. */
  inputSchemaHash: string;
  /** Remote annotation; the mock passes it on as an untrusted hint. */
  readOnlyHint?: boolean | null;
}

/** A simulated MCP server. The mock stores `secret` and `oauth.clientSecret` but never returns them. */
export interface NhAssistantMockMcpServer extends McpServerInput {
  remoteTools?: NhAssistantMockRemoteTool[];
  /** An `oauth` organization server starts connected. */
  organizationConnected?: boolean;
  /** A server each person connects to starts with the caller's own account connected. */
  personalConnected?: boolean;
}

/**
 * An entry of agent metadata as the application registers it with `AddAgentMetadata`: its name,
 * whether administrators may override it on agents in code, its size limit, its searchable value and
 * its checks.
 */
export interface NhAssistantMockAgentMetadataEntry {
  /** The entry's dash-case name. */
  name: string;
  /** Administrators may override it on agents in code, as `Editable()`. */
  editable?: boolean;
  /**
   * Its values stay on this host, as `HostOwn()` (AO-28): an agent package export leaves them out with the warning
   * `host-own-metadata`, and an import keeps the host's own value (`kept-local` with `hostOwn`).
   */
  hostOwn?: boolean;
  /** The largest value in bytes of its JSON; 4,096 by default. */
  maxBytes?: number;
  /** The field of the value whose text is its searchable value, as `IndexBy`. */
  indexBy?: string;
  /**
   * The field of the value whose texts are its searchable values, as `IndexByEach`; an entry names
   * `indexBy` or `indexByEach`.
   */
  indexByEach?: string;
  /**
   * The fields of the entry's type: a value with another field is refused with `value: invalid`, as
   * the server refuses JSON that does not fit the type. Without it every field is accepted.
   */
  fields?: string[];
  /**
   * Checks a value as the application's validators do: codes by field path, `''` for the whole value,
   * such as `{ code: ['unknown-code'] }`; `null` or an empty record accepts it.
   */
  validate?: (value: Record<string, unknown>) => Record<string, string[]> | null;
}

/**
 * A preconfigured agent. Code agents default to the scenario's chat agents. `startsOff` starts it
 * off, as `StartsOff()` in code does for an agent in code.
 */
/**
 * The compositions and scripts of the mock application: which features have tools and in which channels
 * the application's switch has each on.
 */
export interface NhAssistantMockCompositions {
  /** The features whose tools are registered: `scripts` when the scripting package is installed. Default none. */
  installed?: AgentCompositionFeature[];
  /** The channels in which the application's switch has each feature on. Default none: off, as configuration is. */
  on?: Partial<Record<AgentCompositionFeature, AgentCompositionChannel[]>>;
}

export interface NhAssistantMockAdminAgent extends AdminAgentInput {
  source: 'code' | 'admin';
  /**
   * The skills of a code agent, by id and description; they start active, in shadow with `shadow`
   * and off with `startsOff`, as `StartsOff()` in code. `resultSchema` is the JSON Schema the server
   * generates from `ResultSchema<TResult>()` (AO-11), which the administration shows read-only.
   */
  skills?: { skillId: string; description: string; shadow?: boolean; startsOff?: boolean; resultSchema?: string }[];
  /**
   * The live agent this code agent is a shadow variant of, as `ShadowOf` in code. A data variant is
   * created with `POST admin/agents` and `shadowOf` instead.
   */
  shadowOf?: string | null;
  /** The agent starts in shadow, as with `Shadow()` in code. */
  shadow?: boolean;
  /** The technical account in code, as with `ServiceAccount(actorId)`. */
  serviceAccount?: string;
  /**
   * The routes that the consultations of a code agent allow, with the subject types whose
   * consultation allows each, as `AllowConsultation` in code, such as
   * `{ 'asker-decides': ['project'], 'subject-asker-rights': ['project'] }`; a route without types is
   * not allowed. Without it nobody can consult the agent and its state has no `consultationRoutes`.
   */
  consultations?: Partial<Record<NhAssistantConsultationRoute, string[]>>;
  /**
   * The descriptions of a code agent's consultations in code, by subject type, as `Description` in
   * `AllowConsultation`. A type listed here and in no route of `consultations` is a consultation in
   * code that only answers.
   */
  consultationDescriptions?: Record<string, string>;
  /**
   * The tool selections of a code agent's consultations in code, by subject type, as `Tools` in
   * `AllowConsultation`; a type without one offers every tool of the agent.
   */
  consultationTools?: Record<string, string[]>;
  /**
   * The ceiling of a code agent that administrators may make consultable as data, as
   * `ConsultableAsData` in code; it applies together with the scenario's `consultationsAsData`. `{}`
   * allows answers only, as `ConsultableAsData()` without a configuration does. Without it a code
   * agent gets no consultations as data.
   */
  consultableAsData?: NhAssistantMockConsultationCeiling;
  /**
   * The consultations defined as data the agent starts with, as administrators saved them. The mock
   * saves them through its own endpoint after the agent's run configuration, so each is checked as an
   * administrator's save is; a consultation the mock refuses fails the scenario at once.
   */
  dataConsultations?: NhAssistantMockDataConsultation[];
  /**
   * Whether a code agent says what it works on, as with `WorksOn`; by default it does when the
   * scenario gives `worksOnSubjectTypes`, `worksOnAllSubjects` or `worksOnApplication`.
   */
  worksOnDeclared?: boolean;
  /** The object types the agent is known to work on, shown as a hint next to "All objects". */
  knownSubjectTypes?: string[];
  /**
   * A code agent that works in people's chats only (`ChatOnly()`): it works on no subject, so the
   * mock refuses its starts, its shadow mode and lists it on no object's page, as the server does.
   */
  chatOnly?: boolean;
  /**
   * The object types people may chat with a chat-only agent about (`ChatsAbout()`): `GET agents` with a
   * subject of such a type lists it and a new chat may name one, while it keeps working on no subject.
   */
  chatsAbout?: string[];
  /**
   * A code agent offered only for chats about a subject it works on (`RequireChatSubject()`): the status
   * and `GET agents` leave it out, `GET agents?subjectType=&subjectId=` lists it for a subject it works
   * on, and a new chat with it that names no subject answers `assistant-subject-required`, as the server
   * does.
   */
  requireChatSubject?: boolean;
  /**
   * How a code agent runs, as its code says (`codeRunSettings` of its run configuration). By default
   * it answers to its `serviceAccount` when it has one and to itself otherwise, with the platform's
   * approval policy and the model.
   */
  codeRunSettings?: Partial<CodeRunSettings>;
  /**
   * The run configuration an agent created in the administration starts with, as administrators saved
   * it: its run settings, skills and triggers defined as data. Without it such an agent has none and
   * the administration offers the guided setup.
   */
  runConfiguration?: NhAssistantMockRunConfigurationPreset;
  /**
   * The hand-offs a code agent accepts in code, as `AcceptHandOffs`; they cannot change in the
   * administration, and a hand-off as data about the same type is refused.
   */
  codeHandOffs?: NhAssistantMockCodeHandOff[];
}

/** A hand-off a code agent of the scenario accepts in code. */
export interface NhAssistantMockCodeHandOff {
  subjectType: string;
  sources: string[];
  description?: string;
  notifySource?: boolean;
  /** 5 by default, as in code. */
  maxPerSubjectPerDay?: number;
}

/**
 * The ceiling in code of hand-offs defined as data, as `UseHandOffsAsData`: per subject type the
 * agents that may accept them as data and the agents that may hand off, and the highest daily limit
 * (100 by default).
 */
export interface NhAssistantMockHandOffCeiling {
  rules: NhAssistantMockHandOffRule[];
  maxPerSubjectPerDay?: number;
}

/** One connection of the ceiling, as `Allow(subjectType, rule => rule.To(...).From(...))`. */
export interface NhAssistantMockHandOffRule {
  subjectType: string;
  to?: string[];
  toAgentsCreatedInAdministration?: boolean;
  from?: string[];
  fromAgentsCreatedInAdministration?: boolean;
}

/**
 * The ceiling in code of shadow variants created as data, as `UseShadowVariantsAsData`: the live agents
 * in code that may get them, whether agents created in the administration may too, and how many each
 * (3 by default).
 */
export interface NhAssistantMockShadowVariantCeiling {
  of?: string[];
  ofAgentsCreatedInAdministration?: boolean;
  maxPerAgent?: number;
}

/**
 * A ceiling in code of consultations defined as data, as `NhAssistantConsultationCeilingBuilder`
 * configures one: the routes data may use (none by default, which allows answers only), whether data
 * may generate request tools and offer them to MCP clients (both off by default), and the highest
 * limits (by default the bounds of `AllowConsultation`: 32 tool calls, 600 seconds, 32,000
 * characters and 200 messages).
 */
export interface NhAssistantMockConsultationCeiling {
  routes?: NhAssistantConsultationRoute[];
  allowRequests?: boolean;
  allowMcp?: boolean;
  maxToolCalls?: number;
  maxTimeoutSeconds?: number;
  maxAnswerChars?: number;
  maxHistoryMessages?: number;
  /** Every new consultation defined as data starts off until an administrator switches it on (`StartOff()`). */
  startsOff?: boolean;
  /** Request runs also post their answer into the chat the request was made in (`AnswerRequests(...)`). */
  answerRequestsInAskingConversation?: boolean;
}

/** A consultation defined as data an agent of the scenario starts with. */
export interface NhAssistantMockDataConsultation extends DataConsultationRequest {
  subjectType: string;
}

/**
 * The run configuration as data an agent created in the administration starts with. The mock saves it
 * through its own endpoints in order (the run settings, then each skill, then each trigger), so every
 * part is checked as an administrator's save is, against the scenario's run catalog and accounts; a
 * part the mock refuses fails the scenario at once, like a startup check. Skills and triggers start in
 * shadow, as saved ones do, unless `shadow` is `false`.
 */
export interface NhAssistantMockRunConfigurationPreset {
  runSettings: AgentRunSettingsRequest;
  skills?: NhAssistantMockDataSkill[];
  triggers?: NhAssistantMockDataTrigger[];
}

/** A skill defined as data of a preset run configuration. */
export interface NhAssistantMockDataSkill extends DataSkillRequest {
  skillId: string;
  /** Default `true`, as for a saved skill; `false` puts it live. */
  shadow?: boolean;
}

/** A trigger defined as data of a preset run configuration. */
export interface NhAssistantMockDataTrigger extends DataTriggerRequest {
  triggerId: string;
  /** Default `true`, as for a saved trigger; `false` puts it live. */
  shadow?: boolean;
}

/**
 * Administration data of the mock. Hosts without an admin scenario still get working
 * `admin/*` endpoints with code agents derived from `agents` and an empty context.
 */
export interface NhAssistantMockAdminScenario {
  /** Default `true`. Without it `admin/*` answers `403`. */
  canAdminister?: boolean;
  context?: string;
  /**
   * The limits of agent work in effect on the server (AO-6), as `ConfigureLimits` and
   * `NewHeap:AI:Assistant:Limits` set them; what it leaves out has today's value
   * (`NH_ASSISTANT_DEFAULT_LIMITS`). The run catalog and every rule script return them, and the rule
   * scripts check the script length, the writes per run, the subjects of a dry run and the shadow runs
   * kept against them.
   */
  limits?: Partial<AssistantLimitsInEffect>;
  /**
   * The application's default preferences, stored as version 1 as `UseDefaultPreferences` seeds them.
   * Without it the application has none until an administrator saves them (`admin/default-preferences`).
   */
  defaultPreferences?: AssistantPreferenceDefaults;
  /** Tool catalog for the selector picker. Enabled MCP tools are added automatically. */
  tools?: ToolCatalogEntry[];
  agents?: NhAssistantMockAdminAgent[];
  mcpServers?: NhAssistantMockMcpServer[];
  /**
   * Authentication modes the application registered in code (`AddMcpCredentialProvider`), which
   * `GET admin/mcp-auth-modes` lists and servers may use. Default none.
   */
  mcpAuthModes?: McpCustomAuthMode[];
  /** Policies the host knows; `requiredPolicy` must be one of them. Default: any value. */
  policies?: string[];
  /** Hosts that may receive the user's token (`forward-user-token`). Default: none. */
  forwardUserTokenHosts?: string[];
  /** Secret references that name an available secret. Default: every `config:` reference. */
  secretReferences?: string[];
  /** Client certificate names the host configured. Default: none. */
  clientCertificates?: string[];
  /** The caller's consent to background use of personal servers (`mcp-connections`). Default: none. */
  mcpConnections?: { serverId: string; allowBackgroundUse: boolean }[];
  /**
   * What the mock authorization window answers to an MCP authorization: the person approves
   * (default), denies, or closes the window. `NhAssistantMockBackend.setMcpAuthorizationOutcome`
   * changes it.
   */
  mcpAuthorization?: 'approve' | 'deny' | 'cancel';
  /** Discovery results per server host, over the mock's defaults (`https://auth.<host>`, PKCE, dynamic registration). */
  mcpDiscovery?: Record<string, Partial<McpDiscovery>>;
  /** Origins an authorization may return to in redirect mode. Default: any. */
  mcpReturnOrigins?: string[];
  /**
   * The building blocks in code that run configuration as data names. Default: none, with
   * `policies` as the approval policies. `divisions: true` lets agents created in the
   * administration work per division, as an application that lists its divisions does.
   * `mayChangeAgentRights: false` plays a person without the agent rights policy (`UseAgentRightsPolicy`), whose
   * changes of an agent's rights the mock refuses as the server does; `setMayChangeAgentRights` switches it.
   */
  runCatalog?: Partial<RunCatalog>;
  /**
   * The entries of agent metadata the application registers in code with `AddAgentMetadata`, which
   * the run catalog lists as `agentMetadata`; the scenario's agents give their values in
   * `metadata`, in code for an agent in code and stored for an agent created as data. Default none.
   */
  agentMetadata?: NhAssistantMockAgentMetadataEntry[];
  /**
   * Lets administrators define consultations as data within this ceiling, as `UseConsultationsAsData`
   * in code: agents created in the administration with run settings get it, and code agents with
   * `consultableAsData` get it together with their own. The run catalog reports it as
   * `consultationCeiling`. Without it consultations exist in code only.
   */
  consultationsAsData?: NhAssistantMockConsultationCeiling;
  /**
   * Lets administrators define hand-offs as data within this ceiling, as `UseHandOffsAsData` in code.
   * Without it hand-offs exist in code only.
   */
  handOffsAsData?: NhAssistantMockHandOffCeiling;
  /**
   * Lets administrators create shadow variants as data within this ceiling, as
   * `UseShadowVariantsAsData` in code. Without it shadow variants exist in code only.
   */
  shadowVariantsAsData?: NhAssistantMockShadowVariantCeiling;
  /**
   * Lets administrators switch compositions and scripts on for agents created in the administration
   * within this ceiling, as `UseCompositionsAsData` in code; the run catalog reports it as
   * `compositionCeiling`. Without it such agents never get them (`compositions: not-allowed`).
   */
  compositionsAsData?: CompositionCeiling;
  /**
   * Lets administrators define webhook triggers as data within this ceiling, as `UseWebhookTriggersAsData`
   * in code (AO-10); the run catalog reports it as `webhookTriggers`. A new webhook gets a secret that
   * `POST .../webhook-secret` gives out once and `.../webhook-secret/rotate` replaces. Without it data
   * triggers are events and schedules only (`assistant-webhook-triggers-not-allowed`).
   */
  webhookTriggersAsData?: WebhookTriggerCeiling;
  /**
   * The public address of the assistant's endpoints the server has (`NewHeap:AI:Assistant:PublicBaseUrl`, AO-25),
   * such as `https://api.example.com/api/assistant`: the mock then names every webhook trigger's full address below it
   * (`webhook.address` of a data trigger and of its secret, `webhookAddress` of the view "Schedule"). Without it
   * the mock names the path only, as a server without the setting does.
   */
  publicBaseUrl?: string;
  /**
   * What the assistant does with compositions and the script tool, for
   * `GET admin/agents/{id}/compositions`. Agents in code allow them with `compositions` and `scripts`
   * in their scenario. Default: no tool of either feature is registered.
   */
  compositions?: NhAssistantMockCompositions;
  /**
   * The data classifications each model profile and its fallbacks permit together, by profile name.
   * An agent or skill whose classification its profile does not permit is saved with the warning
   * `classification-not-permitted`, as on the server. A profile that is not listed permits every
   * classification. Default: none.
   */
  profileClassifications?: Record<string, AssistantDataClassification[]>;
  /**
   * Triggers in code, per agent; they cannot change in the administration. `subjectType` is the type
   * a trigger names up front, `nh-system` for a schedule for the whole application.
   */
  codeTriggers?: {
    agentId: string;
    triggerId: string;
    source: 'event' | 'schedule' | 'webhook';
    skillId?: string | null;
    subjectType?: string | null;
  }[];
  /**
   * The accounts `GET admin/accounts` finds, as the application's `INhActorSearch` would. With
   * accounts, run settings accept only these technical accounts; without, the account search is
   * unavailable and any id that does not start with `unknown` is accepted.
   */
  accounts?: AssistantAccount[];
  /**
   * The application's text assets for instructions, as its `INhAiTextAssetSource` supplies them
   * (`UseTextAssetSource`): the run catalog reports `instructionAssets`, `GET admin/instruction-assets`
   * lists them, and skills and agents created in the administration may name one instead of inline
   * instructions. Without it the application offers none. Change them afterwards with
   * `NhAssistantMockBackend.setInstructionAsset` and `removeInstructionAsset`.
   */
  instructionAssets?: NhAssistantMockInstructionAsset[];
  /**
   * Agent packages the host imported before the mock starts, in order, as `POST
   * admin/agent-packages/import` imports them after the scenario's agents and run configurations:
   * their parts are linked and the parts they lock show read-only. A package the import refuses fails
   * the scenario at once.
   */
  agentPackages?: NhAssistantMockAgentPackage[];
  /**
   * The alert kinds the application registers, as `GET admin/alert-kinds` shows them with their
   * numbers (FB87 phase 2); `PUT admin/alert-kinds/{id}` changes their settings within
   * `administratorMayChange`. Default: an example of a deadline kind in a morning digest, a required
   * kind delivered at once and a kind whose code allows no change, with numbers and a shadow agent.
   */
  alertKinds?: AdminAlertKind[];
  /**
   * The alert kinds the mock's agents list whose code lets their model raise them (FB87-9), per agent id,
   * as `GET admin/agents/{id}/alert-model` shows them; `PUT admin/agents/{id}/alert-kinds/{kindId}/model`
   * switches them off, to shadow and from shadow live, as the server does. The `mode`, `version` and who
   * switched it start as given, off by default. An agent without an entry lists no kinds.
   */
  alertModel?: Record<string, NhAssistantMockAlertModelKind[]>;
  /**
   * The code's ceiling of rule scripts (RB-1 to RB-6), as `UseRuleScriptsAsData` sets it: the agents that may
   * have rule scripts, what a version may write and what their scripts see, with versions that exist before the
   * mock starts. `admin/agents/{id}/rule-script` and its skills' routes then keep versions as the server does. An
   * agent without an entry answers `allowed: false`. Default: no agent has rule scripts.
   */
  ruleScripts?: NhAssistantMockRuleScriptCeiling;
  /**
   * Running without approval (AO-1, AO-2, AO-5): the application's setting in effect, which caps every
   * switch of `admin/agents/{id}/without-approval` as the server does, and switches that exist before the mock
   * starts. Default: everything allowed, no daily maximum, no fallback and no switch.
   */
  withoutApproval?: NhAssistantMockWithoutApprovalSetup;
  /**
   * What `GET admin/schedule` lists before its filters (AO-12, "Schedule"): the triggers with their next ticks
   * and last runs, and what the host says about its schedules and agent work. Default: a fixed example over the
   * mock's first two agents, independent of the run configuration's triggers, with next ticks counted from the
   * mock's clock.
   */
  schedule?: NhAssistantMockSchedule;
  /**
   * HTTP connections (AO-8), as an application with `AddHttpConnections` has them: what the code and the
   * configuration allow and the connections that exist before the mock starts. `admin/http-connections` then
   * keeps connections as the server does. Without it every route answers `404`, as a server without HTTP
   * connections, and the administration leaves their section out.
   */
  httpConnections?: NhAssistantMockHttpConnectionSetup;
  /**
   * Subject sets composed in the administration (AO-9): the gateway resources code declares as sources, the
   * sets that exist before the mock starts and, per source, the objects a preview reads. `admin/subject-sets`
   * then keeps sets with their versions as the server does, and the run catalog lists the sets in effect.
   * Without it there is no source and no set, as on a server whose code declares none.
   */
  subjectSets?: NhAssistantMockSubjectSetSetup;
}

/** Subject sets composed in the administration in the mock (AO-9). */
export interface NhAssistantMockSubjectSetSetup {
  /** The sources code declares, by resource name; the rest of each source takes the server's defaults. */
  sources: (Pick<SubjectSource, 'name' | 'subjectType'> & Partial<SubjectSource>)[];
  /** Sets that exist before the mock starts, each as its version 1. */
  sets?: (Pick<SubjectSet, 'name' | 'description' | 'source'> & Partial<Pick<SubjectSet, 'filters' | 'orderBy' | 'maxSubjectsPerTick'>>)[];
  /** The objects the administrator may read, per source, as the gateway lists them; a preview filters and orders them. */
  objects?: Record<string, Record<string, unknown>[]>;
}

/** HTTP connections in the mock (AO-8). */
export interface NhAssistantMockHttpConnectionSetup {
  /** What the code and the configuration allow; the server's defaults for the rest, with no allowed host. */
  settings?: Partial<HttpConnectionSettings>;
  /** Connections that exist before the mock starts. */
  connections?: (Pick<HttpConnection, 'id' | 'displayName' | 'url' | 'authMode'> & Partial<HttpConnection>)[];
  /** What a test of a connection reports, by id; `ok` with status 200 by default. */
  testOutcomes?: Record<string, HttpConnectionTestResult>;
  /**
   * The hosts the application's host source names (AO-24), allowed next to the settings' `allowedHosts`; given, the
   * settings say `hostSource: true`.
   */
  sourceHosts?: string[];
}

/** Running without approval in the mock. */
export interface NhAssistantMockWithoutApprovalSetup {
  /**
   * The application's setting in effect: `mode` `off` (every switch reads as off), `shadow-only` (a live
   * switch reads as shadow) or `allowed`, with the application's daily maximum and fallback, and `loweredBy`, the
   * layer that lowered it (AO-24): `code`, `configuration` (the default below `allowed`) or the name of the
   * application's own source.
   */
  setting?: Partial<WithoutApprovalSetting>;
  /** The agents, by id, whose live rule scripts and code rules may run without approval. */
  rules?: Record<string, { ruleScripts?: boolean; rules?: boolean }>;
  /** Switches set before the mock starts, each as its first version. */
  switches?: NhAssistantMockWithoutApprovalSwitch[];
  /**
   * The tools, by id, whose proposals the mock's current user may not approve themselves (AO-19): putting their
   * switch in shadow, keeping it live or putting it live answers `403 assistant-without-approval-not-approver`;
   * switching off and lowering from live to shadow stay open. Default: none, the user approves every tool.
   */
  notApproverOf?: string[];
  /**
   * What `GET admin/without-approval/report` lists before its filters (AO-12, "Ran on its own"); a part left
   * out lists nothing. Default: a fixed example over the first agent, with runs on the last three days and a
   * switch that fell back to shadow.
   */
  report?: NhAssistantMockWithoutApprovalReport;
}

/**
 * What starts the agents when in the mock (AO-12, "Schedule"), which `GET admin/schedule` narrows to its filters
 * and orders as the server does: schedules first by their next tick, then the other sources by agent and id.
 */
export interface NhAssistantMockSchedule {
  /** The triggers; none when left out. */
  triggers?: ScheduleTrigger[];
  /** Whether the host runs the schedules; `true` by default. */
  runsSchedules?: boolean;
  /** Whether agents work on the host; `true` by default. */
  agentWork?: boolean;
  /** How many triggers defined as data are out of effect; 0 by default. */
  outOfEffect?: number;
}

/** What ran without approval in the mock, which `GET admin/without-approval/report` narrows to its filters. */
export interface NhAssistantMockWithoutApprovalReport {
  days?: WithoutApprovalReportDay[];
  runs?: WithoutApprovalReportRun[];
  switches?: WithoutApprovalReportSwitch[];
  fallbacks?: WithoutApprovalFallback[];
  /** The history of the switches (AO-30), narrowed to the period by `changedAt`. */
  changes?: WithoutApprovalSwitchChange[];
}

/** A switch of the mock set before it starts. */
export interface NhAssistantMockWithoutApprovalSwitch {
  agentId: string;
  toolId: string;
  /** The mode it was set to. */
  mode: WithoutApprovalMode;
  /** The administrator's daily maximum. */
  maxRunsPerDay?: number | null;
  /** The runs without approval today. */
  runsToday?: number;
  /** Another rule script went live since it was put live: a live switch reads as shadow. */
  scriptChanged?: boolean;
  /** The platform set it itself, such as `repeated-failures` after a fallback to shadow. */
  reasonCode?: WithoutApprovalReasonCode | null;
  /** The application executes the tool; `applies` false when its declaration does not allow a switch. */
  executedByApplication?: boolean;
  applies?: boolean;
  changedBy?: string;
  reason?: string | null;
}

/** A kind an agent of the mock lists whose code lets its model raise it. */
export type NhAssistantMockAlertModelKind = Pick<AlertModelSwitch, 'kindId' | 'description' | 'parameters'> & Partial<AlertModelSwitch>;

/** The code's ceiling of rule scripts in the mock, as `UseRuleScriptsAsData` sets it. */
export interface NhAssistantMockRuleScriptCeiling {
  /** Another administrator than a version's author sets it live (`RequireFourEyes`); nobody saves straight live. */
  requireFourEyes?: boolean;
  /**
   * A rule script an agent package brings arrives as the candidate instead of going live (`ImportAsCandidate`,
   * AO-18); under `requireFourEyes` it does so too.
   */
  importAsCandidate?: boolean;
  /** The agents that may have rule scripts, by id (`ForAgent`). */
  agents: Record<string, NhAssistantMockRuleScriptAgent>;
}

/** What the ceiling allows one agent's rule scripts, and what they see. */
export interface NhAssistantMockRuleScriptAgent {
  /** The writing tools a version may opt in to, by tool id (`AllowWrites`). Default none. */
  writes?: string[];
  /** The most writes one run makes (`MaxWritesPerRun`). Default 1. */
  maxWritesPerRun?: number;
  /** The destructive tools among `writes` that may run in a script (`AllowDestructive`). Default none. */
  destructive?: string[];
  /** The tools the agent's rules may use, as the catalog lists them. */
  tools?: NhAssistantMockRuleScriptTool[];
  /** The alert kinds the agent lists with `Alerts(...)`. */
  alertKinds?: string[];
  /**
   * The JSON Schema of the working memory of an agent in code (`Memory<TMemory>`), which `memory` follows
   * (AO-7); an agent created in the administration takes the schema of its run settings. Default none.
   */
  memorySchema?: string | null;
  /** The version of `memorySchema`. Default 1. */
  memorySchemaVersion?: number;
  /** The code rule of the agent's own rules, by its handler's name, which a live version takes the place of. */
  codeRule?: string | null;
  /** The code rule of each skill, by skill id. */
  skillCodeRules?: Record<string, string | null>;
  /** Versions saved before the mock starts, oldest first, through the same rules as a save. */
  versions?: NhAssistantMockRuleScriptVersion[];
}

/** A tool a rule script of the mock sees. */
export interface NhAssistantMockRuleScriptTool {
  /** The function name, the property of `tools`. */
  name: string;
  toolId: string;
  /** Whether it changes something. Default `false`. */
  write?: boolean;
  destructive?: boolean;
  /** Its TypeScript-style declaration; by default a generic one. */
  signature?: string;
  /** For a write, whether it needs approval, so a dry run records it as `would-propose`. Default `true`. */
  needsApproval?: boolean;
}

/** A version of a rule script that exists before the mock starts. */
export interface NhAssistantMockRuleScriptVersion {
  /** The skill whose rules it is; `null` or missing for the agent's own rules. */
  skillId?: string | null;
  script: string;
  writes?: string[];
  status: 'live' | 'candidate';
  /** For a candidate: whether it runs in shadow. */
  shadow?: boolean;
  /** Who wrote it. Default `current-user`, the signed-in administrator, whom four eyes refuses. */
  authorActorId?: string;
  /** The agent that wrote it for the person, such as the agent builder. */
  authorAgentId?: string | null;
  reason?: string | null;
  createdAt?: string;
  /** The subjects of the shadow runs it made, one run each, newest last. */
  shadowRunsOn?: { type: string; id: string }[];
}

/** An agent package the mock's host imported, with the options of its import. */
export interface NhAssistantMockAgentPackage {
  package: AgentPackage;
  /** The technical account per agent whose run settings answer to one. */
  serviceAccounts?: Record<string, string>;
}

/** One version of a text asset of the mock's application. */
export interface NhAssistantMockInstructionAsset {
  assetId: string;
  version: number;
  content: string;
  /** The asset that replaces it, when the application deprecated it. */
  replacedByAssetId?: string;
  deprecatedAt?: string;
}

/** A person in the simulated organization. */
export interface NhAssistantMockPerson {
  actorId: string;
  displayName: string;
  /** Short distinguishing text the directory shows, such as a department. */
  detail?: string;
}

/**
 * Sharing, live updates and notifications of the mock. The mock always offers invitation links
 * and live updates; with `directory` it also offers direct invitations.
 */
export interface NhAssistantMockCollaboration {
  /** The signed-in user. Default `{ actorId: 'mock-user', displayName: 'You' }`. */
  currentUser?: NhAssistantMockPerson;
  /** Colleagues the directory finds; enables direct invitations. */
  directory?: NhAssistantMockPerson[];
  /** Default 20. */
  maxParticipants?: number;
  /**
   * The server has Web Push configured: the status says so and `GET notifications` answers
   * `pushAvailable` with a key, while registering a browser still answers `assistant-push-unavailable`.
   * Default `false`.
   */
  push?: boolean;
}

/** A subject of a mock subject type, as the application's resolver describes it. */
export interface NhAssistantMockSubject {
  id: string;
  displayName: string;
  /** Default `global`. */
  scopeKey?: string;
  divisionId?: string | null;
  /** Whether the signed-in user may read the subject; others never find it. Default `true`. */
  readable?: boolean;
  /** The signed-in user's role on a readable subject. Default `participant`, who may run its agents. */
  role?: 'reader' | 'participant' | 'approver';
}

/**
 * A division the application lists, for agents that work on the whole application per division:
 * the run catalog then reports divisions only when `admin.runCatalog.divisions` says so.
 */
export interface NhAssistantMockDivision {
  /** The division's id, a GUID; its subject of the whole application is `nh-system/division-{id:N}`. */
  id: string;
  name: string;
  /** Whether the signed-in user works in the division. Default `true`. */
  readable?: boolean;
}

/**
 * What a run of an agent started by hand does in the mock, which runs no agents: it ends at once with
 * this status and result, leaving this many open proposals. The agent's state decides first, as on
 * the server: a stopped agent or one disabled in code is refused (`409`), and a paused agent answers
 * `waiting` with `assistant-agent-paused`.
 */
export interface NhAssistantMockRunNow {
  /** Default `completed`. */
  status?: AgentRunStatus;
  /** The run's result; default none. */
  result?: string | null;
  /**
   * The run's result per culture (`en`, `nl-NL`), as a run whose rules wrote it per culture keeps it:
   * a reader gets the one of the request's language (exact, then the language), `result` otherwise.
   */
  results?: Readonly<Record<string, string>>;
  /** The open proposals the run leaves on its subject. Default 0. */
  proposals?: number;
  /**
   * The receipt's outcome. Default `started`. `ignored` and `deferred` record no run; `waiting` records
   * none either and names `assistant-skill-paused`, as for a paused skill.
   */
  outcome?: AgentTriggerReceipt['outcome'];
  /**
   * The runs by hand the agent may make per object in a day; a start beyond it answers
   * `409 assistant-trigger-rate-limited`. Default no limit.
   */
  dailyLimit?: number;
}

/**
 * A run that happened before the first request, for the run histories (`GET runs`, the
 * administration's runs view) and `GET runs/{id}`. The mock shows it to the caller as the server
 * would: on an object the caller reads, for the whole application when the caller passes the agent's
 * view policy, by default its required policy; administrators see every run of an agent.
 */
export interface NhAssistantMockRun {
  /** Default a generated id. */
  id?: string;
  agentId: string;
  /** An object type of `subjectTypes`, or `nh-system` for the whole application. */
  subjectType: string;
  /** The object's id, or `global` (or `division-…`) for the whole application. */
  subjectId: string;
  /** The object's name; default the name `subjectTypes` gives it, or the id. */
  subjectDisplayName?: string;
  /** Default `completed`. */
  status?: AgentRunStatus;
  /** Why a `failed` run failed, such as `assistant-trigger-rolled-back`. Default `assistant-turn-failed`. */
  failureCode?: string;
  /** Default `manual`. */
  triggerId?: string;
  /** The run's answer as Markdown, model output; default none. */
  result?: string | null;
  /**
   * The run's result per culture (`en`, `nl-NL`), as a run whose rules wrote it per culture keeps it:
   * a reader gets the one of the request's language (exact, then the language), `result` otherwise.
   */
  results?: Readonly<Record<string, string>>;
  /** When the run was queued, ISO 8601; default now. */
  createdAt?: string;
  /** How long the run took. Default 30. */
  durationSeconds?: number;
  /** Default 0. */
  proposalCount?: number;
  /** Default 0. */
  toolCalls?: number;
  /** Default 0. */
  tokens?: number;
  /** The run worked in the agent's shadow thread. Default `false`. */
  shadow?: boolean;
  /** The personal MCP servers the run left out, as the server records them. Default none. */
  mcpConnectionSkips?: AgentRunMcpSkip[];
  /** The last plan the run's agent kept (`run.KeepPlan()`), as `GET runs/{id}` returns it. Default none. */
  plan?: AgentPlan;
  /**
   * The typed result the run ended with in a skill with a result schema (AO-11), as JSON, as `GET runs/{id}`
   * returns it. Default none.
   */
  resultJson?: string;
  /**
   * Why the run's typed result did not fit its skill's result schema (AO-16), the place first, as `GET runs/{id}`
   * returns it with a run that failed with `assistant-run-result-invalid`. Default none.
   */
  resultProblem?: string;
}

/**
 * A subject type the application registered with `AddSubjectType`, with its names per language, the
 * entity it stands for, its link template and the subjects people can find. The mock checks it as
 * the server checks the registration at startup: a dash-case id outside the reserved `nh-` prefix,
 * names of 1 to 100 characters with one in the fallback language, and one `{id}` in the link.
 */
export interface NhAssistantMockSubjectType {
  id: string;
  /** Names per culture name, such as `{ en: 'Project', nl: 'Project' }`; without, people see the id. */
  names?: Record<string, string>;
  pluralNames?: Record<string, string>;
  /** Default `en`. */
  fallbackLanguage?: string;
  entityType?: string | null;
  entityTypeFull?: string | null;
  /** Link template with exactly one `{id}`, such as `/projects/{id}`. */
  link?: string | null;
  subjects?: NhAssistantMockSubject[];
  /** Whether `GET subjects/{type}/search` finds the subjects by name. Default: when the type has subjects. */
  searchable?: boolean;
}

/**
 * A group of agents the application registers in code, checked as the server checks it at startup:
 * a dash-case id of at most 64 characters, a name of 1 to 100 characters per language with one in the
 * fallback language, and optional descriptions of at most 300 characters the same way.
 */
export interface NhAssistantMockAgentGroup {
  id: string;
  /** Names per culture name, such as `{ en: 'Project management', nl: 'Projectbeheer' }`. */
  names: Record<string, string>;
  descriptions?: Record<string, string>;
  /** Default `en`. */
  fallbackLanguage?: string;
  /**
   * The agents in the group when the mock starts: agents in code join it in code (`InGroup`), agents
   * created as data as an administrator put them there. Administrators' later choices win.
   */
  agentIds?: string[];
}

/** The scenario the mock API plays without a back-end. */
export interface NhAssistantMockScenario {
  /** Default `true`. */
  enabled?: boolean;
  /**
   * Whether agents work on the host (`NewHeap:AI:Assistant:AgentWork`). Default `true`. With `false`,
   * `GET status` and the administration report `agentWork: false`, no agent is `active` and resuming a
   * paused agent or skill answers `409 assistant-agent-work-off`, while people keep chatting.
   * `NhAssistantMockBackend.setAgentWork` switches it.
   */
  agentWork?: boolean;
  limits?: Partial<AssistantStatus['limits']>;
  agents: AgentSummary[];
  /** Conversations that exist before the first request. */
  conversations?: Conversation[];
  /** Tried in order; the first matching turn answers. */
  turns: NhAssistantMockTurn[];
  timing?: NhAssistantMockTiming;
  /**
   * Stored preferences of the caller. Without it the caller chose nothing yet: `GET preferences`
   * then answers the application's defaults (`admin.defaultPreferences`), or default style, informal
   * and normal length.
   */
  preferences?: AssistantPreferences;
  admin?: NhAssistantMockAdminScenario;
  collaboration?: NhAssistantMockCollaboration;
  /**
   * The application's subject types: the run catalog lists them, next to the platform's `nh-system`
   * (the whole application, `isSystem`) that the mock always adds as the server does,
   * `GET subjects/{type}/search` finds their readable subjects and `GET subjects/{type}/{id}/work`
   * names a subject chosen by id, `nh-system/global` included.
   */
  subjectTypes?: NhAssistantMockSubjectType[];
  /**
   * The application's divisions: `GET subjects/nh-system/search` finds those the user works in by
   * name, and the whole application in a division is named after it.
   */
  divisions?: NhAssistantMockDivision[];
  /**
   * The authorization policies the signed-in user passes: agents' required, run and view policies.
   * Default: every policy. Without a run policy an agent runs for the whole application for
   * administrators (`admin.canAdminister`), as the server's administration policy decides.
   */
  callerPolicies?: string[];
  /** What a run by hand does, per agent id; `POST threads/start` and the agents of a subject show it. */
  runNow?: Record<string, NhAssistantMockRunNow>;
  /** Runs that happened before the first request, for the run histories and their results. */
  runs?: NhAssistantMockRun[];
  /**
   * The application's groups of agents (`AddAgentGroup`) with the agents that join them in code: the
   * run catalog lists them, administrators put agents in them and take them out, and `GET boards`
   * shows their boards.
   */
  agentGroups?: NhAssistantMockAgentGroup[];
  /**
   * Proposals the agents left, for example ones a run for the whole application placed at projects:
   * the approval inbox, their thread and their subject's work list them, and people decide them.
   */
  proposals?: NhAssistantMockProposal[];
  /**
   * Consultations of agents by other assistants, as the consulted agent's thread lists them
   * (`GET threads/{id}/consultations`), newest first. Their proposals are those of `proposals` that
   * name them (`consultationId`), counted per route.
   */
  consultations?: NhAssistantMockConsultation[];
  /**
   * The application's own answer to an upload that passed the assistant's checks: `null` stores it,
   * a code refuses it as the server passes the file source's refusal on, for example
   * `'application-virus-found'` as `assistant-file-upload-refused`. People attach files to messages for
   * the agents whose summary in `agents` lists `uploads`; without such an agent the application keeps
   * no files for the assistant. Default: every upload is stored.
   */
  refuseUpload?: (upload: NhAssistantMockUpload) => string | null;
  /**
   * The application's upload scanner (`INhAssistantUploadScanner`), which the server runs after the
   * checks of type, size and signature and before the file source: `'refused'` refuses the upload with
   * `assistant-file-scan-refused`, `'failed'` with `assistant-file-upload-failed`, `null` lets it pass.
   * Default: no scanner, as on a server without one.
   */
  scanUpload?: (upload: NhAssistantMockUpload) => 'refused' | 'failed' | null;
  /**
   * The signed-in person's alerts and their choices per kind (FB87): `GET alerts` lists `items`, the most
   * recently raised first, `GET alerts/summary` counts the unread ones, and `GET notifications` lists `kinds`
   * and `timeZone`. Without it the mock answers as a server without alerts: an empty list and no kinds.
   */
  alerts?: NhAssistantMockAlertScenario;
}

/** The person's alerts and notification choices of the mock (`NhAssistantMockScenario.alerts`). */
export interface NhAssistantMockAlertScenario {
  items?: NhAssistantMockAlert[];
  /** The kinds the person receives, with what each lets them change. */
  kinds?: NotificationAlertKind[];
  /** The person's time zone. Default `Europe/Amsterdam`. */
  timeZone?: string;
  /** The person's mutes of a kind about one object (FB87-11), as dismissing with a mute leaves them. */
  subjectMutes?: NotificationSubjectMute[];
}

/**
 * An alert of the mock: the fields of `Alert` that matter for a scenario, the others filled in. `status`
 * sets the person's state; `updatedAt` orders the list, the most recent first.
 */
export type NhAssistantMockAlert = Pick<Alert, 'id' | 'kindId' | 'urgency' | 'title' | 'subjectType' | 'subjectId'>
  & Partial<Omit<Alert, 'id' | 'kindId' | 'urgency' | 'title' | 'subjectType' | 'subjectId' | 'status'>>
  & { status?: AlertStatus };

/** A consultation of an agent by another assistant, as the consulted agent's thread lists it. */
export interface NhAssistantMockConsultation {
  id: string;
  /** The consulted agent's thread. */
  conversationId: string;
  askerActorId: string;
  askerDisplayName?: string | null;
  askingAgentId?: string | null;
  /** Default `completed`. */
  status?: AgentConsultationStatus;
  /** When it started, an ISO date. Default when the mock started. */
  createdAt?: string;
}

/**
 * A proposal an agent left, as the mock serves it; the mock fills what it leaves out. With
 * `placedBy` a run placed it here from another subject, such as a run for the whole application.
 * With `consultationId` another assistant consulted the agent for `initiatorActorId`, and
 * `consultationRoute` says who decides it: an `asker-decides` proposal waits inline for the person who
 * asked and nobody decides it here (`assistant-consult-asker-decides`); a `subject-agent-rights`
 * proposal runs with the agent's own rights and its asker may not decide it
 * (`assistant-four-eyes-required`).
 */
export interface NhAssistantMockProposal {
  approvalId: string;
  agentId: string;
  subjectType: string;
  subjectId: string;
  subjectDisplayName?: string | null;
  subjectTypeName?: string | null;
  subjectLink?: string | null;
  /** The thread the proposal waits in. Default `{approvalId}-thread`. */
  conversationId?: string;
  runId?: string | null;
  toolId: string;
  presentation?: ApprovalPresentation | null;
  /** Default `pending`. */
  status?: AgentProposalStatus;
  rationale?: string | null;
  placedBy?: AgentProposalOrigin | null;
  /**
   * The subject the proposal's subject belonged to when it was made, such as the project of a task;
   * the grouped inbox groups by it. Default none.
   */
  parent?: AgentProposalParent | null;
  /** The division of the proposal's subject, which the inbox's `divisionId` filter matches. Default none. */
  divisionId?: string | null;
  /** When the proposal was made, an ISO date. Default when the mock started. */
  createdAt?: string;
  /** When the proposal expires, an ISO date. Default three days after it was made. */
  expiresAt?: string;
  /**
   * Whether the signed-in user may decide it. Default `true`. A proposal of the whole application
   * (`nh-system`) exists only for its approvers who pass the agent's view policy, by default its
   * required policy: the administrators in the mock; for anybody else it is not found at all.
   */
  canDecide?: boolean;
  /** Why not, when `canDecide` is `false`. Default `assistant-approval-policy-denied`. */
  reasonCode?: string | null;
  /** The consultation that proposed it. Default none. */
  consultationId?: string | null;
  /** Who decides a consultation's proposal and whose rights run it. Default none. */
  consultationRoute?: NhAssistantConsultationRoute | null;
  /** The person who asked through the consultation, or who started the run. Default none. */
  initiatorActorId?: string | null;
  /**
   * Whose rights execute it. Default `agent`, and `delegated` for a consultation's proposal that runs
   * with the asker's rights.
   */
  grantSource?: AgentGrantSource;
  /**
   * Whether the application executes the proposal's tool (`ExecuteInApplication` on the server).
   * Default `false`. Approved, such a proposal waits as `awaiting-application` until its report is due,
   * four hours later; an `execution-unknown` one is handed to the application again
   * (`POST approvals/{id}/resolve` with `hand-to-application`) instead of running again.
   */
  executedByApplication?: boolean;
  /**
   * When the application's report is due, an ISO date, for a proposal listed as `awaiting-application`
   * or `execution-unknown` that the application executes. Default four hours after it was made.
   */
  executionReportDueAt?: string | null;
  /** The execution's result code, such as `report-overdue`. Default none. */
  executionResultCode?: string | null;
  /**
   * The newer proposal for the same objects that replaced this one, as the server names it for a
   * `withdrawn` proposal and a `shadow-superseded` shadow proposal. Default none.
   */
  supersededByApprovalId?: string | null;
  /**
   * Whether the proposal's tool requires that each of its proposals is decided on its own
   * (`RequireIndividualDecision` on the server). Default `false`. A bulk decision's overview leaves such a
   * proposal out of its set and counts it in `individual`, and deciding several by id refuses it with
   * `assistant-individual-decision-required`.
   */
  requireIndividualDecision?: boolean;
}

/** One request the mock API received, for assertions in tests. */
export interface NhAssistantMockRequest {
  method: string;
  path: string;
  headers: Record<string, string>;
  body: unknown;
}
