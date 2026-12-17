/*
 * Wire models of the NewHeap assistant HTTP API.
 *
 * These interfaces are a literal translation of the assistant API contract. Keep the
 * field names identical to the JSON the server returns (camelCase, ISO-8601 UTC dates,
 * GUID strings for ids).
 */

import type { AgentSubjectRole } from './assistant-agent-run.models';
import type { NotificationAlertKind, NotificationAlertKindChange, NotificationSubjectMute } from './assistant-alert.models';

export interface AssistantStatus {
  enabled: boolean;
  agents: AgentSummary[];
  limits: {
    maxMessageChars: number;
    maxToolCallsPerTurn: number;
  };
  /** True when the caller also passes the admin policy and may use the `admin/*` endpoints. */
  canAdminister: boolean;
  /** Sharing, live update and notification features; missing on servers without them. */
  collaboration?: AssistantCollaboration | null;
  /**
   * Whether agents work on this host (`NewHeap:AI:Assistant:AgentWork`): `false` while agent work is
   * off, when people still chat but no agent works on its own, takes work or is consulted, and while the
   * assistant is disabled. Missing on older servers, where agents work while the assistant is enabled.
   */
  agentWork?: boolean;
  /**
   * Whether people rate the assistant's messages in their chats
   * (`NewHeap:AI:Assistant:MessageFeedback`). Missing on older servers, which take no ratings.
   */
  messageFeedback?: boolean;
}

export interface AssistantCollaboration {
  /** False when the host disables chat sharing. Older servers allow sharing. */
  sharingEnabled?: boolean;
  /** Owners can invite colleagues directly through the application's directory. */
  directory: boolean;
  /** Path of the SignalR hub for live updates, for example `/hub/assistant`; `null` when off. */
  hubPath: string | null;
  /** Web Push notifications are configured on the server. */
  push: boolean;
  /** Maximum participants per conversation, not counting the owner. */
  maxParticipants: number;
  /**
   * The hub accepts authentication refresh (`NewHeap:AI:Assistant:HubAuthenticationRefresh` on ASP.NET
   * Core 11): after `accessTokenChanges` emits, the open connection presents the renewed token instead
   * of closing when its old one expires. Missing on older servers, which do not accept it.
   */
  hubAuthenticationRefresh?: boolean;
}

/** The caller's relation to a conversation. */
export type ConversationRole = 'owner' | 'participant';

export interface AgentSummary {
  id: string;
  version: number;
  displayNameKey: string;
  descriptionKey: string;
  canMutate: boolean;
  /**
   * What people may attach to a message to this agent; `null` or missing when they can attach
   * nothing: the application keeps no files for the assistant, accepts no uploads, or the agent
   * accepts no files.
   */
  uploads?: AgentUploads | null;
}

/** What people may upload with `POST conversations/{id}/files` and attach to one message to an agent. */
export interface AgentUploads {
  /** Lowercase media types, for example `application/pdf`. */
  acceptedMediaTypes: string[];
  /** The largest file in bytes. */
  maxFileBytes: number;
  /** The most files of one message. */
  maxFiles: number;
  /**
   * The file name extensions the application mapped to one of `acceptedMediaTypes`
   * (`NhAssistantUploadOptions.MapExtension` on the server). A file without a usable type takes the
   * type of its extension from them before the platform's table, as on the server, and the file picker
   * offers them. Empty, or missing from an older server, when the application maps none.
   */
  mappedExtensions?: AgentUploadExtension[] | null;
}

/** A file name extension the application mapped to an accepted media type for uploads. */
export interface AgentUploadExtension {
  /** The extension in lowercase with its dot, for example `.dwg`. */
  extension: string;
  /** The accepted media type it names, for example `application/acad`. */
  mediaType: string;
}

/**
 * A file the application keeps, as the upload endpoint returns it and a message names it in
 * `files`. It never carries content.
 */
export interface FileReference {
  id: string;
  name: string;
  mediaType: string;
  size: number;
  /** The application's hash of the content, when it keeps one. */
  hash?: string | null;
}

export interface ConversationSummary {
  id: string;
  agentId: string;
  title: string | null;
  status: ConversationStatus;
  createdAt: string;
  updatedAt: string;
  /** Default `owner` for servers without sharing. */
  role?: ConversationRole;
  /** People the owner shared the conversation with. */
  participantCount?: number;
  /** Sequence of the latest message. */
  lastMessageSequence?: number;
  /** The caller's read position; the conversation is unread while it is lower than `lastMessageSequence`. */
  lastReadSequence?: number;
  /** The owner or participant whose turn runs or waits for approval. */
  activeActorId?: string | null;
  /**
   * The subject a person's chat is about; missing for a chat without one, for an agent thread and on
   * older servers. Everyone who reads or continues the chat needs a role on it now.
   */
  subject?: ConversationSubject | null;
}

/**
 * A subject a person's chat is about, such as the project a person asks about from its page. The server
 * checks the person's role on it on every turn, read and invitation; the chat is the person's, not the
 * agent's thread about the subject.
 */
export interface ConversationSubjectRef {
  /** The registered subject type, for example `project`. */
  subjectType: string;
  /** The subject's id within its type. */
  subjectId: string;
}

/** The subject of a person's chat as the caller sees it. */
export interface ConversationSubject extends ConversationSubjectRef {
  /** The subject's name as its resolver described it when the chat was created. */
  subjectDisplayName: string | null;
  /** The name of the subject type in the caller's language, when the application named it. */
  subjectTypeName?: string | null;
  /** Where the application shows the subject, when the type has a link template. */
  subjectLink?: string | null;
}

export interface Conversation extends ConversationSummary {
  agentVersion: number;
  messages: Message[];
  pendingApproval: ApprovalPart | null;
  /**
   * The question the waiting turn asked with `ask_question` and waits for (`run.AllowQuestions()` on
   * the server); missing when the conversation waits for no question and on older servers.
   */
  pendingQuestion?: QuestionPart | null;
  /**
   * The client tool call the waiting turn handed to the browser of its person and waits for, without
   * its arguments; missing when the conversation waits for none and on older servers.
   */
  pendingClientTool?: ClientToolRequest | null;
  /** The owner followed by the participants; empty while the conversation is not shared. */
  members?: ConversationMember[];
  /** The current invitation-link token; only for the owner. */
  shareToken?: string | null;
  /** The caller's actor id, to recognize the caller's own messages. */
  currentActorId?: string | null;
  /** Default `chat` for servers without agent runs. */
  kind?: ConversationKind;
  /**
   * The subject of an agent thread and the caller's standing in it, including who may decide its
   * open proposals; `null` for a chat.
   */
  thread?: ConversationThread | null;
}

/** `chat` for a conversation people start; `thread` for the durable thread of an agent about one subject. */
export type ConversationKind = 'chat' | 'thread';

/**
 * The subject of an agent thread as the caller sees it. In a thread the subject's approvers decide
 * the agent's proposals, not the author of a turn. The server checks the role on every request.
 */
export interface ConversationThread {
  subjectType: string;
  subjectId: string;
  subjectDisplayName: string | null;
  /** The caller's live role on the subject. */
  role: AgentSubjectRole;
  /** Each open proposal of the thread and whether the caller may decide it now, oldest first. */
  decisions: ConversationThreadDecision[];
  /** The name of the subject type in the caller's language, when the application named it. */
  subjectTypeName?: string | null;
  /** Where the application shows the subject, when the type has a link template. */
  subjectLink?: string | null;
}

/**
 * The caller's right to decide one open proposal of an agent thread, checked like the decision
 * itself: the approval policy, four-eyes and the tool's approve policy.
 */
export interface ConversationThreadDecision {
  approvalId: string;
  /**
   * The run that proposed it; such a proposal is decided with `POST approvals/{id}/decisions`.
   * `null` for a proposal of a person's turn in the thread, decided in the conversation.
   */
  runId: string | null;
  canDecide: boolean;
  /** Why the caller may not decide, for example `assistant-four-eyes-required`; `null` when they may. */
  reasonCode: string | null;
}

export type ConversationStatus = 'idle' | 'running' | 'waiting-for-approval' | 'failed' | 'archived';

/** The owner or a participant of a shared conversation. */
export interface ConversationMember {
  actorId: string;
  /** `null` when the application provides no name. */
  displayName: string | null;
  role: ConversationRole;
  joinedAt: string;
}

export interface Message {
  id: string;
  /** `application` for a message the application posted into the conversation. */
  role: 'user' | 'assistant' | 'tool' | 'application';
  createdAt: string;
  parts: MessagePart[];
  /** Position in the conversation; missing on optimistic messages and old servers. */
  sequence?: number;
  /** The writer of a user message. */
  authorActorId?: string | null;
  /**
   * Who wrote the message: a person or a trigger of an agent for user messages, `rule` for the
   * summary an agent's rules wrote instead of the model, `application` for a message the
   * application posted; missing on old servers.
   */
  authorKind?: MessageAuthorKind | null;
  /** The title, sender, link and trusted flag of a message the application posted; missing for other messages. */
  application?: ApplicationMessageDetails | null;
  /**
   * The skill an agent message of a person's chat worked in at its end (`run.SkillsInChat()` on the
   * server); missing for a message without a skill.
   */
  skillId?: string | null;
  /**
   * Whether the caller may rate the message: an assistant message of a chat whose turn has ended, on
   * a server with message feedback on. Missing on the messages of a running turn and on older servers.
   */
  canGiveFeedback?: boolean;
  /** The caller's own rating of the message; missing when they gave none. */
  feedback?: MessageFeedback | null;
  /**
   * The application's channel a user message came through, such as `team-channel`; missing for a
   * message of the client or a run, and on older servers.
   */
  channel?: string | null;
  /**
   * The name people see of `channel`, as the application named it (`UseChannelThreads` on the
   * server); the thread shows "via" it. Missing for a channel the application did not name.
   */
  channelName?: string | null;
  /**
   * The name of the author the application does not know who wrote the message in its channel
   * (`authorKind` `external`, without `authorActorId`); missing for every other message.
   */
  externalAuthorName?: string | null;
  /**
   * `true` for a message that reached a channel thread without addressing the agent and started no
   * turn; missing otherwise.
   */
  isContext?: boolean | null;
}

/** How a person rated an assistant message. */
export type MessageFeedbackRating = 'up' | 'down';

/** Why an assistant message did not help; a person may add one to a `down` rating. */
export type MessageFeedbackCategory = 'incorrect' | 'incomplete' | 'not-what-i-asked' | 'wrong-action' | 'other';

/** The reasons of a `down` rating in the order people choose them. */
export const NH_ASSISTANT_MESSAGE_FEEDBACK_CATEGORIES: readonly MessageFeedbackCategory[] = [
  'incorrect',
  'incomplete',
  'not-what-i-asked',
  'wrong-action',
  'other'
];

/** Maximum length of the text of a message rating. */
export const NH_ASSISTANT_MAX_MESSAGE_FEEDBACK_TEXT = 1000;

/** One person's rating of an assistant message in a chat. Each person keeps one per message. */
export interface MessageFeedback {
  messageId: string;
  rating: MessageFeedbackRating;
  /** The reason the person chose for a `down` rating; `null` when they chose none. */
  category: MessageFeedbackCategory | null;
  text: string | null;
  createdAt: string;
  updatedAt: string;
}

/**
 * `person` for a message a person wrote; `trigger` for one a trigger wrote into an agent thread;
 * `rule` for an assistant message the agent's rules wrote without a model; `application` for a
 * message the application posted into the conversation; `external` for a message of an author the
 * application does not know, which its channel delivered.
 */
export type MessageAuthorKind = 'person' | 'trigger' | 'rule' | 'application' | 'external';

/**
 * What the application said about a message it posted, besides its text: an optional heading, who in
 * the application posted it, where people continue and whether the assistant follows it. The text is
 * the message's `text` part.
 */
export interface ApplicationMessageDetails {
  title: string | null;
  senderName: string | null;
  link: ApplicationMessageLink | null;
  /**
   * The assistant follows the message as the application's instruction (`Trusted` on the server);
   * `false` for a message the assistant reads as information. The thread labels a trusted message.
   */
  trusted: boolean;
}

/** A path within the application, which the chat opens through the router, or an `https` address. */
export interface ApplicationMessageLink {
  url: string;
  /** The text of the link; the chat shows its own text without one. */
  label: string | null;
}

export type MessagePart = TextPart | ToolCallPart | ApprovalPart | ConnectionRequiredPart | FilePart | QuestionPart | ElicitationPart | PlanPart;

/**
 * `pending` before the agent started a step, `in-progress` for the one it works on (at most one) and
 * `completed` once it finished it.
 */
export type PlanStepStatus = 'pending' | 'in-progress' | 'completed';

/** One step of an agent's plan: plain text of at most 160 characters on one line. */
export interface PlanStep {
  text: string;
  status: PlanStepStatus;
}

/**
 * An agent's plan as it stood after its last update: the steps in order and when it last changed.
 * It is the agent's own statement about its work (model output), shown as plain text and never as
 * markup or as an instruction to the reader.
 */
export interface AgentPlan {
  steps: PlanStep[];
  updatedAt: string;
}

/**
 * The plan the agent kept with `update_plan` (`run.KeepPlan()` on the server) in this message, as it
 * stood after the last update. Each `plan.updated` event replaces it; older servers send none.
 */
export interface PlanPart extends AgentPlan {
  type: 'plan';
}

/**
 * `pending` while the tool call waits; `accepted` once the person answered or said they finished the
 * server's page; `declined`, `cancelled`, or `expired` when nobody answered before the call's wait ended.
 */
export type ElicitationStatus = 'pending' | 'accepted' | 'declined' | 'cancelled' | 'expired';

/** `form`: the person enters values; `url`: the person opens the server's own page themselves. */
export type ElicitationMode = 'form' | 'url';

/** What the person does with a request for input of an MCP server. */
export type ElicitationAction = 'accept' | 'decline' | 'cancel';

/** One value of an `enum` field: what the server receives and what the person reads. */
export interface ElicitationOption {
  value: string;
  label: string;
}

/** One value a form of an MCP server asks for. */
export interface ElicitationField {
  /** The property name the server receives the value under. */
  name: string;
  type: 'string' | 'number' | 'integer' | 'boolean' | 'enum';
  /** The field's label: the server's text. */
  title: string;
  required: boolean;
  description?: string | null;
  minLength?: number | null;
  maxLength?: number | null;
  minimum?: number | null;
  maximum?: number | null;
  /** The values of an `enum` field, in order. */
  options?: ElicitationOption[] | null;
}

/**
 * A request for input of an administrator-connected MCP server whose tool the turn runs (MCP
 * elicitation); the tool call waits for the answer. `message` is the server's own text: show it as the
 * server's, never as the assistant's. Only the addressee answers, with
 * `NhAssistantApiService.answerElicitation`; the answer goes to the server and is never stored. A `url`
 * request is never opened automatically: show its host and let the person open it.
 */
export interface ElicitationPart {
  type: 'elicitation';
  elicitationId: string;
  invocationId: string;
  serverId: string;
  /** The server's display name: who asks and who receives the answer. */
  serverName: string;
  mode: ElicitationMode;
  message: string;
  addresseeActorId: string;
  /** The end of the wait, never later than the tool call's own timeout. */
  expiresAt: string;
  status: ElicitationStatus;
  /** What a form asks for; empty for `url`. */
  fields: ElicitationField[];
  /** The https page of a `url` request. */
  url?: string | null;
  /** The host of `url`, which the person checks before opening it. */
  urlHost?: string | null;
  closedAt?: string | null;
}

/** Body of `POST conversations/{id}/elicitations/{elicitationId}/answer`. */
export interface AnswerElicitationRequest {
  /** For `url`, `accept` says the person finished the server's page. */
  action: ElicitationAction;
  /** The values of an accepted form, by field name; nothing for any other answer. */
  content?: Record<string, string | number | boolean> | null;
}

/**
 * `pending` while the turn waits for the answer; `answered` once the addressee chose; `expired` when
 * nobody answered within the turn's wait limit; `cancelled` when the turn was stopped.
 */
export type QuestionStatus = 'pending' | 'answered' | 'expired' | 'cancelled';

/**
 * A question the agent asked with `ask_question` in a person's chat. Only the addressee answers it,
 * with `NhAssistantApiService.answerQuestion`; the turn waits for the answer as for an approval and
 * continues with it. Everyone else sees it read-only.
 */
export interface QuestionPart {
  type: 'question';
  questionId: string;
  question: string;
  /** Two to six answers, in order; the answer names the index of one. */
  choices: string[];
  /** The person who answers: by default the person whose turn asked. */
  addresseeActorId: string;
  /** After this moment an answer is refused with `assistant-question-expired`. */
  expiresAt: string;
  status: QuestionStatus;
  /** The zero-based index of the chosen answer; only sent once it was answered. */
  answerIndex?: number | null;
  /** When it was answered, expired or cancelled; only sent then. */
  closedAt?: string | null;
}

/** Body of `POST conversations/{id}/questions/{questionId}/answer`. */
export interface AnswerQuestionRequest {
  /** The zero-based index of the chosen answer. */
  choice: number;
  /** The client tools this browser can run for the rest of the turn; see `SendMessageRequest.clientTools`. */
  clientTools?: string[];
}

/**
 * `pending` while the turn waits for the browser of its person; `completed`, `declined`, `unavailable`
 * or `failed` as that browser reported; `expired` when nothing came back within the server's
 * `ClientToolLifetime`; `cancelled` when the turn was stopped.
 */
export type ClientToolStatus = 'pending' | 'completed' | 'declined' | 'unavailable' | 'failed' | 'expired' | 'cancelled';

/**
 * A client tool call (`AddClientTool` on the server): a tool the agent called that runs in the browser
 * of the person whose turn it is, in the application's own interface. The `client-tool.requested` event
 * of that person's own stream carries the `arguments` its handler receives; the conversation and the
 * live updates of everyone else show the waiting call without them.
 */
export interface ClientToolRequest {
  invocationId: string;
  toolId: string;
  /** The person whose browser runs it; nobody else reports its result. */
  actorId: string;
  /** After this moment a result is refused with `assistant-client-tool-expired`. */
  expiresAt: string;
  status: ClientToolStatus;
  /** When its result came, or it expired or was cancelled; only sent then. */
  closedAt?: string | null;
  /** The arguments bound to the tool's input on the server; only on the person's own stream. */
  arguments?: Record<string, unknown> | null;
}

/** What a browser reports after it ran a client tool's handler. */
export type ClientToolReportStatus = 'completed' | 'declined' | 'unavailable' | 'failed';

/** Body of `POST conversations/{id}/client-tools/{invocationId}/result`. */
export interface ClientToolResultRequest {
  status: ClientToolReportStatus;
  /** How it ended in the interface: a dash-case code of at most 40 characters, such as `saved`. */
  outcome?: string | null;
  /** The id of what the person created, at most 64 letters, digits and `-_.:`, when the application returns one. */
  id?: string | null;
  /** Data the tool declares on the server with `Returns<TResult>()`; refused for a tool that declares none. */
  data?: Record<string, unknown> | null;
  /** The client tools this browser can run for the rest of the turn; see `SendMessageRequest.clientTools`. */
  clientTools?: string[];
}

/**
 * A file a person attached to a message: its name, media type and size in bytes, never its content.
 * The application keeps the file; a later turn opens it again with the rights of that turn.
 */
export interface FilePart {
  type: 'file';
  name: string;
  mediaType: string;
  size: number;
}

/**
 * Why a turn asks the person to connect an MCP server: never connected, the connection ended, or
 * the server asked for permissions the connection lacks.
 */
export type ConnectionRequiredReason = 'not-connected' | 'reauthorization-required' | 'insufficient-scope';

/**
 * An MCP server, which each person connects to with their own account, that the person who asked had
 * to connect before the agent could use it. The turn went on without its tools; the card connects
 * the viewer's own account.
 */
export interface ConnectionRequiredPart {
  type: 'connection-required';
  serverId: string;
  displayName: string;
  reason: ConnectionRequiredReason;
}

export interface TextPart {
  type: 'text';
  text: string;
}

/**
 * `awaiting-approval` waits for a person. A call whose agent proposal closed without running ends
 * as `rejected`, as `not-executed` when the proposal expired, was withdrawn or became stale, or as
 * `failed` when its execution failed before it started; its `resultCode` is then
 * `assistant-proposal-<approval status>`, for example `assistant-proposal-expired`. An `ask_question`
 * call waits as `awaiting-answer` for the person it asked.
 */
export type ToolCallStatus = 'running' | 'succeeded' | 'failed' | 'awaiting-approval' | 'awaiting-answer' | 'awaiting-client' | 'rejected' | 'not-executed';

export interface ToolCallPart {
  type: 'tool-call';
  invocationId: string;
  toolId: string;
  toolVersion: number;
  displayName: string;
  status: ToolCallStatus;
  argumentsPreview: string | null;
  resultPreview: string | null;
  resultCode: string | null;
  /**
   * `delegated`, `agent` or `delegated-read` when an agent used rights beyond the caller's own:
   * the initiator's, its own grant, or a person's through a gateway read.
   */
  grantSource?: 'delegated' | 'agent' | 'delegated-read' | 'accountable' | null;
  /** The result came from rights this viewer does not have and is shielded from them. */
  restricted?: boolean;
  /**
   * The application's trusted card of what the call returned, in the reader's language: a title, an
   * optional summary, at most eight fields and an optional link within the application. Only sent for a
   * call the application presents and whose result the reader may see; never the raw result. The chat
   * shows it with the application's renderer for the tool (`provideNhAssistantToolResultRenderers`) or
   * the default `nh-assistant-tool-result-card`.
   */
  resultPresentation?: ToolResultPresentation | null;
}

/**
 * How a presented field changes: it keeps its value (`unchanged`), gets a value where it had none
 * (`added`), gets another value (`changed`) or loses its value (`cleared`).
 */
export type PresentationFieldChange = 'unchanged' | 'added' | 'changed' | 'cleared';

/** A link of a result card to a page of the application: a path within it and the text people read. */
export interface PresentationLink {
  url: string;
  label: string;
}

/** The application's trusted, localized card of what a tool call returned. */
export interface ToolResultPresentation {
  title: string;
  summary: string | null;
  fields: ApprovalPresentationField[];
  link: PresentationLink | null;
}

/**
 * Chat approvals are `pending`, `approved`, `rejected` or `expired`; proposals of agents that run on
 * their own continue through execution (`executing`, `executed`, `execution-failed`,
 * `execution-unknown`, `resolved`, and `awaiting-application` while the application executes the
 * proposal of a tool it declared with `ExecuteInApplication`) or end as `withdrawn`, `stale` or `shadow`;
 * a shadow proposal that a newer one for the same objects replaced is `shadow-superseded`.
 */
export type ApprovalStatus =
  | 'pending'
  | 'approved'
  | 'rejected'
  | 'expired'
  | 'withdrawn'
  | 'stale'
  | 'executing'
  | 'awaiting-application'
  | 'executed'
  | 'execution-failed'
  | 'execution-unknown'
  | 'resolved'
  | 'shadow'
  | 'shadow-superseded';

/**
 * One named fact of an approval or result card. A field of a change also states what it holds now
 * (`currentValue`, empty when it is empty now) and how it changes; `value` is then the proposed
 * value, empty when the change clears it. Both are missing for a plain fact and on older servers.
 */
export interface ApprovalPresentationField {
  label: string;
  value: string;
  currentValue?: string;
  change?: PresentationFieldChange;
}

export interface ApprovalPresentation {
  toolDisplayName: string;
  summary: string;
  fields: ApprovalPresentationField[];
  notice: string | null;
}

/**
 * Why a stale proposal no longer fits: the work was already done another way, what it was based on
 * changed, or it no longer applies.
 */
export type StaleKind = 'already-done' | 'changed' | 'not-applicable';

export interface ApprovalPart {
  type: 'approval';
  approvalId: string;
  proposalId: string;
  proposalHash: string;
  toolId: string;
  summary: string;
  /** Trusted server-side presentation. Missing on old events and when no presenter handled the tool. */
  presentation?: ApprovalPresentation | null;
  argumentsPreview: string;
  targets: string[];
  expiresAt: string;
  status: ApprovalStatus;
  /** Why a stale proposal no longer fits. Only sent for stale proposals; missing on older servers. */
  staleKind?: StaleKind;
  /** The application's explanation of a stale proposal in the reader's language, such as who did the work. */
  staleExplanation?: string;
  /** Why the agent's rules proposed it, in the reader's language. Only sent for rule proposals. */
  rationale?: string;
  /** The newer proposal for the same objects that replaced this withdrawn one. Only sent then. */
  supersededByApprovalId?: string;
  /**
   * The consultation that proposed it, when the conversation's assistant consulted another agent and
   * the person who asked decides that agent's proposal here (`asker-decides`). Approving executes it
   * in the person's own request with their own rights. Missing for the conversation's own proposals.
   */
  consultation?: ApprovalConsultation | null;
  /**
   * The result of the execution, such as the application's code or `report-overdue`. Only sent once the
   * proposal executed or was handed to the application; missing on older servers.
   */
  executionResultCode?: string;
  /** Until when the application's report is due, for a proposal handed to the application. Only sent then. */
  executionReportDueAt?: string;
  /**
   * `true` when the current user may resolve this uncertain execution in the chat (`resolveApproval`):
   * they approved it here, it was handed to the application and its outcome is unknown. Only sent then.
   */
  canResolve?: boolean;
}

/**
 * How the person who approved a proposal in their chat resolves its uncertain hand-off: hand it to the
 * application again, with a new attempt and report deadline, or confirm its outcome without running it.
 */
export type ApprovalResolution = 'hand-to-application' | 'mark-resolved';

/** Body of `POST conversations/{id}/approvals/{approvalId}/resolve`. */
export interface ResolveApprovalRequest {
  action: ApprovalResolution;
  /** Why, at most 500 characters. */
  reason?: string;
}

/**
 * How a consulted agent's proposal is decided and whose rights execute it: `asker-decides`, the person
 * who asked decides it in their own chat and it runs with their own rights; `subject-agent-rights`, the
 * subject's approvers other than the asker decide it and it runs with the agent's own rights;
 * `subject-asker-rights`, the subject's approvers decide it and it runs with the asker's rights.
 */
export type NhAssistantConsultationRoute = 'asker-decides' | 'subject-agent-rights' | 'subject-asker-rights';

/** The routes at the subject a person may leave a consulted agent's proposal for (`decision: 'leave'`). */
export type NhAssistantConsultationLeaveRoute = Exclude<NhAssistantConsultationRoute, 'asker-decides'>;

/** Where a proposal the person who asked decides in their own conversation comes from. */
export interface ApprovalConsultation {
  /** The consultation record in the consulted agent's thread. */
  consultationId: string;
  /** The consulted agent that proposed it. */
  agentId: string;
  subjectType: string;
  subjectId: string;
  /** The subject's name as the consulted agent's thread knows it; `null` when unknown. */
  subjectDisplayName: string | null;
  /**
   * The route at the subject the person may leave the pending proposal for with the decision `leave`;
   * `null` when they can only approve or reject it.
   */
  leaveRoute: NhAssistantConsultationLeaveRoute | null;
  /** The consulted agent's answer, bounded, when the consultation's classification allows a preview. */
  answer: string | null;
  /** The proposal that waits at the subject since the person left this one for its approvers. */
  movedToApprovalId: string | null;
}

/** Response of `GET conversations?page=&itemsPerPage=`. */
export interface ConversationPage {
  items: ConversationSummary[];
  total: number;
}

/** Body of `POST conversations`. */
export interface CreateConversationRequest {
  agentId: string;
  title?: string;
  /** The type of the subject the chat is about, with `subjectId`; both or neither. */
  subjectType?: string;
  /** The id of the subject the chat is about, with `subjectType`. */
  subjectId?: string;
}

/** An entity the user has open, for example `{ type: 'project', id: 'AA09027', label: 'Project AA09027' }`. */
export interface ClientContextEntity {
  /** Dash-case, for example `order-group`. */
  type: string;
  /** At most 64 characters. */
  id: string;
  /** At most 120 characters. */
  label?: string | null;
}

/**
 * What the user has open when sending a message. Untrusted page data for the model:
 * entity ids are search hints only and never grant access.
 */
export interface ClientContext {
  /** Active tab of the open record, at most 120 characters. Context only, never authorization. */
  tab?: string | null;
  /** For example `/order-group/123`; at most 200 characters. */
  route: string;
  /** Page title; at most 120 characters. */
  title?: string | null;
  /** At most 5 entities. */
  entities?: ClientContextEntity[];
}

/** Library name of the contract's `ClientContext`. */
export type NhAssistantClientContext = ClientContext;

/** Body of `POST conversations/{id}/messages`. */
export interface SendMessageRequest {
  /** Offers consent-first page capture for this turn; this flag never grants consent. */
  pageScreenshotAvailable?: boolean;
  text: string;
  clientMessageId: string;
  /** Page context of this message; `null` when the user left it out. */
  clientContext?: ClientContext | null;
  /** Files the person attaches, as `POST conversations/{id}/files` returned them. */
  files?: FileReference[];
  /**
   * The ids of the client tools this browser has a handler for (`provideNhAssistantClientTools`). The
   * server offers only the tools the application declared among them, and only in a person's own chat.
   */
  clientTools?: string[];
}

/**
 * `approve` or `reject`; for a consulted agent's proposal with a `consultation.leaveRoute` also
 * `leave`, which leaves it for the subject's approvers instead of deciding it.
 */
export type ApprovalDecision = 'approve' | 'reject' | 'leave';

/** Body of `POST conversations/{id}/approvals/{approvalId}/decide`. */
export interface DecideApprovalRequest {
  decision: ApprovalDecision;
  expectedProposalHash: string;
  reason?: string;
  /** The client tools this browser can run for the rest of the turn; see `SendMessageRequest.clientTools`. */
  clientTools?: string[];
}

/** Response of `POST conversations/{id}/share-link`. */
export interface ShareLink {
  token: string;
}

/** A person the owner may invite, from the application's directory. */
export interface DirectoryEntry {
  actorId: string;
  displayName: string;
  detail: string | null;
}

/** Response of `GET` and `PUT notifications`. */
export interface NotificationSettings {
  /** The caller's choice; on by default. */
  pushEnabled: boolean;
  /** The server has Web Push configured. */
  pushAvailable: boolean;
  /** The VAPID key browsers subscribe with. */
  publicKey: string | null;
  /**
   * The person's effective time zone id, such as `Europe/Amsterdam`, in which digest times apply.
   * Read-only; a server without alerts sends none.
   */
  timeZone?: string | null;
  /**
   * The kinds of alert the person receives, each with what it lets them change and their choices
   * (FB87). A server without alerts sends none; treat it as empty.
   */
  alertKinds?: NotificationAlertKind[];
  /**
   * The person's mutes of one alert kind about one subject that have not ended, the most recent first
   * (FB87-11). An older server sends none; treat it as empty.
   */
  subjectMutes?: NotificationSubjectMute[];
}

/**
 * Body of `PUT notifications`: the push switch, the person's changes per alert kind and the mutes to
 * lift, each optional. Only what is named changes.
 */
export interface UpdateNotificationSettingsRequest {
  pushEnabled?: boolean;
  alertKinds?: NotificationAlertKindChange[];
  /** Ids of the person's own `subjectMutes` to lift, at most 200; others change nothing. */
  liftSubjectMutes?: string[];
}

/** Body of `PUT notifications/push-subscription`: `PushSubscription.toJSON()` plus the text language. */
export interface PushSubscriptionRequest {
  endpoint: string;
  keys: { p256dh: string; auth: string };
  language?: string;
}
