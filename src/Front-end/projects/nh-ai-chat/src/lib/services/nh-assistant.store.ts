import { DOCUMENT } from '@angular/common';
import {
  DestroyRef,
  EnvironmentInjector,
  Injectable,
  PLATFORM_ID,
  computed,
  effect,
  inject,
  runInInjectionContext,
  signal,
  untracked
} from '@angular/core';
import { isPlatformBrowser } from '@angular/common';
import { Observable, Subject, Subscription, firstValueFrom, isObservable } from 'rxjs';
import {
  AgentSummary,
  AgentUploads,
  ApprovalDecision,
  ApprovalPart,
  ApprovalResolution,
  ApprovalStatus,
  AssistantStatus,
  ClientContext,
  ClientToolRequest,
  Conversation,
  ConversationMember,
  ConversationStatus,
  ConversationSubject,
  ConversationSubjectRef,
  ConversationSummary,
  DirectoryEntry,
  ElicitationAction,
  FileReference,
  Message,
  MessagePart
} from '../models/assistant-api.models';
import { nhAssistantFileProblem, nhAssistantMediaTypeOf } from '../internal/nh-assistant-files';
import {
  LiveAgentWorkChanged,
  LiveConversationChanged,
  LiveConversationEvent,
  LiveConversationRead,
  LiveConversationRemoved
} from '../models/assistant-live.models';
import { AgentProposalDecision } from '../models/assistant-agent-run.models';
import { NhAssistantClientErrorCodes, NhAssistantMessageEvent, NhAssistantSseEvent, TurnUsage } from '../models/assistant-sse.models';
import { NH_ASSISTANT_ACCESS_POLICY, NH_ASSISTANT_CONFIG } from '../nh-assistant.config';
import { NhAssistantAgentRunApiService } from './nh-assistant-agent-run-api.service';
import { NhAssistantApiError, NhAssistantApiService, nhAssistantErrorMessageKey } from './nh-assistant-api.service';
import {
  NhAssistantAnswerAdjustment,
  NhAssistantAnswerAdjustmentOffer,
  nhAssistantAdjustedPreferences
} from './nh-assistant-answer-adjustments';
import { NhAssistantLiveService } from './nh-assistant-live.service';
import { NhAssistantPushService } from './nh-assistant-push.service';
import {
  applyNhAssistantApprovalDecision,
  applyNhAssistantClientToolReport,
  applyNhAssistantConversationChange,
  applyNhAssistantEvent,
  applyNhAssistantLiveEvent,
  applyNhAssistantQuestionAnswer,
  nhAssistantLatestTurnHasText
} from './nh-assistant-reducer';
import { normalizeNhAssistantClientContext } from './nh-assistant-page-context';
import { NhAssistantClientToolResult, NhAssistantClientTools } from './nh-assistant-client-tools';
import { NhAssistantUiState } from './nh-assistant-ui-state';

/** A user-facing assistant failure: a stable code and a translation key, never raw server text. */
export interface NhAssistantError {
  code: string;
  messageKey: string;
  /** The field errors of an `assistant-validation` failure, by camelCase field name. */
  fieldErrors?: Readonly<Record<string, readonly string[]>>;
}

/**
 * A non-blocking remark about a turn that completed normally, for example a limit that cut the
 * answer short. The conversation stays usable; the notice only explains the answer.
 */
export type NhAssistantNotice = NhAssistantError;

/** An unsent message held in this tab, scoped to its original conversation. */
export interface NhAssistantQueuedMessage {
  id: string;
  conversationId: string;
  text: string;
  state: 'preparing' | 'queued' | 'sending' | 'failed';
  /** The files the message carries, uploaded before it was queued. */
  files?: readonly FileReference[];
}

/**
 * A file the person attaches to the next message of the open conversation: while it uploads, once
 * the application stored it, or why it cannot be attached. Attachments live only in this tab's
 * memory.
 */
export interface NhAssistantAttachment {
  /** The attachment's id in this tab. */
  id: string;
  name: string;
  /** The media type the upload declares, lowercase. */
  mediaType: string;
  /** The size in bytes. */
  size: number;
  state: 'uploading' | 'uploaded' | 'failed';
  /** The share of the file sent so far, from 0 to 1. */
  progress: number;
  /** The stored file, once uploaded; the message carries its reference. */
  file: FileReference | null;
  /** Why the file is not attached, for a failed attachment. */
  error: NhAssistantError | null;
}

/**
 * A prepared message for the composer, which the person reviews and sends themselves; nothing sends it.
 * `NhAssistantStore.setDraft` makes one and `NhAssistantStore.pendingDraft()` hands it to the
 * composer's `restore` input.
 */
export interface NhAssistantComposerDraft {
  /** The text, trimmed and capped at the server's `maxMessageChars`. */
  readonly text: string;
  /** True when it replaces what the person typed; otherwise the composer keeps their text. */
  readonly replace: boolean;
}

/** How `NhAssistantStore.setDraft` puts a draft in the composer. */
export interface NhAssistantDraftOptions {
  /** Replaces what the person already typed. `false` by default, which keeps their text. */
  readonly replace?: boolean;
}

/**
 * What the composer holds and has not sent for one conversation: what the person typed, a message the
 * server refused, or a prepared draft. `NhAssistantStore.unsentMessage()` keeps it in this tab's memory
 * only, so it survives a closed drawer and shows in the drawer and a page alike.
 */
export interface NhAssistantUnsentMessage {
  /** The text as the composer holds it, not trimmed. */
  readonly text: string;
  /**
   * True for a prepared draft the person did not change, which the next draft replaces. False for the
   * person's own text: typed, changed or a refused message put back, which only a replacing draft
   * replaces.
   */
  readonly prepared: boolean;
}

/**
 * One place that can show the open thread, such as `nh-assistant-panel` in the drawer or in a page, as
 * `NhAssistantStore.registerThreadSurface()` returns it. The open conversation counts as seen while any
 * surface shows it, or while the host says so with `NhAssistantStore.setViewing(true)`.
 */
export interface NhAssistantThreadSurface {
  /**
   * Says whether this surface shows the open thread now: it is on screen and no list, preferences or
   * share view covers the thread.
   */
  setShowing(showing: boolean): void;
  /** The surface is gone, for example destroyed, and no longer counts. Calling it again does nothing. */
  unregister(): void;
}

interface QueuedMessage extends NhAssistantQueuedMessage {
  clientContext?: ClientContext | null;
}

/** Notice code for a completed turn that produced no answer text and no server code. */
export const NH_ASSISTANT_NO_ANSWER_NOTICE_CODE = 'assistant-no-answer';

/**
 * Notice code for a message that waits for the next run of the agent working in its thread: the
 * server answered `202` with the trigger receipt, and the run adds the message, with its files.
 */
export const NH_ASSISTANT_MESSAGE_QUEUED_NOTICE_CODE = 'assistant-message-queued';

/**
 * Who decides an approval the current user cannot decide: `turn`, the person whose turn created
 * it in a chat; `approver`, an approver of the agent thread's subject; `other-approver`, another
 * approver, because the current user started the work and four-eyes applies; `asker`, the person
 * who consulted the thread's agent, in their own chat.
 */
export type NhAssistantApprovalWaitingFor = 'turn' | 'approver' | 'other-approver' | 'asker';

/** The current user's right to decide, or to give feedback on, one approval of the open conversation. */
export interface NhAssistantApprovalRight {
  canDecide: boolean;
  /** Who decides when the current user cannot. */
  waitingFor: NhAssistantApprovalWaitingFor;
  /** Name of the person who decides a `turn` approval; `null` when unknown. */
  decisionOwner: string | null;
  /**
   * True for an agent's proposal the current user rejected in this session, so the approval card
   * offers the optional feedback question. Chat approvals never offer feedback.
   */
  canGiveFeedback?: boolean;
}

const fourEyesRequiredCode = 'assistant-four-eyes-required';

/** A consultation's proposal in the consulted thread that the person who asked decides in their own chat. */
const askerDecidesCode = 'assistant-consult-asker-decides';


/**
 * A conversation that needs attention outside the open thread: a turn runs, an approval waits or
 * there is something unread.
 */
export interface NhAssistantActivity {
  id: string;
  title: string | null;
  status: ConversationStatus;
  unread: boolean;
  shared: boolean;
  /** True for the conversation shown in the panel. */
  active: boolean;
  updatedAt: string;
}

/** True when a conversation has messages the caller has not read. A running turn is not unread yet. */
export function nhAssistantIsUnread(summary: Pick<ConversationSummary, 'status' | 'lastMessageSequence' | 'lastReadSequence'>): boolean {
  if (summary.status === 'running' || summary.lastReadSequence === undefined) {
    return false;
  }
  return (summary.lastMessageSequence ?? 0) > summary.lastReadSequence;
}

/** The state of one conversation this tab has opened. */
interface NhAssistantSession {
  conversation: Conversation;
  /** A request of this tab streams a turn of the conversation. */
  streaming: boolean;
  deciding: boolean;
  error: NhAssistantError | null;
  notice: NhAssistantNotice | null;
  lastUsage: TurnUsage | null;
  /**
   * The answer the running turn writes, from its `turn.started`: of the turn this tab streams or of
   * one it follows live; `null` between turns.
   */
  writingMessageId: string | null;
}

/**
 * True when the server accepts a new message in this conversation. A failed turn leaves the
 * conversation open: the person can ask again in the same conversation or agent thread. A chat whose
 * waiting question or approval passed its lifetime at `now` takes the message too (`waitExpired`).
 */
function acceptsMessage(conversation: Conversation | null | undefined, now: number): boolean {
  const status = conversation?.status;
  return status === 'idle' || status === 'failed' || waitExpired(conversation, now);
}

/**
 * True when a chat waits for a question or an approval whose `expiresAt` passed at `now`. The server
 * closes it as expired when the next message arrives and then starts that message's turn (CS9), so the
 * client sends the message instead of queueing it. The server stays the judge: while its own clock
 * still counts the wait, it refuses the message as `assistant-conversation-busy`, which the client
 * handles as any refusal. An agent's thread keeps its own rules and never takes a message this way.
 */
function waitExpired(conversation: Conversation | null | undefined, now: number): boolean {
  const expiresAt = waitExpiresAt(conversation);
  return expiresAt !== null && expiresAt <= now;
}

/** The end of the wait of a chat that waits for a question, an approval or a client tool; `null` otherwise. */
function waitExpiresAt(conversation: Conversation | null | undefined): number | null {
  if (!conversation || conversation.status !== 'waiting-for-approval' || conversation.kind === 'thread') {
    return null;
  }
  const value = conversation.pendingQuestion?.expiresAt
    ?? conversation.pendingClientTool?.expiresAt
    ?? conversation.pendingApproval?.expiresAt;
  const expiresAt = value ? Date.parse(value) : Number.NaN;
  return Number.isFinite(expiresAt) ? expiresAt : null;
}

const conversationPageSize = 50;
const cancelGracePeriodMs = 5_000;
const maxSessions = 20;
const refreshDelayMs = 300;
const newConversationKey = '';
/** The longest the store sleeps before it looks at the end of a wait again; below the timer limit. */
const maxWaitCheckDelayMs = 60 * 60 * 1000;

/**
 * The subject a host gives the next new chat, such as the project whose page is open, with the name
 * the panel shows until the server describes it.
 */
export interface NhAssistantChatSubject extends ConversationSubjectRef {
  /** The subject's name as the host shows it; the panel shows the id without one. */
  subjectDisplayName?: string | null;
}

/**
 * Signal-based state of one assistant scope: availability, agents, the conversation list and
 * every conversation this tab has opened. Several conversations can run turns at the same time;
 * the public signals describe the conversation that is open in the panel. With live updates the
 * store follows turns of other people and of the user's other tabs.
 */
@Injectable()
export class NhAssistantStore {
  private readonly pageScreenshotRequestsSubject = new Subject<{ conversationId: string; reason: string }>();
  /** Transient requests from this client's own turn; history and other participants never replay them. */
  readonly pageScreenshotRequests = this.pageScreenshotRequestsSubject.asObservable();
  private readonly api = inject(NhAssistantApiService);
  private readonly agentRuns = inject(NhAssistantAgentRunApiService);
  private readonly config = inject(NH_ASSISTANT_CONFIG);
  private readonly injector = inject(EnvironmentInjector);
  private readonly accessPolicy = inject(NH_ASSISTANT_ACCESS_POLICY);
  private readonly uiState = inject(NhAssistantUiState);
  private readonly live = inject(NhAssistantLiveService);
  private readonly push = inject(NhAssistantPushService);
  private readonly document = inject(DOCUMENT);
  private readonly browser = isPlatformBrowser(inject(PLATFORM_ID));

  private readonly accessGrantedState = signal<boolean | null>(null);
  private readonly statusState = signal<AssistantStatus | null>(null);
  private readonly statusLoadingState = signal(false);
  private readonly selectedAgentIdState = signal<string | null>(null);
  /** The subject of the next new chat (FB25); `null` for a chat without one. */
  private readonly newChatSubjectState = signal<NhAssistantChatSubject | null>(null);
  /** The agents of a chat about `newChatSubjectState`, as `GET agents?subjectType=&subjectId=` listed them. */
  private readonly subjectAgentsState = signal<AgentSummary[]>([]);
  /** Agents the store met in chats about a subject that the status does not list, by id. */
  private readonly knownSubjectAgentsState = signal<ReadonlyMap<string, AgentSummary>>(new Map());
  private subjectRevision = 0;
  /** The `subjectRevision` whose agents `setChatSubject` is loading; `null` when none are. */
  private loadingSubjectRevision: number | null = null;
  private readonly conversationsState = signal<ConversationSummary[]>([]);
  private readonly conversationsTotalState = signal(0);
  private readonly conversationsLoadingState = signal(false);
  private readonly sessionsState = signal<ReadonlyMap<string, NhAssistantSession>>(new Map());
  private readonly activeIdState = signal<string | null>(null);
  private readonly conversationLoadingState = signal(false);
  private readonly answeringElicitationState = signal<string | null>(null);
  /** The conversation a message is being prepared for; `''` while a new conversation is created. */
  private readonly sendingState = signal<string | null>(null);
  private readonly draftErrorState = signal<NhAssistantError | null>(null);
  /**
   * What the composer takes next: the text of a message the server did not accept (the person's own
   * words) or a host's prepared draft.
   */
  private readonly restoredDraftState = signal<string | NhAssistantComposerDraft | null>(null);
  private readonly pageContextState = signal<ClientContext | null>(null);
  private readonly pageContextExcludedState = signal(false);
  /** The page context a component gives in place of `getPageContext` (`setPageContextOverride`). */
  private readonly pageContextOverrideState = signal<ClientContext | null>(null);
  private readonly restorePanelOpenState = signal(false);
  /** The host's own surface, as `setViewing` reports it. */
  private readonly viewingState = signal(false);
  /** The registered surfaces that show the open thread now, such as the drawer and a page panel. */
  private readonly showingSurfacesState = signal<ReadonlySet<object>>(new Set());
  private readonly pageVisibleState = signal(true);
  private readonly queuedState = signal<QueuedMessage[]>([]);
  private readonly pausedQueuesState = signal<ReadonlySet<string>>(new Set());
  private readonly queueDispatchState = signal<string | null>(null);
  private readonly steeringState = signal<string | null>(null);
  private readonly submittingState = signal(false);
  /**
   * The client's clock as the store last read it, moved forward when the wait of an open conversation
   * ends, so a message is sent instead of queued from then on.
   */
  private readonly clockState = signal(Date.now());
  /** Agent proposals the current user rejected in this session and may give feedback on. */
  private readonly feedbackApprovalsState = signal<ReadonlySet<string>>(new Set());
  /** The attachments of the next message per conversation; `''` for a new conversation. */
  private readonly attachmentsState = signal<ReadonlyMap<string, readonly NhAssistantAttachment[]>>(new Map());
  /**
   * The composer's unsent message per conversation; `''` for a new conversation until one is created.
   * Memory only: never written to browser storage.
   */
  private readonly unsentState = signal<ReadonlyMap<string, NhAssistantUnsentMessage>>(new Map());
  private destroyed = false;
  private readonly uploadSubscriptions = new Map<string, Subscription>();
  /** The conversation an attachment of a new conversation creates, once for every file chosen meanwhile. */
  private attachmentConversation: Promise<Conversation | null> | null = null;

  private readonly streams = new Map<string, Subscription>();
  /** The client tool handlers of this scope, whose ids each request that carries a turn names. */
  private readonly clientTools = inject(NhAssistantClientTools, { optional: true });
  /**
   * The client tool call that the person's own stream of a conversation handed to this browser, with its
   * arguments; its handler runs once that stream ended.
   */
  private readonly clientToolRequests = new Map<string, ClientToolRequest>();
  private readonly cancelTimers = new Map<string, ReturnType<typeof setTimeout>>();
  /** Pending reloads of agent threads after live agent-work updates, per conversation. */
  private readonly agentWorkTimers = new Map<string, ReturnType<typeof setTimeout>>();
  private readonly pendingSendResolves = new Map<string, (accepted: boolean) => void>();
  private readonly markingRead = new Set<string>();
  private readonly liveSubscription = new Subscription();
  private accessSubscription?: Subscription;
  private refreshTimer?: ReturnType<typeof setTimeout>;
  private initialization?: Promise<void>;
  private statusRevision = 0;
  private accountRevision = 0;
  private collaborationKey: string | null = null;
  /** Push was activated for the signed-in person, so forgetting them deactivates it. */
  private pushActivated = false;
  /** How often the person used each answer adjustment in this session; kept in this tab's memory only. */
  private readonly adjustmentCounts = new Map<NhAssistantAnswerAdjustment, number>();
  /** The adjustments whose offer to make them permanent was made: each is offered once per session. */
  private readonly offeredAdjustments = new Set<NhAssistantAnswerAdjustment>();
  private readonly adjustmentOfferState = signal<NhAssistantAnswerAdjustmentOffer | null>(null);

  private readonly activeSession = computed(() => {
    const id = this.activeIdState();
    return id === null ? null : this.sessionsState().get(id) ?? null;
  });

  /** True when the access policy allows the user and the server reports the assistant as enabled. */
  readonly enabled = computed(() => this.accessGrantedState() === true && this.statusState()?.enabled === true);
  readonly accessGranted = this.accessGrantedState.asReadonly();
  /** True when the assistant is enabled and the server reports that the caller passes the admin policy. */
  readonly canAdminister = computed(() => this.enabled() && this.statusState()?.canAdminister === true);
  readonly statusLoading = this.statusLoadingState.asReadonly();
  readonly limits = computed(() => this.statusState()?.limits ?? null);
  /**
   * Whether people rate the assistant's answers in the open conversation: the server takes ratings
   * (`AssistantStatus.messageFeedback`) and the conversation is a chat, not an agent thread.
   */
  readonly messageFeedback = computed(() =>
    this.enabled() && this.statusState()?.messageFeedback === true && this.activeConversation()?.kind !== 'thread');
  /**
   * True while the person can ask for an adjustment of the last answer of the open chat ("Simpler",
   * "Shorter", "More detail", "More technical"): the chat takes a message now, so no turn runs, no
   * approval or question waits, nothing is queued and the conversation is not closed. An agent's thread
   * takes none. Bind it to `canAdjustAnswer` of `nh-assistant-thread`.
   */
  readonly canAdjustAnswer = computed(() => this.canSend() && this.activeConversation() !== null
    && !this.isAgentThread() && this.queuedMessages().length === 0 && !this.submittingState());
  /**
   * The offer to make an answer adjustment permanent: made once, after the person used the same
   * adjustment twice in this session and a step towards it is left in their preferences. Bind it to
   * `answerAdjustmentOffer` of `nh-assistant-thread` and answer it with `acceptAnswerAdjustmentOffer`
   * or `dismissAnswerAdjustmentOffer`.
   */
  readonly answerAdjustmentOffer = this.adjustmentOfferState.asReadonly();
  /**
   * The agents the caller may chat with: those of the status, and the agents offered only for chats about
   * a subject that the store met for the next new chat's subject or in an open chat about one.
   */
  readonly agents = computed<AgentSummary[]>(() => {
    const listed = this.statusState()?.agents ?? [];
    const extra = [...this.subjectAgentsState(), ...this.knownSubjectAgentsState().values()]
      .filter((agent, index, all) => !listed.some(item => item.id === agent.id) && all.findIndex(item => item.id === agent.id) === index);
    return extra.length === 0 ? listed : [...listed, ...extra];
  });
  /**
   * The agents a person chooses from for the next new chat: those of a chat about the subject the host
   * set with `setChatSubject`, otherwise those of the status.
   */
  readonly chatAgents = computed<AgentSummary[]>(() =>
    this.newChatSubjectState() ? this.subjectAgentsState() : this.statusState()?.agents ?? []);
  /**
   * The agents of the panel's picker: those of `chatAgents`, and the agent of the open chat when only a
   * chat about a subject offers it, so the picker names the agent the chat is with.
   */
  readonly pickerAgents = computed<AgentSummary[]>(() => {
    const agents = this.chatAgents();
    const open = this.activeConversation()?.agentId;
    const openAgent = agents.some(agent => agent.id === open) ? undefined : this.agents().find(agent => agent.id === open);
    return openAgent ? [...agents, openAgent] : agents;
  });
  /** The subject the next new chat is about (FB25), as the host set it; `null` without one. */
  readonly newChatSubject = this.newChatSubjectState.asReadonly();
  /**
   * The subject of the open chat, or of the next new chat while no conversation is open; `null` when
   * neither has one.
   */
  readonly chatSubject = computed<NhAssistantChatSubject | ConversationSubject | null>(() => {
    const conversation = this.activeConversation();
    return conversation ? conversation.subject ?? null : this.newChatSubjectState();
  });
  /** Sharing, live update and notification features the server offers. */
  readonly collaboration = computed(() => this.statusState()?.collaboration ?? null);
  readonly selectedAgentId = this.selectedAgentIdState.asReadonly();
  readonly selectedAgent = computed(() =>
    this.agents().find(agent => agent.id === this.selectedAgentIdState()) ?? null
  );
  readonly conversations = this.conversationsState.asReadonly();
  readonly conversationsTotal = this.conversationsTotalState.asReadonly();
  readonly conversationsLoading = this.conversationsLoadingState.asReadonly();
  /** The conversation open in the panel, or `null` for a new one. */
  readonly activeConversation = computed(() => this.activeSession()?.conversation ?? null);
  readonly conversationLoading = this.conversationLoadingState.asReadonly();
  /** True while this tab sends a message or streams a turn of the open conversation. */
  readonly streaming = computed(() => {
    const sending = this.sendingState();
    const activeId = this.activeIdState();
    return (sending !== null && sending === (activeId ?? newConversationKey)) || this.activeSession()?.streaming === true;
  });
  readonly pendingApproval = computed(() => this.activeConversation()?.pendingApproval ?? null);
  readonly deciding = computed(() => this.activeSession()?.deciding === true);
  readonly error = computed(() => this.activeIdState() === null ? this.draftErrorState() : this.activeSession()?.error ?? null);
  /** Non-blocking remark about the latest completed turn; shown only while no error is shown. */
  readonly notice = computed(() => this.activeSession()?.notice ?? null);
  readonly lastUsage = computed(() => this.activeSession()?.lastUsage ?? null);
  /**
   * The answer the running turn of the open conversation writes, while this tab streams the turn or
   * follows it live; `null` otherwise. Pass it to `nh-assistant-thread` as `writingMessageId`, so
   * the working indicator stays under that answer when a message arrives after it during the turn.
   */
  readonly writingMessageId = computed(() => this.activeSession()?.writingMessageId ?? null);
  /** Text of a message the server did not accept, so the composer can offer it again. */
  readonly restoredDraft = computed(() => {
    const draft = this.restoredDraftState();
    return typeof draft === 'string' ? draft : null;
  });
  /**
   * What the composer takes next: the text of a message the server did not accept, which replaces
   * what the input holds, or a draft from `setDraft`, which keeps what the person typed unless it
   * replaces it. The panel binds it to the composer's `restore` input and calls
   * `consumeRestoredDraft` on its `restored` output; a custom layout does the same.
   */
  readonly pendingDraft = this.restoredDraftState.asReadonly();
  /**
   * The unsent message of the open conversation, or of the new conversation while none is open: what
   * the composer held when the drawer closed, the page left or another conversation opened. Kept per
   * conversation in this tab's memory only, never in browser storage, and forgotten when the composer
   * sends it, when the conversation is deleted or left, and when the person signs out or another person
   * signs in; a message the server refuses comes back as the person's own text, and a host's own
   * `send` leaves it alone. The panel binds it to the composer's `unsent` input and passes
   * `unsentChange` to `keepUnsentMessage`, so the drawer and a panel in a page (`mode="page"`) share it;
   * a custom layout does the same.
   */
  readonly unsentMessage = computed<NhAssistantUnsentMessage | null>(() =>
    this.unsentState().get(this.activeIdState() ?? newConversationKey) ?? null);
  /** Page context that the next message would send, for the transparency chip. */
  readonly pageContext = this.pageContextState.asReadonly();
  /** True when the user left the page context out of the next message. */
  readonly pageContextExcluded = this.pageContextExcludedState.asReadonly();
  /** Whether the drawer was open when this account last left the application. */
  readonly restorePanelOpen = this.restorePanelOpenState.asReadonly();
  /**
   * True while a surface shows the open thread: a registered surface (`registerThreadSurface`), such as
   * the drawer or a panel in a page, or the host's own surface (`setViewing`). The open conversation is
   * marked as read only then, and only while the browser tab is visible and focused.
   */
  readonly threadInView = computed(() => this.viewingState() || this.showingSurfacesState().size > 0);
  /**
   * True while the user can send: enabled, an agent is chosen and no turn runs or waits. A
   * conversation whose last turn failed accepts a new message; an archived one does not.
   */
  readonly canSend = computed(() => {
    const conversation = this.activeConversation();
    const blocked = conversation !== null && !acceptsMessage(conversation, this.clockState());
    return this.enabled() && this.selectedAgentIdState() !== null && !this.streaming() && !this.conversationLoadingState() && !blocked;
  });
  /**
   * True while the open chat waits for a question or an approval whose lifetime passed by the
   * client's clock: a message is then sent at once, and the server closes the wait as expired before
   * the message's turn starts. The composer no longer says that the conversation waits.
   */
  readonly waitExpired = computed(() => waitExpired(this.activeConversation(), this.clockState()));
  /** Messages not yet accepted by the server, for the open conversation. Never persisted. */
  readonly queuedMessages = computed<readonly NhAssistantQueuedMessage[]>(() =>
    this.queuedState().filter(item => item.conversationId === this.activeIdState()));
  /** Sending or queueing is available during a turn and while an approval waits. */
  readonly canSubmit = computed(() => (this.canSend() && !this.submittingState()) || (this.enabled()
    && !this.conversationLoading() && this.activeConversation() !== null
    && ['idle', 'failed', 'running', 'waiting-for-approval'].includes(this.activeConversation()!.status)));
  readonly queuePaused = computed(() => this.pausedQueuesState().has(this.activeIdState() ?? '') || this.error() !== null);
  /** Steering cancels the active turn before sending the selected correction. */
  readonly canSteer = computed(() => {
    const conversation = this.activeConversation();
    const ownsTurn = conversation?.activeActorId && conversation.currentActorId
      ? conversation.activeActorId === conversation.currentActorId : this.activeSession()?.streaming === true;
    return this.enabled() && this.steeringState() === null && !this.submittingState()
      && this.queueDispatchState() === null
      && ['running', 'waiting-for-approval'].includes(conversation?.status ?? '')
      && (this.isOwner() || ownsTurn);
  });
  /**
   * What the person may attach to the next message: the uploads of the open conversation's agent, or
   * of the selected agent for a new conversation. `null` when nothing can be attached: the server
   * offers no uploads for the agent, the conversation is archived, or the person only reads the
   * agent's thread.
   */
  readonly uploads = computed<AgentUploads | null>(() => {
    const conversation = this.activeConversation();
    const thread = conversation?.thread;
    if (!this.enabled() || conversation?.status === 'archived'
      || (thread && thread.role !== 'participant' && thread.role !== 'approver')) {
      return null;
    }

    const agentId = conversation?.agentId ?? this.selectedAgentIdState();
    const uploads = this.agents().find(agent => agent.id === agentId)?.uploads ?? null;
    return uploads && uploads.acceptedMediaTypes.length > 0 && uploads.maxFiles > 0 ? uploads : null;
  });
  /** The attachments of the next message of the open conversation, in the order they were chosen. */
  readonly attachments = computed<readonly NhAssistantAttachment[]>(() =>
    this.attachmentsState().get(this.activeIdState() ?? newConversationKey) ?? []);
  /** The stored files of the open conversation's next message, for `submit`. */
  readonly attachedFiles = computed<FileReference[]>(() => this.attachments()
    .filter(attachment => attachment.state === 'uploaded' && attachment.file !== null)
    .map(attachment => attachment.file!));
  /** True while a file of the next message still uploads; the message waits for it. */
  readonly uploading = computed(() => this.attachments().some(attachment => attachment.state === 'uploading'));
  /** The owner and participants of the open conversation; empty while it is not shared. */
  readonly members = computed<ConversationMember[]>(() => this.activeConversation()?.members ?? []);
  /** True when the current user owns the open conversation (or it is new). */
  readonly isOwner = computed(() => (this.activeConversation()?.role ?? 'owner') === 'owner');
  /** True when the open conversation is the durable thread of an agent about a subject. */
  readonly isAgentThread = computed(() => this.activeConversation()?.kind === 'thread');
  /**
   * The current user's right to decide each pending approval of the open conversation, by approval
   * id. In a chat only the author of the waiting turn decides. In an agent thread the subject's
   * approvers decide, as the server reports per proposal: the approval policy, four-eyes and the
   * tool's approve policy, checked live. Proposals the user rejected in this session carry
   * `canGiveFeedback`.
   */
  readonly approvalRights = computed<ReadonlyMap<string, NhAssistantApprovalRight>>(() => {
    const conversation = this.activeConversation();
    const rights = new Map<string, NhAssistantApprovalRight>();
    if (!conversation) {
      return rights;
    }

    if (conversation.kind === 'thread') {
      const decisions = new Map((conversation.thread?.decisions ?? []).map(decision => [decision.approvalId, decision]));
      for (const approval of pendingApprovalParts(conversation)) {
        const decision = decisions.get(approval.approvalId);
        rights.set(approval.approvalId, {
          canDecide: decision?.canDecide === true,
          waitingFor: waitingForOf(decision?.reasonCode),
          decisionOwner: null
        });
      }

      const feedbackApprovals = this.feedbackApprovalsState();
      for (const approval of approvalParts(conversation)) {
        if (approval.status === 'rejected' && feedbackApprovals.has(approval.approvalId)) {
          rights.set(approval.approvalId, {
            canDecide: false,
            waitingFor: 'approver',
            decisionOwner: null,
            canGiveFeedback: true
          });
        }
      }
      return rights;
    }

    if (conversation.pendingApproval) {
      rights.set(conversation.pendingApproval.approvalId, {
        canDecide: !conversation.activeActorId || !conversation.currentActorId
          || conversation.activeActorId === conversation.currentActorId,
        waitingFor: 'turn',
        decisionOwner: this.activeMember()?.displayName ?? null
      });
    }
    return rights;
  });
  /**
   * True when the current user may decide the pending approval: in a chat it belongs to their own
   * turn, in an agent thread the server allows them as an approver.
   */
  readonly canDecide = computed(() => {
    const approval = this.activeConversation()?.pendingApproval;
    return approval ? this.approvalRights().get(approval.approvalId)?.canDecide === true : false;
  });
  /**
   * True when the current user may answer the question the open chat waits for: it is addressed to
   * them and still pending (`ask_question`, `run.AllowQuestions()` on the server).
   */
  readonly canAnswer = computed(() => {
    const conversation = this.activeConversation();
    const question = conversation?.pendingQuestion;
    return !!question && question.status === 'pending' && question.addresseeActorId === conversation?.currentActorId;
  });
  /** The request for input of an MCP server whose answer this tab sends now; `null` otherwise. */
  readonly answeringElicitationId = this.answeringElicitationState.asReadonly();
  /** The member a pending question of the open conversation is addressed to, when it is someone else. */
  readonly questionAddressee = computed<ConversationMember | null>(() => {
    const conversation = this.activeConversation();
    const question = conversation?.pendingQuestion;
    if (!question || question.addresseeActorId === conversation?.currentActorId) {
      return null;
    }
    return conversation?.members?.find(member => member.actorId === question.addresseeActorId) ?? null;
  });
  /** The member whose turn runs or waits in the open conversation, when it is someone else. */
  readonly activeMember = computed<ConversationMember | null>(() => {
    const conversation = this.activeConversation();
    if (!conversation?.activeActorId || conversation.activeActorId === conversation.currentActorId) {
      return null;
    }
    return conversation.members?.find(member => member.actorId === conversation.activeActorId) ?? null;
  });
  /** Conversations that need attention: running, waiting for approval or unread. Most recent first. */
  readonly activity = computed<NhAssistantActivity[]>(() => {
    const sessions = this.sessionsState();
    const activeId = this.activeIdState();
    return this.conversationsState()
      .map(summary => {
        const session = sessions.get(summary.id);
        const status = session?.streaming ? session.conversation.status : summary.status;
        return {
          id: summary.id,
          title: summary.title,
          status,
          unread: nhAssistantIsUnread({ ...summary, status }),
          shared: (summary.participantCount ?? 0) > 0,
          active: summary.id === activeId,
          updatedAt: summary.updatedAt
        };
      })
      .filter(item => item.status === 'running' || item.status === 'waiting-for-approval' || item.unread);
  });
  readonly runningCount = computed(() => this.activity().filter(item => item.status === 'running').length);
  readonly waitingCount = computed(() => this.activity().filter(item => item.status === 'waiting-for-approval').length);
  readonly unreadCount = computed(() => this.activity().filter(item => item.unread).length);
  /** Live update connection state. */
  readonly liveState = this.live.state;

  constructor() {
    const destroyRef = inject(DestroyRef);
    destroyRef.onDestroy(() => {
      this.destroyed = true;
      this.accessSubscription?.unsubscribe();
      this.liveSubscription.unsubscribe();
      this.stopAllTurns();
      this.clearAgentWorkTimers();
      for (const upload of this.uploadSubscriptions.values()) {
        upload.unsubscribe();
      }
      clearTimeout(this.refreshTimer);
    });

    effect(() => {
      const queued = this.queuedState();
      const sessions = this.sessionsState();
      const paused = this.pausedQueuesState();
      const steering = this.steeringState();
      const steeringItem = queued.find(item => item.id === steering);
      const steeringSession = steeringItem ? sessions.get(steeringItem.conversationId) : null;
      if (steering && (!steeringItem || steeringSession?.error
        || (steeringSession?.conversation.status === 'idle' && !steeringSession.streaming))) {
        untracked(() => this.steeringState.set(null));
      }
      if (!this.enabled() || this.queueDispatchState() !== null || this.sendingState() !== null || this.submittingState()) {
        return;
      }
      const next = queued.find((item, index) => {
        const session = sessions.get(item.conversationId);
        return item.state === 'queued' && !paused.has(item.conversationId)
          && !queued.slice(0, index).some(previous => previous.conversationId === item.conversationId)
          && acceptsMessage(session?.conversation, this.clockState()) && !session?.streaming && !session?.deciding && !session?.error;
      });
      if (next) {
        untracked(() => void this.dispatchQueued(next));
      }
    });

    // The end of a wait moves the clock, so queued and new messages go out from then on.
    effect(onCleanup => {
      const clock = this.clockState();
      const sessions = this.sessionsState();
      const now = Date.now();
      let next: number | null = null;
      for (const session of sessions.values()) {
        const expiresAt = waitExpiresAt(session.conversation);
        if (expiresAt === null) {
          continue;
        }
        if (expiresAt > clock && expiresAt <= now) {
          // A wait ended while nothing looked, such as one the store read only now.
          untracked(() => this.clockState.set(now));
          return;
        }
        if (expiresAt > now && (next === null || expiresAt < next)) {
          next = expiresAt;
        }
      }
      if (next === null || !this.browser) {
        return;
      }
      const timer = setTimeout(() => this.clockState.set(Date.now()), Math.min(next - now + 1, maxWaitCheckDelayMs));
      onCleanup(() => clearTimeout(timer));
    });

    this.liveSubscription.add(this.live.changed$.subscribe(change => this.onLiveChanged(change)));
    this.liveSubscription.add(this.live.read$.subscribe(read => this.onLiveRead(read)));
    this.liveSubscription.add(this.live.removed$.subscribe(removed => this.onLiveRemoved(removed)));
    this.liveSubscription.add(this.live.events$.subscribe(event => this.onLiveEvent(event)));
    this.liveSubscription.add(this.live.agentWork$.subscribe(change => this.onLiveAgentWork(change)));
    this.liveSubscription.add(this.live.resync$.subscribe(() => this.resync()));

    if (this.browser) {
      const update = () => this.pageVisibleState.set(this.document.visibilityState === 'visible' && this.document.hasFocus());
      const visible = () => {
        update();
        if (this.document.visibilityState === 'visible' && this.enabled()) {
          // Without live updates, or on another instance, coming back reloads the list.
          void this.refreshConversations();
        }
      };
      this.document.addEventListener('visibilitychange', visible);
      globalThis.addEventListener?.('focus', update);
      globalThis.addEventListener?.('blur', update);
      destroyRef.onDestroy(() => {
        this.document.removeEventListener('visibilitychange', visible);
        globalThis.removeEventListener?.('focus', update);
        globalThis.removeEventListener?.('blur', update);
      });
      update();
    }

    // Marks the open conversation as read while the user looks at it.
    effect(() => {
      this.activeIdState();
      this.threadInView();
      this.pageVisibleState();
      this.conversationsState();
      this.sessionsState();
      untracked(() => this.markActiveReadWhenSeen());
    });
  }

  /** Evaluates the access policy and loads the server status once. Safe to call repeatedly. */
  initialize(): Promise<void> {
    this.initialization ??= this.startInitialization();
    return this.initialization;
  }

  /** Reloads the server status, for example after the host changed the signed-in user. */
  async reloadStatus(): Promise<void> {
    const revision = ++this.statusRevision;
    if (this.accessGrantedState() !== true) {
      this.resetAccount();
      this.statusState.set(null);
      this.selectedAgentIdState.set(null);
      this.restorePanelOpenState.set(false);
      this.uiState.deactivate();
      return;
    }

    this.statusLoadingState.set(true);
    try {
      const restored = await this.uiState.activate();
      if (revision !== this.statusRevision) {
        return;
      }
      if (restored.changed) {
        this.resetAccount();
        this.statusState.set(null);
        this.selectedAgentIdState.set(restored.state.agentId);
        this.restorePanelOpenState.set(restored.state.panelOpen);
      }

      const status = await firstValueFrom(this.api.status());
      if (revision !== this.statusRevision) {
        return;
      }
      this.statusState.set(status);
      if (status.enabled) {
        this.selectAgentOfChat();
        this.startCollaboration(status);
        if (this.activeIdState() === null && restored.state.conversationId) {
          await this.loadConversation(restored.state.conversationId, true);
        }
      }
    } catch {
      // An unavailable assistant endpoint hides the assistant instead of showing an error.
      if (revision === this.statusRevision) {
        this.statusState.set(null);
      }
    } finally {
      if (revision === this.statusRevision) {
        this.statusLoadingState.set(false);
      }
    }
  }

  async refreshConversations(): Promise<void> {
    if (!this.enabled()) {
      return;
    }

    const revision = this.accountRevision;
    this.conversationsLoadingState.set(true);
    try {
      const page = await firstValueFrom(this.api.listConversations(1, conversationPageSize));
      if (revision === this.accountRevision) {
        this.conversationsState.set(page.items.map(item => this.withLocalState(item)));
        this.conversationsTotalState.set(page.total);
      }
    } catch (error) {
      if (revision === this.accountRevision) {
        this.setError(this.activeIdState(), error);
      }
    } finally {
      if (revision === this.accountRevision) {
        this.conversationsLoadingState.set(false);
      }
    }
  }

  /**
   * Chooses the agent for the next new conversation. Switching away from the open conversation's agent
   * starts a new one, and the unsent message goes along, as the agent picker sits in the composer; the
   * new conversation's own unsent text, when it has any, stays instead and the open conversation keeps
   * its message.
   */
  selectAgent(agentId: string): void {
    if (!this.agents().some(agent => agent.id === agentId)) {
      return;
    }

    this.selectedAgentIdState.set(agentId);
    this.uiState.update({ agentId });
    const active = this.activeConversation();
    if (active && active.agentId !== agentId) {
      this.startNewConversation();
      this.carryUnsentMessage(active.id);
    }
  }

  /**
   * Leaves the open conversation; the next message creates a new one. Turns of other
   * conversations keep running in the background. The agent of the left chat stays chosen only when a
   * new chat offers it too, so the picker shows the agent the next message goes to.
   */
  startNewConversation(): void {
    this.activeIdState.set(null);
    this.uiState.update({ conversationId: null });
    this.draftErrorState.set(null);
    this.selectAgentOfChat();
  }

  /**
   * Makes the next new chat a chat about `subject` (FB25), such as the project whose page the person has
   * open, or a chat without a subject again with `null`. It loads the agents of a chat about the subject
   * (`GET agents?subjectType=&subjectId=`), keeps the chosen agent when it works on the subject or
   * chooses the default or first one, and leaves the open conversation, as `startNewConversation` does.
   * The next message creates the chat with the subject; the server checks the person's role on it then
   * and on every later turn and read. The subject is for that one chat: once it exists, the next new chat
   * is about nothing in particular again. Resolves `false`, keeping the previous subject and showing the
   * error, when the server refuses the subject, for example with `assistant-subject-access-denied`, or
   * when the assistant is not available. Call it with `null` when the person leaves the page before
   * they sent anything.
   */
  async setChatSubject(subject: NhAssistantChatSubject | null): Promise<boolean> {
    const revision = ++this.subjectRevision;
    const accountRevision = this.accountRevision;
    if (!subject) {
      this.newChatSubjectState.set(null);
      this.subjectAgentsState.set([]);
      this.selectAgentOfChat();
      return true;
    }

    await this.initialize();
    if (!this.enabled() || revision !== this.subjectRevision || accountRevision !== this.accountRevision) {
      return false;
    }

    this.loadingSubjectRevision = revision;
    try {
      const agents = await firstValueFrom(this.api.agents(subject));
      if (revision !== this.subjectRevision || accountRevision !== this.accountRevision) {
        return false;
      }

      this.loadingSubjectRevision = null;
      this.newChatSubjectState.set({ ...subject });
      this.subjectAgentsState.set(agents);
      this.startNewConversation();
      this.selectInitialAgent(agents);
      return true;
    } catch (error) {
      if (revision === this.subjectRevision && accountRevision === this.accountRevision) {
        this.setError(null, error);
      }
      return false;
    } finally {
      if (this.loadingSubjectRevision === revision) {
        this.loadingSubjectRevision = null;
      }
    }
  }

  /** Opens a conversation; one that this tab already follows opens immediately. */
  async openConversation(conversationId: string): Promise<void> {
    await this.loadConversation(conversationId, false);
  }

  /**
   * Tells the store whether the host's own surface shows the open thread, for a layout of its own
   * without `nh-assistant-panel`. It is one surface among the registered ones: the thread is in view
   * (`threadInView`) while it or any of them shows it, so `false` never hides what a panel shows. Call
   * it with `false` when that surface stops showing the thread, for example when it is destroyed. A
   * layout with several surfaces of its own registers each with `registerThreadSurface` instead.
   */
  setViewing(viewing: boolean): void {
    this.viewingState.set(viewing);
  }

  /**
   * Registers one surface that can show the open thread; `nh-assistant-panel` registers itself, in the
   * drawer and in a page. The surface reports with `setShowing` whether it shows the thread and calls
   * `unregister` when it is destroyed. The thread is in view (`threadInView`) while any surface shows
   * it, so a drawer that opens and closes over a page that shows the thread, or one created after it,
   * leaves the page's thread in view, and a destroyed page no longer counts.
   */
  registerThreadSurface(): NhAssistantThreadSurface {
    const surface = {};
    let registered = true;
    const setShowing = (showing: boolean) => {
      this.showingSurfacesState.update(surfaces => {
        if (surfaces.has(surface) === showing) {
          return surfaces;
        }

        const next = new Set(surfaces);
        if (showing) {
          next.add(surface);
        } else {
          next.delete(surface);
        }
        return next;
      });
    };

    return {
      setShowing: showing => {
        if (registered) {
          setShowing(showing);
        }
      },
      unregister: () => {
        if (registered) {
          registered = false;
          setShowing(false);
        }
      }
    };
  }

  async deleteConversation(conversationId: string): Promise<void> {
    if (this.sessionsState().get(conversationId)?.streaming) {
      return;
    }

    const revision = this.accountRevision;
    try {
      await firstValueFrom(this.api.deleteConversation(conversationId), { defaultValue: undefined });
      if (revision !== this.accountRevision) {
        return;
      }
      this.forget(conversationId);
    } catch (error) {
      if (revision === this.accountRevision) {
        this.setError(this.activeIdState(), error);
      }
    }
  }

  /**
   * Sends a user message. Creates a conversation with the selected agent when none is open,
   * shows the message optimistically and applies the streamed events. Other conversations keep
   * their own turns. Resolves `false` when the message was not accepted. `files` are uploaded
   * attachments, such as `attachedFiles()`; once the message is accepted, the attachments of the
   * conversation leave the composer.
   */
  async send(text: string, files: readonly FileReference[] = []): Promise<boolean> {
    // Browsers only ask for notification permission during a user action such as this one.
    void this.push.onUserGesture().catch(() => undefined);
    return this.sendMessage(text, undefined, files);
  }

  /**
   * Sends immediately when the conversation accepts a message, otherwise appends to the
   * conversation's FIFO queue. A shown error alone does not hold a message back while nothing is
   * queued: the person asks again, for example after a failed turn. Queued messages still wait
   * for an explicit `resumeQueue` after Stop or a failure. A queued message keeps its `files`.
   * `preserveDraft` queues a consented follow-up even while idle, leaving the composer untouched.
   */
  async submit(text: string, files: readonly FileReference[] = [], preserveDraft = false): Promise<boolean> {
    const stopped = this.pausedQueuesState().has(this.activeIdState() ?? newConversationKey);
    if (!preserveDraft && this.canSend() && this.queuedMessages().length === 0 && !stopped && !this.submittingState()) {
      const revision = this.accountRevision;
      this.submittingState.set(true);
      try {
        return await this.send(text, files);
      } finally {
        if (revision === this.accountRevision && !this.destroyed) {
          this.submittingState.set(false);
        }
      }
    }
    const conversationId = this.activeIdState();
    const trimmed = text.trim();
    if (!conversationId || !this.canSubmit() || !trimmed || trimmed.length > (this.limits()?.maxMessageChars ?? Infinity)) {
      return false;
    }
    void this.push.onUserGesture().catch(() => undefined);
    const revision = this.accountRevision;
    const item: QueuedMessage = {
      id: createClientMessageId(),
      conversationId,
      text: trimmed,
      state: 'preparing',
      ...(files.length > 0 ? { files: [...files] } : {})
    };
    this.queuedState.update(items => [...items, item]);
    this.releaseAttachments(conversationId, files);
    const clientContext = await this.contextForMessage();
    if (revision !== this.accountRevision || this.destroyed) {
      return false;
    }
    this.queuedState.update(items => items.map(current => current.id === item.id
      ? { ...current, state: 'queued', clientContext } : current));
    return true;
  }

  /**
   * Asks for an adjustment of the last answer: sends `text`, the fixed message of the adjustment in the
   * person's language (`nh-assistant-answer-adjustments` supplies it), as the person's next message
   * through `send`, so it is an ordinary visible turn with their own rights. Resolves `false`, and sends
   * nothing, while `canAdjustAnswer()` is false or when the message is not accepted. The second use of
   * the same adjustment in this session offers once to make it permanent (`answerAdjustmentOffer`),
   * unless the person's preferences leave no step towards it.
   */
  async adjustAnswer(adjustment: NhAssistantAnswerAdjustment, text: string): Promise<boolean> {
    if (!this.canAdjustAnswer()) {
      return false;
    }

    const revision = this.accountRevision;
    // A confirmation of an earlier choice has been read by now.
    if (this.adjustmentOfferState()?.state === 'saved') {
      this.adjustmentOfferState.set(null);
    }
    const accepted = await this.send(text);
    if (!accepted || revision !== this.accountRevision || this.destroyed) {
      return false;
    }

    const count = (this.adjustmentCounts.get(adjustment) ?? 0) + 1;
    this.adjustmentCounts.set(adjustment, count);
    if (count >= 2 && !this.offeredAdjustments.has(adjustment) && this.adjustmentOfferState() === null) {
      void this.offerAdjustment(adjustment, revision);
    }

    return true;
  }

  /**
   * Makes the offered adjustment permanent: reads the preferences that apply to the person, moves the
   * matching one a step (`nhAssistantAdjustedPreferences`) and saves them through the preferences API.
   * The offer then confirms it (`saved`), or says that it could not be stored (`failed`) and stays.
   */
  async acceptAnswerAdjustmentOffer(): Promise<void> {
    const offer = this.adjustmentOfferState();
    if (!offer || (offer.state !== 'offered' && offer.state !== 'failed')) {
      return;
    }

    const revision = this.accountRevision;
    this.adjustmentOfferState.set({ adjustment: offer.adjustment, state: 'saving' });
    let state: NhAssistantAnswerAdjustmentOffer['state'] = 'saved';
    try {
      const adjusted = nhAssistantAdjustedPreferences(await firstValueFrom(this.api.getPreferences()), offer.adjustment);
      if (adjusted) {
        await firstValueFrom(this.api.updatePreferences(adjusted));
      }
    } catch {
      state = 'failed';
    }
    if (revision === this.accountRevision && !this.destroyed) {
      this.adjustmentOfferState.set({ adjustment: offer.adjustment, state });
    }
  }

  /** Closes the offer, or its confirmation, without changing a preference; it is not made again this session. */
  dismissAnswerAdjustmentOffer(): void {
    if (this.adjustmentOfferState()?.state !== 'saving') {
      this.adjustmentOfferState.set(null);
    }
  }

  /** Offers to make the adjustment permanent when the person's preferences leave a step towards it. */
  private async offerAdjustment(adjustment: NhAssistantAnswerAdjustment, revision: number): Promise<void> {
    this.offeredAdjustments.add(adjustment);
    try {
      const preferences = await firstValueFrom(this.api.getPreferences());
      if (revision === this.accountRevision && !this.destroyed && this.adjustmentOfferState() === null
        && nhAssistantAdjustedPreferences(preferences, adjustment) !== null) {
        this.adjustmentOfferState.set({ adjustment, state: 'offered' });
      }
    } catch {
      // Without the preferences there is nothing to offer; the adjustment itself was sent.
    }
  }

  /** Edits an unsent queued message without replacing the composer's current draft. */
  updateQueuedMessage(id: string, text: string): boolean {
    const trimmed = text.trim();
    if (!trimmed || trimmed.length > (this.limits()?.maxMessageChars ?? Infinity)
      || !this.queuedMessages().some(item => item.id === id && item.state !== 'sending')) {
      return false;
    }
    this.queuedState.update(items => items.map(item => item.id === id ? { ...item, text: trimmed } : item));
    return true;
  }

  removeQueuedMessage(id: string): void {
    this.queuedState.update(items => items.filter(item => item.id !== id
      || item.conversationId !== this.activeIdState() || item.state === 'sending'));
  }

  /** Pauses automatic dispatch while keeping all unsent messages available. */
  pauseQueue(): void {
    const conversationId = this.activeIdState();
    if (conversationId) {
      this.pausedQueuesState.update(paused => new Set([...paused, conversationId]));
    }
  }

  /** Explicitly resumes after Stop or a failure; approval decisions remain separate. */
  resumeQueue(): void {
    const conversationId = this.activeIdState();
    if (!conversationId) {
      return;
    }
    this.pausedQueuesState.update(paused => new Set([...paused].filter(id => id !== conversationId)));
    this.patchSession(conversationId, session => ({ ...session, error: null }));
    this.queuedState.update(items => items.map(item => item.conversationId === conversationId && item.state === 'failed'
      ? { ...item, state: 'queued' } : item));
  }

  /** Prioritizes a queued correction and waits for confirmed cancellation before dispatch. */
  async steerQueuedMessage(id: string): Promise<void> {
    const item = this.queuedState().find(message => message.id === id && message.conversationId === this.activeIdState());
    if (!item || item.state !== 'queued' || !this.canSteer()) {
      return;
    }
    this.steeringState.set(id);
    this.queuedState.update(items => [item, ...items.filter(message => message.id !== id)]);
    this.resumeQueue();
    try {
      await this.cancelConversation(item.conversationId);
    } finally {
      if (this.steeringState() === id && this.sessionsState().get(item.conversationId)?.error) {
        this.steeringState.set(null);
      }
    }
  }

  private async dispatchQueued(item: QueuedMessage): Promise<void> {
    const revision = this.accountRevision;
    this.queueDispatchState.set(item.id);
    this.queuedState.update(items => items.map(current => current.id === item.id ? { ...current, state: 'sending' } : current));
    const accepted = await this.sendMessage(item.text, item, item.files ?? []);
    if (revision !== this.accountRevision || this.destroyed) {
      return;
    }
    this.queuedState.update(items => accepted ? items.filter(current => current.id !== item.id)
      : items.map(current => current.id === item.id ? { ...current, state: 'failed' } : current));
    if (!accepted) {
      this.pausedQueuesState.update(paused => new Set([...paused, item.conversationId]));
    }
    this.queueDispatchState.set(null);
  }

  private async sendMessage(text: string, queued: QueuedMessage | undefined, files: readonly FileReference[]): Promise<boolean> {
    const trimmed = text.trim();
    const accountRevision = this.accountRevision;
    await this.initialize();
    await this.reloadStatus();
    if (accountRevision !== this.accountRevision || this.destroyed) {
      return false;
    }
    let conversation = queued ? this.sessionsState().get(queued.conversationId)?.conversation ?? null : this.activeConversation();
    const session = queued ? this.sessionsState().get(queued.conversationId) : null;
    const available = queued ? this.enabled() && !this.pausedQueuesState().has(queued.conversationId)
      && acceptsMessage(conversation, this.clockState()) && !session?.streaming
      && !session?.deciding && this.agents().some(agent => agent.id === conversation?.agentId) : this.canSend();
    const maxChars = this.limits()?.maxMessageChars ?? Number.MAX_SAFE_INTEGER;
    if (trimmed.length === 0 || trimmed.length > maxChars || !available) {
      return false;
    }

    this.sendingState.set(conversation?.id ?? newConversationKey);
    if (!queued) {
      this.restoredDraftState.set(null);
    }
    this.draftErrorState.set(null);

    if (!conversation) {
      conversation = await this.createConversation();
      if (!conversation) {
        if (accountRevision === this.accountRevision) {
          this.sendingState.set(null);
          this.restoredDraftState.set(text);
          if (!queued) {
            this.keepRefusedMessage(newConversationKey, text);
          }
        }
        return false;
      }
      this.sendingState.set(conversation.id);
    }

    const clientContext = queued ? queued.clientContext : await this.contextForMessage();
    if (accountRevision !== this.accountRevision) {
      return false;
    }
    const conversationId = conversation.id;
    const clientMessageId = createClientMessageId();
    const previousStatus = conversation.status;
    // A chat accepts a message while it waits only when the wait passed its lifetime; the server then
    // closes what it waited for, which the client reads again once the turn ended.
    const closesWait = previousStatus === 'waiting-for-approval';
    const parts: MessagePart[] = [
      { type: 'text', text: trimmed },
      ...files.map(file => ({ type: 'file' as const, name: file.name, mediaType: file.mediaType, size: file.size }))
    ];
    this.patchSession(conversationId, session => ({
      ...session,
      error: null,
      notice: null,
      conversation: {
        ...session.conversation,
        status: 'running',
        messages: [
          ...session.conversation.messages,
          {
            id: clientMessageId,
            role: 'user',
            createdAt: new Date().toISOString(),
            parts,
            authorActorId: session.conversation.currentActorId ?? null
          }
        ]
      }
    }));
    this.patchSummary(conversationId, { status: 'running', updatedAt: new Date().toISOString() });

    return new Promise<boolean>(resolve => {
      this.pendingSendResolves.set(conversationId, resolve);
      let started = false;
      let failedAfterStart = false;
      let waitsForRun = false;

      this.runStream(conversationId, this.api.sendMessage(conversationId, {
        text: trimmed,
        clientMessageId,
        ...(this.config.screenshots === true && !queued && this.uploads()?.acceptedMediaTypes.includes('image/png')
          ? { pageScreenshotAvailable: true } : {}),
        ...(clientContext === undefined ? {} : { clientContext }),
        ...(files.length > 0 ? { files: [...files] } : {}),
        ...this.clientToolIds()
      }), {
        next: event => {
          if (event.type === 'message.queued') {
            // An agent's run works in the thread: the message, with its files, waits for the next run,
            // which adds it to the thread. Until then the notice says so.
            waitsForRun = true;
            this.removeMessage(conversationId, clientMessageId, previousStatus);
            this.releaseAttachments(conversationId, files);
            this.patchSession(conversationId, session => ({ ...session, notice: messageQueuedNotice(files.length) }));
            resolve(true);
            return;
          }
          if (event.type === 'error' && !started) {
            this.removeMessage(conversationId, clientMessageId, previousStatus);
            if (!queued && this.activeIdState() === conversationId) {
              this.restoredDraftState.set(text);
            }
            if (!queued) {
              // The refused message is the person's own text again, also in a conversation they left meanwhile.
              this.keepRefusedMessage(conversationId, text);
            }
            this.patchSession(conversationId, session => ({ ...session, error: event.data }));
            resolve(false);
            return;
          }

          if (event.type === 'turn.started') {
            started = true;
            // The message carries the files now; they leave the composer.
            this.releaseAttachments(conversationId, files);
            resolve(true);
          }
          if (event.type === 'error') {
            failedAfterStart = true;
          }

          this.applyEvent(conversationId, event, clientMessageId);
        },
        complete: () => {
          this.pendingSendResolves.delete(conversationId);
          resolve(started || waitsForRun);
          // A waiting message started no turn here: the thread's own state comes from the server, as
          // does the question or approval that an expired wait closed.
          this.afterTurn(conversationId, failedAfterStart || waitsForRun || closesWait);
        }
      });
      this.sendingState.set(null);
    });
  }

  /**
   * Approves or rejects an approval of the open conversation: `approvalId`, or the pending approval
   * when it is left out. A proposal of an agent's run is decided with its proposal hash through the
   * agent-run endpoint; other approvals resume their turn as a stream. `leave` leaves a consulted
   * agent's proposal that has a `consultation.leaveRoute` for the subject's approvers; it resumes the
   * turn like a decision and reads the conversation again, which then names the proposal that waits
   * at the subject. Ignores calls the current user may not make, `leave` for other approvals and
   * repeated calls while a decision is in flight.
   */
  decide(decision: ApprovalDecision, reason?: string, approvalId?: string): void {
    const session = this.activeSession();
    const conversation = session?.conversation;
    if (!session || !conversation || session.deciding || session.streaming) {
      return;
    }
    const approval = approvalId
      ? pendingApprovalParts(conversation).find(part => part.approvalId === approvalId) ?? null
      : conversation.pendingApproval;
    if (!approval || this.approvalRights().get(approval.approvalId)?.canDecide !== true) {
      return;
    }

    if (decision === 'leave' && !approval.consultation?.leaveRoute) {
      // Only a consulted agent's proposal with a route at the subject can be left for its approvers.
      return;
    }

    const proposal = conversation.thread?.decisions.find(item => item.approvalId === approval.approvalId);
    if (proposal?.runId) {
      if (decision !== 'leave') {
        void this.decideProposal(conversation.id, approval, decision, reason);
      }
      return;
    }
    if (conversation.pendingApproval?.approvalId !== approval.approvalId) {
      // Only the approval the conversation waits for resumes a turn.
      return;
    }

    const conversationId = conversation.id;
    this.patchSession(conversationId, current => ({ ...current, deciding: true, error: null, notice: null }));

    let accepted = false;
    let failed = false;
    const request = { decision, expectedProposalHash: approval.proposalHash, ...(reason ? { reason } : {}), ...this.clientToolIds() };

    this.runStream(conversationId, this.api.decideApproval(conversationId, approval.approvalId, request), {
      next: event => {
        if (!accepted && event.type !== 'error') {
          accepted = true;
          this.patchSession(conversationId, current => ({
            ...current,
            conversation: applyNhAssistantApprovalDecision(current.conversation, approval.approvalId, decision)
          }));
        }
        if (event.type === 'error') {
          failed = true;
          if (!accepted) {
            this.patchSession(conversationId, current => ({ ...current, error: event.data }));
            return;
          }
        }

        this.applyEvent(conversationId, event);
      },
      complete: () => {
        this.patchSession(conversationId, current => ({ ...current, deciding: false }));
        // A proposal left for the subject's approvers names the one that waits there only once read again.
        this.afterTurn(conversationId, failed || decision === 'leave');
      }
    });
  }

  /**
   * Answers the question the open chat waits for with the choice at `choice` and streams the resumed
   * turn, as a decision does. Ignores another question, a question addressed to someone else, a choice
   * the question does not offer and calls while a turn or a decision is in flight. A refused answer,
   * such as an expired question, shows its error and reads the conversation again.
   */
  answerQuestion(questionId: string, choice: number): void {
    const session = this.activeSession();
    const conversation = session?.conversation;
    if (!session || !conversation || session.deciding || session.streaming || !this.canAnswer()) {
      return;
    }
    const question = conversation.pendingQuestion;
    if (!question || question.questionId !== questionId || !Number.isInteger(choice) || choice < 0 || choice >= question.choices.length) {
      return;
    }

    const conversationId = conversation.id;
    this.patchSession(conversationId, current => ({ ...current, deciding: true, error: null, notice: null }));

    let accepted = false;
    let failed = false;
    this.runStream(conversationId, this.api.answerQuestion(conversationId, questionId, { choice, ...this.clientToolIds() }), {
      next: event => {
        if (!accepted && event.type !== 'error') {
          accepted = true;
          this.patchSession(conversationId, current => ({
            ...current,
            conversation: applyNhAssistantQuestionAnswer(current.conversation, questionId, choice)
          }));
        }
        if (event.type === 'error') {
          failed = true;
          if (!accepted) {
            this.patchSession(conversationId, current => ({ ...current, error: event.data }));
            return;
          }
        }

        this.applyEvent(conversationId, event);
      },
      complete: () => {
        this.patchSession(conversationId, current => ({ ...current, deciding: false }));
        // An expired question released the conversation; reading it again shows that.
        this.afterTurn(conversationId, failed);
      }
    });
  }

  /**
   * Answers the request for input of an MCP server that the open chat's running turn waits for:
   * `accept` with the form's values, or for a link that the person finished the server's page,
   * `decline` or `cancel`. The answer goes to the server through the waiting tool call, and the
   * turn's own stream continues. Ignores a request that no longer waits, one for another person and a
   * second answer while one is sent; a refused answer shows its error.
   */
  async answerElicitation(
    elicitationId: string,
    action: ElicitationAction,
    content?: Record<string, string | number | boolean> | null
  ): Promise<void> {
    const conversation = this.activeSession()?.conversation;
    const part = conversation?.messages
      .flatMap(message => message.parts)
      .find(item => item.type === 'elicitation' && item.elicitationId === elicitationId);
    if (!conversation
      || part?.type !== 'elicitation'
      || part.status !== 'pending'
      || part.addresseeActorId !== conversation.currentActorId
      || this.answeringElicitationState() !== null) {
      return;
    }

    const conversationId = conversation.id;
    const revision = this.accountRevision;
    this.answeringElicitationState.set(elicitationId);
    this.patchSession(conversationId, current => ({ ...current, error: null }));
    try {
      await firstValueFrom(
        this.api.answerElicitation(conversationId, elicitationId, {
          action,
          ...(action === 'accept' && content ? { content } : {})
        }),
        { defaultValue: undefined });
    } catch (error) {
      if (revision === this.accountRevision) {
        this.setError(conversationId, error);
      }
    } finally {
      this.answeringElicitationState.set(null);
    }
  }

  /**
   * Decides a proposal of an agent's run with `POST approvals/{id}/decisions`. An approved deferred
   * proposal executes later as a background operation; an inline one wakes the waiting run. The
   * reloaded snapshot shows the outcome and the proposals that remain open.
   */
  private async decideProposal(
    conversationId: string,
    approval: ApprovalPart,
    decision: AgentProposalDecision,
    reason?: string
  ): Promise<void> {
    const revision = this.accountRevision;
    this.patchSession(conversationId, session => ({ ...session, deciding: true, error: null, notice: null }));
    try {
      const proposal = await firstValueFrom(this.agentRuns.decide(approval, decision, reason));
      if (revision === this.accountRevision) {
        if (decision === 'reject' && proposal.status === 'rejected' && proposal.canGiveFeedback === true) {
          this.feedbackApprovalsState.update(approvals => new Set(approvals).add(approval.approvalId));
        }
        this.patchSession(conversationId, session => ({
          ...session,
          conversation: applyProposalDecision(session.conversation, approval.approvalId, proposal.status)
        }));
      }
    } catch (error) {
      if (revision === this.accountRevision) {
        this.setError(conversationId, error);
      }
    } finally {
      if (revision === this.accountRevision) {
        this.patchSession(conversationId, session => ({ ...session, deciding: false }));
        await this.reloadSession(conversationId);
      }
    }
  }

  /**
   * Resolves an uncertain hand-off in the open chat that the current user approved (`canResolve`):
   * `hand-to-application` hands it to the application again with a new report deadline,
   * `mark-resolved` confirms its outcome. The conversation the server returns replaces the shown one.
   * Ignores approvals the user may not resolve and calls while a decision or a turn is in flight.
   */
  async resolveApproval(approvalId: string, resolution: ApprovalResolution, reason?: string): Promise<void> {
    const session = this.activeSession();
    const conversation = session?.conversation;
    if (!session || !conversation || session.deciding || session.streaming
      || !resolvableApprovalParts(conversation).some(part => part.approvalId === approvalId)) {
      return;
    }

    const conversationId = conversation.id;
    const revision = this.accountRevision;
    this.patchSession(conversationId, current => ({ ...current, deciding: true, error: null, notice: null }));
    try {
      const resolved = await firstValueFrom(this.api.resolveApproval(conversationId, approvalId, {
        action: resolution,
        ...(reason ? { reason } : {})
      }));
      if (revision === this.accountRevision) {
        this.upsertSession(resolved);
      }
    } catch (error) {
      if (revision === this.accountRevision) {
        this.setError(conversationId, error);
      }
    } finally {
      if (revision === this.accountRevision) {
        this.patchSession(conversationId, current => ({ ...current, deciding: false }));
      }
    }
  }

  /** Asks the server to stop the running turn or to abandon a waiting approval of the open conversation. */
  async cancel(): Promise<void> {
    const conversationId = this.activeIdState();
    if (conversationId) {
      this.pauseQueue();
      await this.cancelConversation(conversationId);
    }
  }

  private async cancelConversation(conversationId: string): Promise<void> {
    const session = this.sessionsState().get(conversationId);
    const conversation = session?.conversation;
    if (!session || !conversation || (conversation.status === 'idle' && !session.streaming)) {
      return;
    }

    const revision = this.accountRevision;
    try {
      await firstValueFrom(this.api.cancel(conversationId), { defaultValue: undefined });
    } catch (error) {
      if (revision === this.accountRevision) {
        this.setError(conversationId, error);
      }
      return;
    }

    if (revision !== this.accountRevision) {
      return;
    }

    if (!this.sessionsState().get(conversationId)?.streaming) {
      await this.reloadSession(conversationId);
      return;
    }

    // The server ends the stream with turn.completed(cancelled); stop waiting if it does not.
    clearTimeout(this.cancelTimers.get(conversationId));
    this.cancelTimers.set(conversationId, setTimeout(() => {
      this.cancelTimers.delete(conversationId);
      if (this.sessionsState().get(conversationId)?.streaming) {
        this.streams.get(conversationId)?.unsubscribe();
        this.streams.delete(conversationId);
        this.patchSession(conversationId, current => ({ ...current, streaming: false, deciding: false, writingMessageId: null }));
        void this.reloadSession(conversationId);
      }
    }, cancelGracePeriodMs));
  }

  /** Joins a shared conversation with an invitation link and opens it. Resolves `false` on failure. */
  async joinConversation(conversationId: string, token: string): Promise<boolean> {
    await this.initialize();
    const revision = this.accountRevision;
    try {
      const conversation = await firstValueFrom(this.api.joinConversation(conversationId, token));
      if (revision !== this.accountRevision) {
        return false;
      }
      this.upsertSession(conversation);
      this.setActive(conversation.id, conversation.agentId);
      void this.refreshConversations();
      return true;
    } catch (error) {
      if (revision === this.accountRevision) {
        this.startNewConversation();
        this.setError(null, error);
      }
      return false;
    }
  }

  /** Owner only: creates a new invitation link for the open conversation and returns its token. */
  async createShareLink(): Promise<string | null> {
    const conversationId = this.activeIdState();
    if (!conversationId) {
      return null;
    }
    try {
      const link = await firstValueFrom(this.api.createShareLink(conversationId));
      this.patchSession(conversationId, session => ({
        ...session,
        conversation: { ...session.conversation, shareToken: link.token }
      }));
      return link.token;
    } catch (error) {
      this.setError(conversationId, error);
      return null;
    }
  }

  /** Owner only: the invitation link of the open conversation stops working. */
  async revokeShareLink(): Promise<boolean> {
    const conversationId = this.activeIdState();
    if (!conversationId) {
      return false;
    }
    try {
      await firstValueFrom(this.api.revokeShareLink(conversationId), { defaultValue: undefined });
      this.patchSession(conversationId, session => ({
        ...session,
        conversation: { ...session.conversation, shareToken: null }
      }));
      return true;
    } catch (error) {
      this.setError(conversationId, error);
      return false;
    }
  }

  /** Owner only: searches the application's directory for people to invite to the open conversation. */
  async searchParticipantCandidates(query: string): Promise<DirectoryEntry[]> {
    const conversationId = this.activeIdState();
    if (!conversationId || query.trim().length < 2) {
      return [];
    }
    try {
      return await firstValueFrom(this.api.searchParticipantCandidates(conversationId, query.trim()));
    } catch (error) {
      this.setError(conversationId, error);
      return [];
    }
  }

  /** Owner only: invites a person from the directory to the open conversation. */
  async inviteParticipant(actorId: string): Promise<boolean> {
    const conversationId = this.activeIdState();
    if (!conversationId) {
      return false;
    }
    try {
      await firstValueFrom(this.api.inviteParticipant(conversationId, actorId), { defaultValue: undefined });
      await this.reloadSession(conversationId);
      return true;
    } catch (error) {
      this.setError(conversationId, error);
      return false;
    }
  }

  /**
   * The owner removes a participant of the open conversation; with the current user's own id a
   * participant leaves it.
   */
  async removeParticipant(actorId: string): Promise<boolean> {
    const conversation = this.activeConversation();
    if (!conversation) {
      return false;
    }
    try {
      await firstValueFrom(this.api.removeParticipant(conversation.id, actorId), { defaultValue: undefined });
      if (actorId === conversation.currentActorId) {
        this.forget(conversation.id);
      } else {
        await this.reloadSession(conversation.id);
      }
      return true;
    } catch (error) {
      this.setError(conversation.id, error);
      return false;
    }
  }

  clearError(): void {
    const activeId = this.activeIdState();
    if (activeId === null) {
      this.draftErrorState.set(null);
      return;
    }
    this.patchSession(activeId, session => ({ ...session, error: null }));
  }

  clearNotice(): void {
    const activeId = this.activeIdState();
    if (activeId !== null) {
      this.patchSession(activeId, session => ({ ...session, notice: null }));
    }
  }

  /** Persists only drawer visibility, never the page context, a message draft or an unsent message. */
  setPanelOpen(open: boolean): void {
    this.restorePanelOpenState.set(open);
    this.uiState.update({ panelOpen: open });
  }

  /** Reads the host's page context again so the chip shows what the next message sends. */
  async refreshPageContext(): Promise<void> {
    const revision = this.accountRevision;
    const context = await this.readPageContext();
    if (revision === this.accountRevision) {
      this.pageContextState.set(context ?? null);
    }
  }

  /** Leaves the page context out of the next message only, or includes it again. */
  setPageContextExcluded(excluded: boolean): void {
    this.pageContextExcludedState.set(excluded);
  }

  /**
   * Gives the page context of the messages sent from now on in place of the config's `getPageContext`,
   * for a component that shows the chat about one object, such as the agent builder on an agent's page.
   * The context is validated and truncated as the getter's is, and the chip shows it; the person can
   * still leave it out of one message. `null` gives the page context back to `getPageContext`. The
   * component that sets it clears it when it goes, so another page never sends it.
   */
  setPageContextOverride(context: ClientContext | null): void {
    this.pageContextOverrideState.set(context);
    void this.refreshPageContext();
  }

  /**
   * Puts a prepared message in the composer without sending it, for example a brief that the person
   * reviews and then sends. The text is trimmed and capped at the server's `maxMessageChars`. The
   * composer keeps what the person already typed unless `replace` is set: the open conversation's
   * `unsentMessage()` when it is their own text, and a message the server did not accept, which waits
   * for the composer, as well. An unsent prepared draft the person did not change gives way. The drawer
   * and a panel in a page (`mode="page"`) share the draft: the composer that shows next takes it.
   * Returns `false`, and changes nothing, while the assistant is not available (call it after
   * `initialize()`), for empty text and when the person's own text keeps its place.
   */
  setDraft(text: string, options: NhAssistantDraftOptions = {}): boolean {
    const replace = options.replace === true;
    const draft = capDraft(text.trim(), this.limits()?.maxMessageChars);
    if (!this.enabled() || draft.length === 0) {
      return false;
    }
    if (!replace && typeof this.restoredDraftState() === 'string') {
      // The person's own message that the server did not accept still waits for the composer.
      return false;
    }
    if (!replace && isOwnText(this.unsentMessage())) {
      // What the person typed in this conversation stays, also while no composer shows it.
      return false;
    }

    this.restoredDraftState.set({ text: draft, replace });
    return true;
  }

  /**
   * Keeps what the composer holds as the unsent message of the open conversation, or of the new
   * conversation while none is open; `null` or empty text forgets it, as after sending. The panel calls
   * it with the composer's `unsentChange`; the text stays as it is, untrimmed, in this tab's memory only.
   */
  keepUnsentMessage(message: NhAssistantUnsentMessage | null): void {
    this.setUnsentMessage(this.activeIdState() ?? newConversationKey, message);
  }

  /** Returns and clears the text the composer took: a message that was not accepted, or a draft. */
  consumeRestoredDraft(): string | null {
    const draft = this.restoredDraftState();
    this.restoredDraftState.set(null);
    return typeof draft === 'string' || draft === null ? draft : draft.text;
  }

  /**
   * Attaches files to the next message of the open conversation and uploads them at once. Each
   * file is checked first against `uploads()`: the most files of one message, the accepted media
   * types and the largest size; a file that fails stays as a failed attachment with its code and
   * is never uploaded. A new conversation is created first, because an upload belongs to one.
   */
  async attach(files: readonly File[]): Promise<void> {
    const uploads = this.uploads();
    if (!uploads || files.length === 0) {
      return;
    }

    const revision = this.accountRevision;
    const key = this.activeIdState() ?? newConversationKey;
    let attached = this.attachmentsOf(key).filter(attachment => attachment.state !== 'failed').length;
    const added: NhAssistantAttachment[] = [];
    const pending: { attachment: NhAssistantAttachment; content: Blob }[] = [];
    for (const file of files) {
      const mediaType = nhAssistantMediaTypeOf(file, uploads.acceptedMediaTypes, uploads.mappedExtensions);
      const problem = nhAssistantFileProblem(file, mediaType, uploads, attached);
      const attachment: NhAssistantAttachment = {
        id: createClientMessageId(),
        name: file.name,
        mediaType,
        size: file.size,
        state: problem ? 'failed' : 'uploading',
        progress: 0,
        file: null,
        error: problem ? clientError(problem) : null
      };
      added.push(attachment);
      if (!problem) {
        attached++;
        // The upload declares the media type the check accepted, also when the browser gave none.
        pending.push({ attachment, content: file.slice(0, file.size, mediaType) });
      }
    }
    this.patchAttachments(key, attachments => [...attachments, ...added]);
    if (pending.length === 0) {
      return;
    }

    let conversationId = this.activeIdState();
    if (conversationId === null) {
      this.attachmentConversation ??= this.createConversation().finally(() => {
        this.attachmentConversation = null;
      });
      const conversation = await this.attachmentConversation;
      if (revision !== this.accountRevision || this.destroyed) {
        return;
      }
      if (!conversation) {
        const error = this.draftErrorState() ?? clientError(NhAssistantClientErrorCodes.server);
        this.patchAttachments(key, attachments => attachments.map(attachment => pending.some(item => item.attachment.id === attachment.id)
          ? { ...attachment, state: 'failed', error }
          : attachment));
        return;
      }
      conversationId = conversation.id;
      this.moveAttachments(key, conversationId);
    }

    for (const { attachment, content } of pending) {
      this.startUpload(conversationId, attachment, content);
    }
  }

  /** Removes an attachment of the next message; an upload in progress stops. */
  removeAttachment(attachmentId: string): void {
    this.uploadSubscriptions.get(attachmentId)?.unsubscribe();
    this.uploadSubscriptions.delete(attachmentId);
    this.attachmentsState.update(all => {
      const next = new Map<string, readonly NhAssistantAttachment[]>();
      for (const [key, attachments] of all) {
        const kept = attachments.filter(attachment => attachment.id !== attachmentId);
        if (kept.length > 0) {
          next.set(key, kept);
        }
      }
      return next;
    });
  }

  private startUpload(conversationId: string, attachment: NhAssistantAttachment, content: Blob): void {
    const revision = this.accountRevision;
    const update = (change: Partial<NhAssistantAttachment>) => {
      if (revision === this.accountRevision) {
        this.patchAttachments(conversationId, attachments => attachments.map(item => item.id === attachment.id ? { ...item, ...change } : item));
      }
    };
    const subscription = this.api.uploadFile(conversationId, content, attachment.name).subscribe({
      next: event => {
        if (event.type === 'progress') {
          update({ progress: event.total > 0 ? Math.min(1, event.loaded / event.total) : 0 });
          return;
        }
        update({ state: 'uploaded', progress: 1, file: event.file });
      },
      error: error => {
        this.uploadSubscriptions.delete(attachment.id);
        update({ state: 'failed', error: error instanceof NhAssistantApiError
          ? { code: error.code, messageKey: error.messageKey }
          : clientError(NhAssistantClientErrorCodes.server) });
      },
      complete: () => this.uploadSubscriptions.delete(attachment.id)
    });
    if (!subscription.closed) {
      this.uploadSubscriptions.set(attachment.id, subscription);
    }
  }

  private attachmentsOf(key: string): readonly NhAssistantAttachment[] {
    return this.attachmentsState().get(key) ?? [];
  }

  private patchAttachments(
    key: string,
    update: (attachments: readonly NhAssistantAttachment[]) => readonly NhAssistantAttachment[]
  ): void {
    this.attachmentsState.update(all => {
      const next = new Map(all);
      const attachments = update(all.get(key) ?? []);
      if (attachments.length > 0) {
        next.set(key, attachments);
      } else {
        next.delete(key);
      }
      return next;
    });
  }

  /** Moves the attachments of a new conversation to the conversation that was created for them. */
  private moveAttachments(from: string, to: string): void {
    const moving = this.attachmentsOf(from);
    this.patchAttachments(from, () => []);
    this.patchAttachments(to, attachments => [...attachments, ...moving]);
  }

  /** Keeps or, for `null` and empty text, forgets the unsent message of one conversation. */
  private setUnsentMessage(key: string, message: NhAssistantUnsentMessage | null): void {
    const text = message?.text ?? '';
    const prepared = message?.prepared === true;
    this.unsentState.update(all => {
      const current = all.get(key);
      if (text.length === 0) {
        if (!current) {
          return all;
        }
        const next = new Map(all);
        next.delete(key);
        return next;
      }
      if (current?.text === text && current.prepared === prepared) {
        return all;
      }
      const next = new Map(all);
      next.set(key, { text, prepared });
      return next;
    });
  }

  /** A message the server did not accept becomes the person's own unsent text of its conversation again. */
  private keepRefusedMessage(key: string, text: string): void {
    this.setUnsentMessage(key, { text, prepared: false });
  }

  /**
   * Moves an unsent message to another conversation: the new conversation's text into the conversation
   * created for it, or the open conversation's text into a new chat with another agent. The target's own
   * text is never overwritten; a prepared draft there gives way.
   */
  private moveUnsentMessage(from: string, to: string): void {
    const moving = this.unsentState().get(from);
    if (!moving || from === to || isOwnText(this.unsentState().get(to) ?? null)) {
      return;
    }
    this.setUnsentMessage(from, null);
    this.setUnsentMessage(to, moving);
  }

  /** The agent picker sits in the composer: a new chat with another agent takes the unsent message along. */
  private carryUnsentMessage(from: string): void {
    this.moveUnsentMessage(from, newConversationKey);
  }

  /**
   * The attachments a message took leave the composer, and with them the failed ones; files that
   * still upload stay for the next message.
   */
  private releaseAttachments(conversationId: string, files: readonly FileReference[]): void {
    const sent = new Set(files.map(file => file.id));
    this.patchAttachments(conversationId, attachments => attachments.filter(attachment =>
      attachment.state === 'uploading' || (attachment.state === 'uploaded' && !sent.has(attachment.file?.id ?? ''))));
  }

  /** Stops the uploads of a conversation, or of every conversation, and forgets their attachments. */
  private dropAttachments(conversationId?: string): void {
    for (const [key, attachments] of this.attachmentsState()) {
      if (conversationId !== undefined && key !== conversationId) {
        continue;
      }
      for (const attachment of attachments) {
        this.uploadSubscriptions.get(attachment.id)?.unsubscribe();
        this.uploadSubscriptions.delete(attachment.id);
      }
    }
    if (conversationId === undefined) {
      this.attachmentsState.set(new Map());
    } else {
      this.patchAttachments(conversationId, () => []);
    }
  }

  private async loadConversation(conversationId: string, restoring: boolean): Promise<void> {
    if (this.sessionsState().has(conversationId)) {
      const session = this.sessionsState().get(conversationId)!;
      const offered = this.agents().some(agent => agent.id === session.conversation.agentId);
      this.setActive(conversationId, offered ? session.conversation.agentId : undefined);
      return;
    }
    if (this.activeIdState() === conversationId) {
      return;
    }

    const revision = this.accountRevision;
    this.conversationLoadingState.set(true);
    this.draftErrorState.set(null);
    try {
      const conversation = await firstValueFrom(this.api.getConversation(conversationId));
      if (revision !== this.accountRevision) {
        return;
      }
      // A chat about a subject may be with an agent offered only for such chats; the agents of its
      // subject say whether the person may still use it (FB25).
      if (conversation.subject && !this.agents().some(agent => agent.id === conversation.agentId)) {
        await this.rememberSubjectAgents(conversation.subject);
        if (revision !== this.accountRevision) {
          return;
        }
      }
      // An agent's thread about a subject opens for whoever the server lets read it, also for an
      // agent kept out of the chat, such as one run by hand; it is never chosen for a new chat.
      const offered = this.agents().some(agent => agent.id === conversation.agentId);
      if (!offered && conversation.kind !== 'thread') {
        this.uiState.update({ conversationId: null });
        return;
      }
      this.upsertSession(conversation);
      this.setActive(conversationId, offered ? conversation.agentId : undefined);
    } catch (error) {
      if (revision !== this.accountRevision) {
        return;
      }
      if (error instanceof NhAssistantApiError && (error.status === 403 || error.status === 404)) {
        this.uiState.update({ conversationId: null });
      }
      if (!restoring) {
        this.setError(null, error);
      }
    } finally {
      if (revision === this.accountRevision) {
        this.conversationLoadingState.set(false);
      }
    }
  }

  private setActive(conversationId: string | null, agentId?: string): void {
    this.activeIdState.set(conversationId);
    if (agentId) {
      this.selectedAgentIdState.set(agentId);
    }
    this.uiState.update(agentId ? { conversationId, agentId } : { conversationId });
  }

  /**
   * Page context for one message: `undefined` omits the field (no getter, getter failed or
   * invalid shape), `null` sends an explicit "none" (no context or left out by the user).
   */
  private async contextForMessage(): Promise<ClientContext | null | undefined> {
    if (!this.config.getPageContext && this.pageContextOverrideState() === null) {
      return undefined;
    }

    if (this.pageContextExcludedState()) {
      this.pageContextExcludedState.set(false);
      return null;
    }

    const revision = this.accountRevision;
    const context = await this.readPageContext();
    if (revision === this.accountRevision) {
      this.pageContextState.set(context ?? null);
    }
    return context;
  }

  private async readPageContext(): Promise<ClientContext | null | undefined> {
    // A component that shows the chat for one object gives its context in place of the host's.
    const override = this.pageContextOverrideState();
    if (override !== null) {
      return normalizeNhAssistantClientContext(override) ?? undefined;
    }

    const getter = this.config.getPageContext;
    if (!getter) {
      return undefined;
    }

    try {
      const value = await runInInjectionContext(this.injector, () => getter());
      if (value === null || value === undefined) {
        return null;
      }
      return normalizeNhAssistantClientContext(value) ?? undefined;
    } catch {
      // A failing host getter never blocks sending; the message goes without page context.
      return undefined;
    }
  }

  private async startInitialization(): Promise<void> {
    const decision = this.accessPolicy.canUse();
    if (!isObservable(decision)) {
      this.accessGrantedState.set(decision);
      await this.reloadStatus();
      return;
    }

    await new Promise<void>(resolve => {
      this.accessSubscription = (decision as Observable<boolean>).subscribe({
        next: granted => {
          this.accessGrantedState.set(granted);
          void this.reloadStatus().finally(() => resolve());
        },
        error: () => {
          this.accessGrantedState.set(false);
          resolve();
        },
        complete: () => resolve()
      });
    });
  }

  /** Connects live updates and notifications once per account and server configuration. */
  private startCollaboration(status: AssistantStatus): void {
    const collaboration = status.collaboration ?? null;
    const authenticationRefresh = collaboration?.hubAuthenticationRefresh === true;
    const key = `${this.accountRevision}|${collaboration?.hubPath ?? ''}|${collaboration?.push === true}|${authenticationRefresh}`;
    if (key === this.collaborationKey) {
      return;
    }
    const accountChanged = this.collaborationKey?.split('|')[0] !== String(this.accountRevision);
    this.collaborationKey = key;
    void this.live.connect(collaboration?.hubPath ?? null, accountChanged, { authenticationRefresh });
    this.pushActivated = true;
    void this.push.activate(collaboration?.push === true);
  }

  /**
   * Remembers the agents of a chat about `subject` that the status does not list, so a chat about it with
   * an agent offered only for such chats opens and offers uploads. A refusal remembers nothing: the
   * person may no longer use a chat about the subject.
   */
  private async rememberSubjectAgents(subject: ConversationSubjectRef): Promise<void> {
    try {
      this.rememberAgents(await firstValueFrom(this.api.agents(subject)));
    } catch {
      // The conversation's own read reports what the server refused.
    }
  }

  private rememberAgents(agents: readonly AgentSummary[]): void {
    this.knownSubjectAgentsState.update(known => {
      const next = new Map(known);
      for (const agent of agents) {
        next.set(agent.id, agent);
      }
      return next;
    });
  }

  /** Forgets everything about the previous account: turns, conversations, live updates and push. */
  private resetAccount(): void {
    this.accountRevision++;
    this.collaborationKey = null;
    this.stopAllTurns();
    this.sessionsState.set(new Map());
    this.activeIdState.set(null);
    this.conversationsState.set([]);
    this.conversationsTotalState.set(0);
    this.conversationLoadingState.set(false);
    this.conversationsLoadingState.set(false);
    this.pageContextState.set(null);
    this.pageContextExcludedState.set(false);
    this.restoredDraftState.set(null);
    this.draftErrorState.set(null);
    this.sendingState.set(null);
    this.queuedState.set([]);
    this.pausedQueuesState.set(new Set());
    this.queueDispatchState.set(null);
    this.steeringState.set(null);
    this.submittingState.set(false);
    this.feedbackApprovalsState.set(new Set());
    this.unsentState.set(new Map());
    this.adjustmentCounts.clear();
    this.offeredAdjustments.clear();
    this.adjustmentOfferState.set(null);
    this.subjectRevision++;
    this.newChatSubjectState.set(null);
    this.subjectAgentsState.set([]);
    this.knownSubjectAgentsState.set(new Map());
    this.dropAttachments();
    this.attachmentConversation = null;
    this.clearAgentWorkTimers();
    void this.live.stop();
    // The page's first person leaves no earlier person's notifications to forget: their activation renews
    // or cancels this browser's subscription, and the notification settings a page loaded for them meanwhile
    // stay, so the page asks for them once (FB87-13).
    if (this.pushActivated) {
      void this.push.deactivate().catch(() => undefined);
    }
    this.pushActivated = false;
  }

  private async createConversation(): Promise<Conversation | null> {
    const agentId = this.selectedAgentIdState();
    if (!agentId) {
      return null;
    }

    const revision = this.accountRevision;
    // A chat about the host's subject names it; the server checks the person's role on it (FB25).
    const subject = this.newChatSubjectState();
    try {
      const conversation = await firstValueFrom(this.api.createConversation(subject
        ? { agentId, subjectType: subject.subjectType, subjectId: subject.subjectId }
        : { agentId }));
      if (revision !== this.accountRevision) {
        return null;
      }
      if (subject && this.newChatSubjectState() === subject) {
        // The subject was for this chat: the chat keeps it and its agents stay known, and the next new
        // chat is about nothing in particular until the host sets a subject again.
        this.rememberAgents(this.subjectAgentsState());
        this.subjectRevision++;
        this.newChatSubjectState.set(null);
        this.subjectAgentsState.set([]);
      }
      this.upsertSession(conversation);
      // What the person still types in the new chat, for example while a file uploads, belongs to it now.
      this.moveUnsentMessage(newConversationKey, conversation.id);
      this.setActive(conversation.id);
      this.conversationsState.update(items => [toSummary(conversation), ...items.filter(item => item.id !== conversation.id)]);
      this.conversationsTotalState.update(total => total + 1);
      return conversation;
    } catch (error) {
      if (revision === this.accountRevision) {
        this.setError(null, error);
      }
      return null;
    }
  }

  private runStream<TEvent extends NhAssistantMessageEvent>(
    conversationId: string,
    stream: Observable<TEvent>,
    handlers: { next: (event: TEvent) => void; complete: () => void }
  ): void {
    this.streams.get(conversationId)?.unsubscribe();
    this.clientToolRequests.delete(conversationId);
    this.patchSession(conversationId, session => ({ ...session, streaming: true, writingMessageId: null }));

    const finish = () => {
      clearTimeout(this.cancelTimers.get(conversationId));
      this.cancelTimers.delete(conversationId);
      this.streams.delete(conversationId);
      this.patchSession(conversationId, session => ({ ...session, streaming: false, writingMessageId: null }));
      handlers.complete();
      // The turn waits for this browser now: the handler runs and its result resumes the turn.
      const request = this.clientToolRequests.get(conversationId);
      this.clientToolRequests.delete(conversationId);
      if (request) {
        void this.runClientTool(conversationId, request);
      }
    };

    const subscription = stream.subscribe({
      next: event => {
        if (event.type === 'client-tool.requested' && event.data.arguments) {
          // Only the person's own stream carries the arguments; live updates never run a handler.
          this.clientToolRequests.set(conversationId, event.data);
        }
        handlers.next(event);
      },
      error: () => {
        this.patchSession(conversationId, session => ({ ...session, error: clientError(NhAssistantClientErrorCodes.network) }));
        finish();
      },
      complete: finish
    });
    if (!subscription.closed) {
      this.streams.set(conversationId, subscription);
    }
  }

  /** The client tools this browser can run, as the body of a request that carries a turn names them. */
  private clientToolIds(): { clientTools?: string[] } {
    const ids = this.clientTools?.ids() ?? [];
    return ids.length > 0 ? { clientTools: ids } : {};
  }

  /**
   * Runs the handler of the client tool call that the person's own turn handed to this browser, once its
   * stream ended, and reports the result. Nothing runs when the conversation no longer waits for that
   * call or when it is another person's; a browser without the handler reports `unavailable`.
   */
  private async runClientTool(conversationId: string, request: ClientToolRequest): Promise<void> {
    const conversation = this.sessionsState().get(conversationId)?.conversation;
    if (!this.waitsForClientTool(conversation, request)) {
      return;
    }

    const revision = this.accountRevision;
    const result: NhAssistantClientToolResult = this.clientTools
      ? await this.clientTools.run({
        invocationId: request.invocationId,
        toolId: request.toolId,
        conversationId,
        arguments: request.arguments ?? {},
        expiresAt: request.expiresAt
      })
      : { status: 'unavailable', outcome: 'no-handler' };
    // The person may have stopped the turn, or signed out, while the handler ran.
    if (revision !== this.accountRevision || this.destroyed
      || !this.waitsForClientTool(this.sessionsState().get(conversationId)?.conversation, request)) {
      return;
    }

    this.reportClientTool(conversationId, request.invocationId, result);
  }

  private waitsForClientTool(conversation: Conversation | null | undefined, request: ClientToolRequest): boolean {
    return !!conversation
      && conversation.status === 'waiting-for-approval'
      && conversation.pendingClientTool?.invocationId === request.invocationId
      && (!conversation.currentActorId || conversation.currentActorId === request.actorId);
  }

  /**
   * Reports what the handler of a client tool did and streams the resumed turn, as an answer does. A
   * refused report, such as one whose wait ended, shows its error and reads the conversation again.
   */
  private reportClientTool(conversationId: string, invocationId: string, result: NhAssistantClientToolResult): void {
    const session = this.sessionsState().get(conversationId);
    if (!session || session.deciding || session.streaming) {
      return;
    }

    this.patchSession(conversationId, current => ({ ...current, deciding: true, error: null, notice: null }));
    let accepted = false;
    let failed = false;
    this.runStream(conversationId, this.api.reportClientTool(conversationId, invocationId, { ...result, ...this.clientToolIds() }), {
      next: event => {
        if (!accepted && event.type !== 'error') {
          accepted = true;
          this.patchSession(conversationId, current => ({
            ...current,
            conversation: applyNhAssistantClientToolReport(current.conversation, invocationId)
          }));
        }
        if (event.type === 'error') {
          failed = true;
          if (!accepted) {
            this.patchSession(conversationId, current => ({ ...current, error: event.data }));
            return;
          }
        }

        this.applyEvent(conversationId, event);
      },
      complete: () => {
        this.patchSession(conversationId, current => ({ ...current, deciding: false }));
        // An expired call released the conversation; reading it again shows that.
        this.afterTurn(conversationId, failed);
      }
    });
  }

  private stopAllTurns(): void {
    for (const subscription of this.streams.values()) {
      subscription.unsubscribe();
    }
    this.streams.clear();
    for (const resolve of this.pendingSendResolves.values()) {
      resolve(false);
    }
    this.pendingSendResolves.clear();
    for (const timer of this.cancelTimers.values()) {
      clearTimeout(timer);
    }
    this.cancelTimers.clear();
  }

  private applyEvent(conversationId: string, event: NhAssistantSseEvent, clientMessageId?: string): void {
    if (event.type === 'page-screenshot.requested') {
      if (this.config.screenshots === true && conversationId === this.activeConversation()?.id
        && typeof event.data.reason === 'string' && event.data.reason.trim().length > 0 && event.data.reason.length <= 500) {
        this.pageScreenshotRequestsSubject.next({ conversationId, reason: event.data.reason });
      }
      return;
    }
    this.patchSession(conversationId, session => {
      const conversation = applyNhAssistantEvent(session.conversation, event, clientMessageId);
      let { error, notice, lastUsage } = session;
      if (event.type === 'error') {
        error = event.data;
      }
      if (event.type === 'turn.completed') {
        lastUsage = event.data.usage;
        if (event.data.status === 'failed') {
          error = clientError(event.data.errorCode ?? NhAssistantClientErrorCodes.server);
        } else if (event.data.status === 'completed') {
          notice = completionNotice(conversation, event.data.errorCode);
        }
      }
      return { ...session, conversation, error, notice, lastUsage, writingMessageId: writingAnswerAfter(session.writingMessageId, event) };
    });
  }

  private afterTurn(conversationId: string, reload: boolean): void {
    const session = this.sessionsState().get(conversationId);
    if (session) {
      const status = session.conversation.status;
      this.patchSummary(conversationId, summary => ({
        ...summary,
        status,
        updatedAt: new Date().toISOString(),
        activeActorId: status === 'waiting-for-approval' ? summary.activeActorId ?? session.conversation.currentActorId ?? null : null
      }));
    }

    if (reload) {
      void this.reloadSession(conversationId);
    }
    // The list carries the exact title, latest message and read position of the finished turn.
    void this.refreshConversations();
  }

  private async reloadSession(conversationId: string): Promise<void> {
    const revision = this.accountRevision;
    try {
      const conversation = await firstValueFrom(this.api.getConversation(conversationId));
      const session = this.sessionsState().get(conversationId);
      if (revision === this.accountRevision && session && !session.streaming) {
        this.upsertSession(conversation);
      }
    } catch (error) {
      if (error instanceof NhAssistantApiError && (error.status === 403 || error.status === 404)) {
        this.forget(conversationId);
      }
      // Otherwise keep the local state; the error of the turn is already shown.
    }
  }

  private markActiveReadWhenSeen(): void {
    const conversationId = this.activeIdState();
    if (!conversationId || !this.threadInView() || !this.pageVisibleState() || this.markingRead.has(conversationId)) {
      return;
    }
    const session = this.sessionsState().get(conversationId);
    const summary = this.conversationsState().find(item => item.id === conversationId);
    if (!session || session.streaming || !summary || !nhAssistantIsUnread(summary)) {
      return;
    }

    this.markingRead.add(conversationId);
    const revision = this.accountRevision;
    let request: Observable<void>;
    try {
      request = this.api.markRead(conversationId);
    } catch {
      this.markingRead.delete(conversationId);
      return;
    }
    firstValueFrom(request, { defaultValue: undefined })
      .then(() => {
        if (revision === this.accountRevision) {
          this.patchSummary(conversationId, item => ({ ...item, lastReadSequence: item.lastMessageSequence ?? item.lastReadSequence }));
        }
      })
      .catch(() => undefined)
      .finally(() => this.markingRead.delete(conversationId));
  }

  private onLiveChanged(change: LiveConversationChanged): void {
    const known = this.conversationsState().some(item => item.id === change.conversationId);
    if (!known) {
      this.scheduleRefresh();
    } else {
      this.patchSummary(change.conversationId, summary => ({
        ...summary,
        status: change.status,
        title: change.title,
        updatedAt: change.updatedAt,
        activeActorId: change.activeActorId,
        lastMessageSequence: Math.max(summary.lastMessageSequence ?? 0, change.lastMessageSequence),
        participantCount: change.participantCount
      }));
    }

    const session = this.sessionsState().get(change.conversationId);
    if (!session || session.streaming) {
      return;
    }
    const wasRunning = session.conversation.status === 'running';
    this.patchSession(change.conversationId, current => ({
      ...current,
      conversation: applyNhAssistantConversationChange(current.conversation, change),
      writingMessageId: change.status === 'running' ? current.writingMessageId : null
    }));
    if (wasRunning && change.status !== 'running') {
      // Another session ended its turn; the snapshot holds the exact answer and approvals.
      void this.reloadSession(change.conversationId);
    } else if (session.conversation.participantCount !== change.participantCount) {
      void this.reloadSession(change.conversationId);
    }
  }

  private onLiveRead(read: LiveConversationRead): void {
    this.patchSummary(read.conversationId, summary => ({
      ...summary,
      lastReadSequence: Math.max(summary.lastReadSequence ?? 0, read.lastReadSequence)
    }));
  }

  private onLiveRemoved(removed: LiveConversationRemoved): void {
    const wasActive = this.activeIdState() === removed.conversationId;
    this.forget(removed.conversationId);
    if (wasActive) {
      this.draftErrorState.set(clientError(NhAssistantClientErrorCodes.conversationRemoved));
    }
  }

  /**
   * Applies a live turn event or message to a conversation this tab shows. While the tab streams a
   * turn of the conversation, its stream brings the turn's events and its own message, so it applies
   * only messages that others stored meanwhile: the application's and other people's.
   */
  private onLiveEvent(event: LiveConversationEvent): void {
    const session = this.sessionsState().get(event.conversationId);
    if (event.type === 'turn.started') {
      this.patchSummary(event.conversationId, summary => ({ ...summary, status: 'running', activeActorId: event.actorId }));
    }
    if (!session) {
      return;
    }
    if (session.streaming && !isMessageOfOthers(session.conversation, event)) {
      return;
    }
    this.patchSession(event.conversationId, current => ({
      ...current,
      conversation: applyNhAssistantLiveEvent(current.conversation, event),
      // A turn this tab follows live names its answer; while the tab streams, its stream does.
      writingMessageId: current.streaming ? current.writingMessageId : writingAnswerAfter(current.writingMessageId, event)
    }));
  }

  /**
   * A run or proposal of an agent thread changed, for example a colleague decided a proposal in the
   * inbox: reload the thread when this tab has it open, so its approval cards show the decision.
   * A burst of updates reloads once. Feedback does not change the thread.
   */
  private onLiveAgentWork(change: LiveAgentWorkChanged): void {
    const conversationId = change.conversationId;
    const session = this.sessionsState().get(conversationId);
    if (change.reason === 'feedback' || !session || session.streaming) {
      return;
    }

    clearTimeout(this.agentWorkTimers.get(conversationId));
    this.agentWorkTimers.set(conversationId, setTimeout(() => {
      this.agentWorkTimers.delete(conversationId);
      const current = this.sessionsState().get(conversationId);
      // A decision of this tab reloads the thread itself when it ends.
      if (current && !current.streaming && !current.deciding) {
        void this.reloadSession(conversationId);
      }
    }, refreshDelayMs));
  }

  private clearAgentWorkTimers(): void {
    for (const timer of this.agentWorkTimers.values()) {
      clearTimeout(timer);
    }
    this.agentWorkTimers.clear();
  }

  /** After a reconnect: updates sent while disconnected are lost, so reload what is shown. */
  private resync(): void {
    if (!this.enabled()) {
      return;
    }
    void this.refreshConversations();
    for (const [conversationId, session] of this.sessionsState()) {
      if (!session.streaming) {
        void this.reloadSession(conversationId);
      }
    }
  }

  private scheduleRefresh(): void {
    clearTimeout(this.refreshTimer);
    this.refreshTimer = setTimeout(() => void this.refreshConversations(), refreshDelayMs);
  }

  /** Stores a snapshot, keeping at most `maxSessions` idle conversations in memory. */
  private upsertSession(conversation: Conversation): void {
    this.sessionsState.update(sessions => {
      const next = new Map(sessions);
      const existing = next.get(conversation.id);
      next.set(conversation.id, existing
        ? { ...existing, conversation, writingMessageId: conversation.status === 'running' ? existing.writingMessageId : null }
        : { conversation, streaming: false, deciding: false, error: null, notice: null, lastUsage: null, writingMessageId: null });
      if (next.size > maxSessions) {
        const activeId = this.activeIdState();
        for (const [id, session] of next) {
          if (next.size <= maxSessions) {
            break;
          }
          if (id !== activeId && id !== conversation.id && !session.streaming
            && !this.queuedState().some(item => item.conversationId === id)) {
            next.delete(id);
          }
        }
      }
      return next;
    });
    this.patchSummary(conversation.id, summary => ({
      ...summary,
      title: conversation.title,
      status: conversation.status,
      updatedAt: conversation.updatedAt,
      ...(conversation.lastMessageSequence === undefined ? {} : { lastMessageSequence: conversation.lastMessageSequence }),
      ...(conversation.lastReadSequence === undefined ? {} : { lastReadSequence: conversation.lastReadSequence }),
      ...(conversation.activeActorId === undefined ? {} : { activeActorId: conversation.activeActorId }),
      ...(conversation.members === undefined ? {} : { participantCount: Math.max(0, conversation.members.length - 1) })
    }));
  }

  private patchSession(conversationId: string, update: (session: NhAssistantSession) => NhAssistantSession): void {
    const session = this.sessionsState().get(conversationId);
    if (!session) {
      return;
    }
    this.sessionsState.update(sessions => new Map(sessions).set(conversationId, update(session)));
  }

  private patchSummary(
    conversationId: string,
    update: Partial<ConversationSummary> | ((summary: ConversationSummary) => ConversationSummary)
  ): void {
    this.conversationsState.update(items => items.map(item => {
      if (item.id !== conversationId) {
        return item;
      }
      return typeof update === 'function' ? update(item) : { ...item, ...update };
    }));
  }

  /**
   * Keeps local knowledge when the list is reloaded: the status of turns this tab streams, and a
   * read position the server already confirmed, which a list response sent earlier may not show.
   */
  private withLocalState(summary: ConversationSummary): ConversationSummary {
    const session = this.sessionsState().get(summary.id);
    const known = this.conversationsState().find(item => item.id === summary.id)?.lastReadSequence;
    const lastReadSequence = known !== undefined && summary.lastReadSequence !== undefined
      ? Math.max(known, summary.lastReadSequence)
      : summary.lastReadSequence;
    return {
      ...summary,
      lastReadSequence,
      status: session?.streaming ? session.conversation.status : summary.status
    };
  }

  /** Removes a deleted, left or inaccessible conversation everywhere. */
  private forget(conversationId: string): void {
    this.dropAttachments(conversationId);
    this.setUnsentMessage(conversationId, null);
    this.queuedState.update(items => items.filter(item => item.conversationId !== conversationId));
    this.pausedQueuesState.update(paused => new Set([...paused].filter(id => id !== conversationId)));
    this.streams.get(conversationId)?.unsubscribe();
    this.streams.delete(conversationId);
    this.sessionsState.update(sessions => {
      const next = new Map(sessions);
      next.delete(conversationId);
      return next;
    });
    const before = this.conversationsState().length;
    this.conversationsState.update(items => items.filter(item => item.id !== conversationId));
    if (this.conversationsState().length < before) {
      this.conversationsTotalState.update(total => Math.max(0, total - 1));
    }
    if (this.activeIdState() === conversationId) {
      this.activeIdState.set(null);
      this.uiState.update({ conversationId: null });
    }
  }

  private removeMessage(conversationId: string, messageId: string, status: Conversation['status']): void {
    this.patchSession(conversationId, session => ({
      ...session,
      conversation: {
        ...session.conversation,
        status,
        messages: session.conversation.messages.filter(message => message.id !== messageId)
      }
    }));
    this.patchSummary(conversationId, { status });
  }

  /**
   * Checks the chosen agent against the agents of the chat once they may have changed: those of the next
   * new chat's subject, otherwise those of the status (FB74). The status alone would replace an agent
   * offered only for chats about a subject (`RequireChatSubject()`), which it never lists, right before
   * the message for that agent goes out. So the agent of the open chat stays while the store knows it.
   * While the agents of a subject load, or when the subject has none, nothing here says which agent the
   * chat is with: `setChatSubject` chooses once they are there, and the server refuses an agent that does
   * not work on the subject with its own error.
   */
  private selectAgentOfChat(): void {
    if (this.loadingSubjectRevision === this.subjectRevision) {
      return;
    }

    const selected = this.selectedAgentIdState();
    if (selected !== null && this.activeConversation()?.agentId === selected && this.agents().some(agent => agent.id === selected)) {
      return;
    }

    const agents = this.chatAgents();
    if (this.newChatSubjectState() === null || agents.length > 0) {
      this.selectInitialAgent(agents);
    }
  }

  private selectInitialAgent(agents: AgentSummary[]): void {
    const current = this.selectedAgentIdState();
    if (current && agents.some(agent => agent.id === current)) {
      return;
    }

    const preferred = agents.find(agent => agent.id === this.config.defaultAgentId) ?? agents[0] ?? null;
    this.selectedAgentIdState.set(preferred?.id ?? null);
    this.uiState.update({ agentId: preferred?.id ?? null });
  }

  /** Shows an error on a conversation, or on the new-conversation view for `null`. */
  private setError(conversationId: string | null, error: unknown): void {
    const value = error instanceof NhAssistantApiError
      ? { code: error.code, messageKey: error.messageKey }
      : clientError(NhAssistantClientErrorCodes.server);
    if (conversationId === null || !this.sessionsState().has(conversationId)) {
      this.draftErrorState.set(value);
      return;
    }
    this.patchSession(conversationId, session => ({ ...session, error: value }));
  }
}

function clientError(code: string): NhAssistantError {
  return { code, messageKey: nhAssistantErrorMessageKey(code) };
}

/** True for unsent text the person wrote or got back after a refusal, which only a replacing draft replaces. */
function isOwnText(message: NhAssistantUnsentMessage | null): boolean {
  return message !== null && !message.prepared && message.text.trim().length > 0;
}

/**
 * Cuts a draft to the longest message the server takes, without splitting a character that takes two
 * UTF-16 code units, so the composer can send it as it is.
 */
function capDraft(text: string, maxChars: number | undefined): string {
  if (maxChars === undefined || text.length <= maxChars) {
    return text;
  }

  let end = Math.max(0, maxChars);
  const last = end > 0 ? text.charCodeAt(end - 1) : 0;
  if (last >= 0xd800 && last <= 0xdbff) {
    end--;
  }
  return text.slice(0, end).trimEnd();
}

/**
 * The notice of a message that waits for the next run of the agent working in the thread, with its
 * files when it carries any; the run adds the message to the thread when it takes it.
 */
function messageQueuedNotice(fileCount: number): NhAssistantNotice {
  return {
    code: NH_ASSISTANT_MESSAGE_QUEUED_NOTICE_CODE,
    messageKey: fileCount > 0 ? 'nh-assistant.notices.message-queued-with-files' : 'nh-assistant.notices.message-queued'
  };
}

/**
 * The answer a turn writes after `event`: `turn.started` names it, `turn.completed` and `error` end
 * the turn, and every other event leaves it as it is.
 */
function writingAnswerAfter(current: string | null, event: { type: string; data: unknown }): string | null {
  switch (event.type) {
    case 'turn.started':
      return (event.data as { assistantMessageId?: string } | null)?.assistantMessageId ?? null;
    case 'turn.completed':
    case 'error':
      return null;
    default:
      return current;
  }
}

/**
 * A completed turn with a server code, or without any answer text, explains itself with a notice.
 * Another person's message that arrived while the turn ran does not end this tab's turn.
 */
function completionNotice(conversation: Conversation, errorCode: string | null): NhAssistantNotice | null {
  if (errorCode) {
    return clientError(errorCode);
  }
  const ownTurn = { ...conversation, messages: conversation.messages.filter(message => !isOtherPersonsMessage(conversation, message)) };
  if (!nhAssistantLatestTurnHasText(ownTurn)) {
    return { code: NH_ASSISTANT_NO_ANSWER_NOTICE_CODE, messageKey: 'nh-assistant.notices.no-answer' };
  }

  return null;
}

/**
 * True for a live `message.created` of a message that this tab did not write: the application's, or
 * a user message of another writer. A user message is this tab's own when the current user wrote it,
 * and when the tab does not know the current user, so a turn's own message never shows twice.
 */
function isMessageOfOthers(conversation: Conversation, event: LiveConversationEvent): boolean {
  if (event.type !== 'message.created') {
    return false;
  }
  const message = event.data as Message | null;
  if (!message?.id) {
    return false;
  }
  if (message.role === 'application') {
    return true;
  }

  return message.role === 'user' && isOtherPersonsMessage(conversation, message, event.actorId);
}

/** True for a user message that a known writer other than the current user wrote. */
function isOtherPersonsMessage(conversation: Conversation, message: Message, fallbackAuthor?: string): boolean {
  const author = message.authorActorId ?? fallbackAuthor;
  const currentActorId = conversation.currentActorId;
  return message.role === 'user' && !!author && !!currentActorId && author !== currentActorId;
}

/** The approvals of a conversation that still wait for a decision, each once. */
/** Every approval of the conversation once, by approval id; later parts win. */
function approvalParts(conversation: Conversation): ApprovalPart[] {
  const approvals = new Map<string, ApprovalPart>();
  for (const message of conversation.messages) {
    for (const part of message.parts) {
      if (part.type === 'approval') {
        approvals.set(part.approvalId, part);
      }
    }
  }
  return [...approvals.values()];
}

/** The uncertain hand-offs of a chat that the current user may resolve (`canResolve`). */
function resolvableApprovalParts(conversation: Conversation): ApprovalPart[] {
  return conversation.messages
    .flatMap(message => message.parts)
    .filter((part): part is ApprovalPart => part.type === 'approval' && part.canResolve === true && part.status === 'execution-unknown');
}

function pendingApprovalParts(conversation: Conversation): ApprovalPart[] {
  const approvals = new Map<string, ApprovalPart>();
  for (const message of conversation.messages) {
    for (const part of message.parts) {
      if (part.type === 'approval' && part.status === 'pending') {
        approvals.set(part.approvalId, part);
      }
    }
  }
  if (conversation.pendingApproval?.status === 'pending') {
    approvals.set(conversation.pendingApproval.approvalId, conversation.pendingApproval);
  }
  return [...approvals.values()];
}

/**
 * Who decides an open proposal of an agent thread the caller may not decide, by the server's reason:
 * the person who consulted the agent, another approver for four-eyes, otherwise an approver.
 */
function waitingForOf(reasonCode: string | null | undefined): NhAssistantApprovalWaitingFor {
  switch (reasonCode) {
    case askerDecidesCode:
      return 'asker';
    case fourEyesRequiredCode:
      return 'other-approver';
    default:
      return 'approver';
  }
}

/**
 * Shows the decision of an agent's proposal until the reloaded snapshot arrives: the approval's new
 * status, no open decision for it and, for the approval the conversation waited for, no pending one.
 */
function applyProposalDecision(conversation: Conversation, approvalId: string, status: ApprovalStatus): Conversation {
  const messages = conversation.messages.map(message => ({
    ...message,
    parts: message.parts.map(part => part.type === 'approval' && part.approvalId === approvalId ? { ...part, status } : part)
  }));
  const thread = conversation.thread
    ? { ...conversation.thread, decisions: conversation.thread.decisions.filter(item => item.approvalId !== approvalId) }
    : conversation.thread;
  const pendingApproval = conversation.pendingApproval?.approvalId === approvalId ? null : conversation.pendingApproval;
  return { ...conversation, messages, thread, pendingApproval };
}

function toSummary(conversation: Conversation): ConversationSummary {
  return {
    id: conversation.id,
    agentId: conversation.agentId,
    title: conversation.title,
    status: conversation.status,
    createdAt: conversation.createdAt,
    updatedAt: conversation.updatedAt,
    role: conversation.role,
    participantCount: conversation.members ? Math.max(0, conversation.members.length - 1) : conversation.participantCount,
    lastMessageSequence: conversation.lastMessageSequence,
    lastReadSequence: conversation.lastReadSequence,
    activeActorId: conversation.activeActorId,
    ...(conversation.subject ? { subject: conversation.subject } : {})
  };
}

function createClientMessageId(): string {
  const cryptoApi = globalThis.crypto;
  if (cryptoApi?.randomUUID) {
    return cryptoApi.randomUUID();
  }

  const bytes = new Uint8Array(16);
  if (cryptoApi?.getRandomValues) {
    cryptoApi.getRandomValues(bytes);
  } else {
    for (let index = 0; index < bytes.length; index++) {
      bytes[index] = Math.floor(Math.random() * 256);
    }
  }
  bytes[6] = (bytes[6] & 0x0f) | 0x40;
  bytes[8] = (bytes[8] & 0x3f) | 0x80;
  const hex = Array.from(bytes, byte => byte.toString(16).padStart(2, '0')).join('');
  return `${hex.slice(0, 8)}-${hex.slice(8, 12)}-${hex.slice(12, 16)}-${hex.slice(16, 20)}-${hex.slice(20)}`;
}
