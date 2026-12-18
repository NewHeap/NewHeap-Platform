import { Injectable, InjectionToken, inject, signal } from '@angular/core';
import {
  AgentConsultationList,
  AgentUploads,
  Alert,
  AnswerQuestionRequest,
  ApplicationMessageDetails,
  ApprovalPart,
  ClientContext,
  Conversation,
  ConversationMember,
  ConversationSubject,
  ConversationSummary,
  CreateConversationRequest,
  DecideApprovalRequest,
  FileReference,
  LiveAgentWorkChanged,
  LiveConversationChanged,
  LiveConversationEvent,
  LiveConversationRead,
  LiveConversationRemoved,
  Message,
  MessageFeedback,
  MessageFeedbackCategory,
  MessagePart,
  NH_ASSISTANT_CONFIG,
  NH_ASSISTANT_MAX_MESSAGE_FEEDBACK_TEXT,
  NH_ASSISTANT_MESSAGE_FEEDBACK_CATEGORIES,
  NhAssistantSseEvent,
  NhAssistantUploadRequest,
  NotificationAlertKind,
  QuestionPart,
  ResolveApprovalRequest,
  SendMessageRequest,
  TurnUsage,
  applyNhAssistantApprovalDecision,
  applyNhAssistantEvent,
  applyNhAssistantQuestionAnswer,
  normalizeNhAssistantClientContext
} from '@newheap/platform-ai-chat';
import { Observable, Subject } from 'rxjs';
import { NhAssistantMockAdmin } from './nh-assistant-mock-admin';
import { NhAssistantMockAlerts } from './nh-assistant-mock-alerts';
import { NhAssistantMockResult, mockFailure } from './nh-assistant-mock-admin-shared';
import { NhAssistantMockAgentPackages } from './nh-assistant-mock-agent-packages';
import { NhAssistantMockFiles } from './nh-assistant-mock-files';
import { NhAssistantMockAgentRuns } from './nh-assistant-mock-agent-runs';
import { NhAssistantMockBoards } from './nh-assistant-mock-boards';
import { NhAssistantMockAgentMetadata } from './nh-assistant-mock-agent-metadata';
import { NhAssistantMockProposals } from './nh-assistant-mock-proposals';
import { NhAssistantMockSubjects, divisionSubjectId } from './nh-assistant-mock-subjects';
import { mockSystemSubjectType } from './nh-assistant-mock-works-on';
import { NhAssistantMockAuthorizationWindow } from './nh-assistant-mock-authorization';
import {
  NhAssistantMockAlert,
  NhAssistantMockApprovalStep,
  NhAssistantMockInstructionAsset,
  NhAssistantMockPerson,
  NhAssistantMockQuestionStep,
  NhAssistantMockRemoteTool,
  NhAssistantMockRequest,
  NhAssistantMockScenario,
  NhAssistantMockStep,
  NhAssistantMockTurn
} from './nh-assistant-mock.models';

export const NH_ASSISTANT_MOCK_SCENARIO = new InjectionToken<NhAssistantMockScenario>('NH_ASSISTANT_MOCK_SCENARIO');

/** Path the mock reports as hub; the mock live service answers it in memory. */
export const NH_ASSISTANT_MOCK_HUB_PATH = '/hub/assistant-mock';

/**
 * One live update of the mock, as the assistant hub would send it. Agent work for the whole
 * application (`wholeApplication`) reaches the caller only while a screen watches it, as on the hub.
 */
export type NhAssistantMockLiveMessage =
  | { kind: 'changed'; data: LiveConversationChanged }
  | { kind: 'read'; data: LiveConversationRead }
  | { kind: 'removed'; data: LiveConversationRemoved }
  | { kind: 'event'; data: LiveConversationEvent }
  | { kind: 'agent-work'; data: LiveAgentWorkChanged; wholeApplication: boolean };

const defaultLimits = { maxMessageChars: 4_000, maxToolCallsPerTurn: 8 };
const defaultUser: NhAssistantMockPerson = { actorId: 'mock-user', displayName: 'You' };

interface PendingApproval {
  approval: ApprovalPart;
  invocationId: string;
  assistantMessageId: string;
  step: NhAssistantMockApprovalStep['approval'];
}

interface PendingQuestion {
  question: QuestionPart;
  step: NhAssistantMockQuestionStep['question'];
}

/** The tool of `ask_question`, as the server records its call. */
const askQuestionToolId = 'assistant.ask-question';

/** When the scenario's consultations started, when they name no time. */
const consultationStart = new Date().toISOString();

interface ActiveRun {
  cancelled: boolean;
  aborted: boolean;
}

class RunStopped extends Error {}

type Emit = (event: NhAssistantSseEvent) => Promise<void>;

/**
 * In-memory implementation of the assistant HTTP API and its event streams. It keeps
 * conversations, plays scripted turns as contract events through a real
 * `text/event-stream` response and handles approvals, cancellation and the feature flag.
 */
@Injectable()
export class NhAssistantMockBackend {
  private readonly scenario = inject(NH_ASSISTANT_MOCK_SCENARIO);
  private readonly config = inject(NH_ASSISTANT_CONFIG);
  private readonly conversations = new Map<string, Conversation>();
  private readonly pendingApprovals = new Map<string, PendingApproval>();
  private readonly pendingQuestions = new Map<string, PendingQuestion>();
  private readonly runs = new Map<string, ActiveRun>();
  /** Page context of the latest message per conversation, as the server stores it. */
  private readonly pageContexts = new Map<string, ClientContext | null>();
  private readonly enabledState = signal(this.scenario.enabled ?? true);
  private messageFeedbackState = false;
  private readonly admin = new NhAssistantMockAdmin(this.scenario, () => new Date().toISOString());
  private readonly currentUser = this.scenario.collaboration?.currentUser ?? defaultUser;
  private readonly proposals = new NhAssistantMockProposals(
    this.scenario.proposals,
    () => this.currentUser.actorId,
    () => new Date().toISOString(),
    agentId => this.decidesForApplication(agentId),
    proposal => this.publishAgentWork({
      conversationId: proposal.conversationId,
      reason: 'proposal',
      approvalId: proposal.approvalId,
      runId: proposal.runId,
      subjectType: proposal.subjectType,
      subjectId: proposal.subjectId
    }, proposal.agentId),
    (divisionId: string): boolean => this.subjects.describe(mockSystemSubjectType, divisionSubjectId({ id: divisionId, name: '' }), null, this.admin.administers) != null);
  private readonly subjects = new NhAssistantMockSubjects(
    this.scenario.subjectTypes,
    this.scenario.divisions,
    (type, id) => this.proposals.openOfSubject(type, id));
  private readonly agentRuns = new NhAssistantMockAgentRuns(
    this.scenario,
    this.subjects,
    {
      agents: () => this.admin.allAgents(),
      administers: () => this.admin.administers,
      threadProposals: conversationId => this.proposals.ofThread(conversationId),
      threadConsultations: conversationId => this.consultationsOf(conversationId),
      runProposals: runId => this.proposals.ofRun(runId),
      workChanged: (change, agentId) => this.publishAgentWork(change, agentId)
    },
    () => new Date().toISOString());
  private readonly boards = new NhAssistantMockBoards(
    this.scenario,
    this.subjects,
    this.agentRuns,
    {
      agents: () => this.admin.allAgents(),
      administers: () => this.admin.administers
    },
    () => new Date().toISOString());
  private readonly agentMetadata = new NhAssistantMockAgentMetadata(
    this.scenario,
    {
      agent: agentId => this.admin.findAgent(agentId),
      administers: () => this.admin.administers,
      nextVersion: agentId => this.admin.nextAgentVersion(agentId)
    },
    () => new Date().toISOString());
  /** Agent packages: their endpoints, and the locks and links of every other administration request. */
  private readonly agentPackages = new NhAssistantMockAgentPackages({
    call: (method, path, body) => this.adminCall(method, path, body),
    agentRights: () => this.admin.agentRights,
    codeDefinition: agentId => this.admin.codeDefinition(agentId),
    ruleScripts: () => this.admin.packageRuleScripts,
    snapshot: () => {
      const restores = [this.admin.snapshot(), this.agentMetadata.snapshot(), this.boards.snapshot()];
      return () => {
        for (const restore of restores) {
          restore();
        }
      };
    },
    now: () => new Date().toISOString()
  });
  private readonly canAdministerState = signal(this.admin.administers);
  private readonly members = new Map<string, ConversationMember[]>();
  private readonly readPositions = new Map<string, number>();
  private readonly shareTokens = new Map<string, string>();
  private readonly activeActors = new Map<string, string>();
  private readonly liveSubject = new Subject<NhAssistantMockLiveMessage>();
  private readonly files = new NhAssistantMockFiles(this.scenario.refuseUpload, this.scenario.scanUpload);
  /** The person's alerts and their choices per kind (FB87). */
  private readonly alerts = new NhAssistantMockAlerts(this.scenario.alerts, () => new Date().toISOString());
  private pushEnabled = true;
  private sequence = 0;

  /** Requests received so far, oldest first. */
  readonly requests: NhAssistantMockRequest[] = [];
  readonly enabled = this.enabledState.asReadonly();
  readonly canAdminister = this.canAdministerState.asReadonly();
  /** Live updates for the mock live service, in the order the hub would send them. */
  readonly live$: Observable<NhAssistantMockLiveMessage> = this.liveSubject.asObservable();

  constructor() {
    for (const conversation of this.scenario.conversations ?? []) {
      const copy = withSequences(structuredClone(conversation));
      this.conversations.set(copy.id, copy);
      this.readPositions.set(copy.id, lastSequence(copy));
    }
    // The packages the host imported before, once its agents and run configurations are in place.
    this.agentPackages.importPresets(this.scenario.admin?.agentPackages ?? []);
  }

  /**
   * Plays a scripted turn as another person in the conversation, as if a colleague with an
   * invitation sent a message: the conversation becomes shared, and the message and the
   * answer arrive as live updates. Resolves when the turn ends.
   */
  async simulateParticipantTurn(conversationId: string, person: NhAssistantMockPerson, text: string): Promise<void> {
    const conversation = this.conversations.get(conversationId);
    if (!conversation || !acceptsMessage(conversation.status)) {
      return;
    }

    this.addMember(conversationId, person, 'participant');
    const userMessage: Message = {
      id: this.nextId(),
      role: 'user',
      createdAt: new Date().toISOString(),
      parts: [{ type: 'text', text }],
      authorActorId: person.actorId
    };
    this.activeActors.set(conversationId, person.actorId);
    this.update(conversationId, current => ({ ...current, status: 'running', messages: [...current.messages, userMessage] }));
    const stored = this.conversations.get(conversationId)!.messages.find(message => message.id === userMessage.id)!;
    this.emitLive({ kind: 'event', data: { conversationId, actorId: person.actorId, type: 'message.created', data: stored } });

    const timing = this.scenario.timing ?? {};
    const assistantMessageId = this.nextId();
    const emit: Emit = async event => {
      await delay(timing.eventDelayMs ?? 40);
      this.update(conversationId, current => applyNhAssistantEvent(current, event));
      if (event.type === 'turn.completed' && event.data.status !== 'waiting-for-approval') {
        this.activeActors.delete(conversationId);
        this.emitChanged(conversationId);
      }
      this.emitLive({ kind: 'event', data: { conversationId, actorId: person.actorId, type: event.type, data: event.data } });
    };
    await delay(timing.firstEventDelayMs ?? 200);
    await emit({ type: 'turn.started', data: { turnId: this.nextId(), userMessageId: userMessage.id, assistantMessageId } });
    const turn = this.findTurn(text, conversation.agentId, null);
    await this.playSteps(conversationId, assistantMessageId, turn?.steps ?? [], emit);
  }

  /**
   * Posts a message of the application into a conversation, as `INhAssistantConversationMessages`
   * does on the server: it gets the next position in the conversation and reaches the people of the
   * conversation as a live update. `trusted` marks an instruction for the assistant, as `Trusted`
   * does on the server. Returns the stored message, or `null` for an unknown or archived conversation.
   */
  postApplicationMessage(
    conversationId: string,
    text: string,
    details: Partial<ApplicationMessageDetails> = {}
  ): Message | null {
    const conversation = this.conversations.get(conversationId);
    if (!conversation || conversation.status === 'archived') {
      return null;
    }

    const message: Message = {
      id: this.nextId(),
      role: 'application',
      createdAt: new Date().toISOString(),
      parts: [{ type: 'text', text }],
      authorActorId: null,
      authorKind: 'application',
      application: {
        title: details.title ?? null,
        senderName: details.senderName ?? null,
        link: details.link ?? null,
        trusted: details.trusted ?? false
      }
    };
    this.update(conversationId, current => ({ ...current, messages: [...current.messages, message] }));
    const stored = this.conversations.get(conversationId)!.messages.find(item => item.id === message.id)!;
    this.emitLive({ kind: 'event', data: { conversationId, actorId: 'application', type: 'message.created', data: stored } });
    this.emitChanged(conversationId);
    return stored;
  }

  /**
   * Raises an alert for the signed-in person, as a rule or the application's code would, or updates the
   * one with the same id. The alert list and the badge show it on their next read.
   */
  raiseAlert(alert: NhAssistantMockAlert): Alert {
    return this.alerts.raise(alert);
  }

  /**
   * Replaces or adds a kind in the person's notification choices, as when the application changes its
   * alert kinds in code; `GET notifications` lists it from the next read.
   */
  setAlertKind(kind: NotificationAlertKind): void {
    this.alerts.setKind(kind);
  }

  /** Resolves one of the person's alerts; the alert list shows it as resolved. */
  resolveAlert(alertId: string): void {
    this.alerts.resolve(alertId);
  }

  /** Switches the simulated `NewHeap:AI:Assistant:Enabled` flag. */
  setEnabled(enabled: boolean): void {
    this.enabledState.set(enabled);
  }

  /**
   * Switches the simulated `NewHeap:AI:Assistant:MessageFeedback` flag, off at the start as on the
   * server: while it is on, `GET status` reports `messageFeedback` and people rate the assistant's
   * finished answers in a chat.
   */
  setMessageFeedback(messageFeedback: boolean): void {
    this.messageFeedbackState = messageFeedback;
  }

  /** Switches the simulated `NewHeap:AI:Assistant:AgentWork` flag; people keep chatting either way. */
  setAgentWork(agentWork: boolean): void {
    this.admin.setAgentWork(agentWork);
  }

  /** Switches whether the caller passes the admin policy (`canAdminister`, `admin/*`). */
  setCanAdminister(canAdminister: boolean): void {
    this.admin.setCanAdminister(canAdminister);
    this.canAdministerState.set(canAdminister);
  }

  /** Switches whether the caller passes the application's agent rights policy (`mayChangeAgentRights`). */
  setMayChangeAgentRights(mayChange: boolean): void {
    this.admin.agentRights.set(mayChange);
  }

  /** Replaces the tools a simulated MCP server lists; the next sync picks them up. */
  setRemoteTools(serverId: string, tools: NhAssistantMockRemoteTool[]): void {
    this.admin.setRemoteTools(serverId, tools);
  }

  /**
   * The window the assistant components open for MCP authorizations; `provideNhAssistantMockApi`
   * provides it as `NH_ASSISTANT_MCP_AUTHORIZATION_WINDOW`.
   */
  readonly authorizationWindow = new NhAssistantMockAuthorizationWindow(flowId => this.admin.authorizeFlow(flowId));

  /** What the mock authorization window answers next: the person approves, denies or closes it. */
  setMcpAuthorizationOutcome(outcome: 'approve' | 'deny' | 'cancel'): void {
    this.admin.setMcpAuthorizationOutcome(outcome);
  }

  /**
   * Simulates an OAuth connection that ended outside the application: a refused refresh
   * (`reauthorization-required`) or another authorization server (`issuer-changed`).
   */
  setMcpConnectionStatus(serverId: string, status: 'reauthorization-required' | 'issuer-changed'): void {
    this.admin.setMcpConnectionStatus(serverId, status);
  }

  /**
   * Publishes or changes one version of a text asset of the application. A skill or agent that names
   * this version with another hash then reports `asset-changed`, as after the server's next load.
   */
  setInstructionAsset(asset: NhAssistantMockInstructionAsset): void {
    this.admin.instructionAssets.setAsset(asset);
  }

  /** Removes one version of a text asset; what names it reports `asset-missing`. */
  removeInstructionAsset(assetId: string, version: number): void {
    this.admin.instructionAssets.removeAsset(assetId, version);
  }

  /** The files people uploaded, oldest first, as the application's file source stored them. */
  get uploads(): readonly { conversationId: string; name: string; mediaType: string; size: number; reference: FileReference }[] {
    return this.files.uploads;
  }

  /**
   * An upload implementation (`NH_ASSISTANT_UPLOAD`) that answers `POST conversations/{id}/files` with
   * the server's checks, after reporting the progress in four steps.
   */
  readonly upload = async (request: NhAssistantUploadRequest): Promise<Response> => {
    const path = this.pathOf(request.url);
    const file = request.body.get('file');
    this.requests.push({
      method: 'POST',
      path: path ?? request.url,
      headers: { ...request.headers },
      body: file instanceof Blob ? { name: file instanceof File ? file.name : null, mediaType: file.type, size: file.size } : undefined
    });

    const total = file instanceof Blob ? file.size : 0;
    for (const share of [0.25, 0.5, 0.75, 1]) {
      if (request.signal.aborted) {
        throw new DOMException('The operation was aborted.', 'AbortError');
      }
      await delay(this.scenario.timing?.eventDelayMs ?? 40);
      request.onProgress(Math.round(total * share), total);
    }
    if (request.signal.aborted) {
      throw new DOMException('The operation was aborted.', 'AbortError');
    }

    const segments = path?.split('/').map(segment => decodeURIComponent(segment)) ?? [];
    if (!this.enabledState() || segments.length !== 3 || segments[0] !== 'conversations' || segments[2] !== 'files') {
      return this.empty(404);
    }
    const conversation = this.conversations.get(segments[1]);
    if (!conversation) {
      return this.error('assistant-conversation-not-found');
    }

    return this.result(await this.files.upload(
      conversation.id,
      this.offersFiles(),
      this.uploadsOf(conversation.agentId),
      request.headers,
      request.body));
  };

  /** A `fetch` implementation that answers the assistant endpoints below `apiBaseUrl`. */
  readonly fetch = async (input: string, init: RequestInit): Promise<Response> => {
    const method = (init.method ?? 'GET').toUpperCase();
    const url = new URL(input, 'http://mock.local');
    const path = this.pathOf(input);
    const binary = init.body instanceof Blob ? init.body : null;
    const body = typeof init.body === 'string' && init.body.length > 0 ? JSON.parse(init.body) : undefined;

    this.requests.push({ method, path: path ?? url.pathname, headers: { ...(init.headers as Record<string, string>) }, body: body ?? binary ?? undefined });

    if (init.signal?.aborted) {
      throw new DOMException('The operation was aborted.', 'AbortError');
    }
    if (path === null) {
      return this.empty(404);
    }
    // The ZIP of an agent package folder arrives as bytes (AO-13).
    if (binary && method === 'POST' && path === 'admin/agent-packages/read-files') {
      const headers = new Headers(init.headers ?? {});
      return this.result(await this.agentPackages.readFiles(new Uint8Array(await binary.arrayBuffer()), headers.get('Content-Type')));
    }

    return this.route(method, path, url.searchParams, body, languageOf(init.headers));
  };

  private route(method: string, path: string, query: URLSearchParams, body: unknown, language: string | null = null): Response {
    const segments = path.split('/').map(segment => decodeURIComponent(segment));

    if (method === 'GET' && path === 'status') {
      const limits = { ...defaultLimits, ...this.scenario.limits };
      const collaboration = {
        directory: (this.scenario.collaboration?.directory?.length ?? 0) > 0,
        hubPath: NH_ASSISTANT_MOCK_HUB_PATH,
        push: this.scenario.collaboration?.push === true,
        maxParticipants: this.maxParticipants()
      };
      return this.json(200, this.enabledState()
        ? {
            enabled: true,
            agents: this.admin.chatAgents(),
            limits,
            canAdminister: this.admin.administers,
            collaboration,
            agentWork: this.admin.agentWork,
            messageFeedback: this.messageFeedbackState
          }
        : { enabled: false, agents: [], limits, canAdminister: false, agentWork: false, messageFeedback: false });
    }
    if (!this.enabledState()) {
      return this.empty(404);
    }

    if (method === 'GET' && path === 'agents') {
      // The agents of a chat about a subject, which the caller must be able to read (FB25).
      const subject = this.chatSubject(query.get('subjectType'), query.get('subjectId'), language);
      return 'code' in subject ? this.error(subject.code) : this.json(200, this.admin.chatAgents(subject.subject?.subjectType ?? null));
    }
    if (path === 'preferences') {
      return this.result(this.admin.handlePreferences(method, body));
    }
    if (segments[0] === 'mcp-connections') {
      return this.result(this.admin.handleMcpConnections(method, segments, body));
    }
    if (segments[0] === 'alerts') {
      return this.result(this.alerts.handle(method, segments, query, body) ?? { status: 404 });
    }
    if (path === 'notifications') {
      if (method === 'PUT') {
        const update = body as { pushEnabled?: unknown; alertKinds?: unknown; liftSubjectMutes?: unknown } | undefined;
        if (update?.pushEnabled === undefined && update?.alertKinds === undefined && update?.liftSubjectMutes === undefined) {
          return this.error('assistant-validation');
        }
        // The choices per alert kind apply together with the push switch and the lifted mutes, or none does.
        const refused = this.alerts.liftRefusal(update?.liftSubjectMutes) ?? this.alerts.update(update?.alertKinds);
        if (refused) {
          return this.result(refused);
        }
        this.alerts.lift(update?.liftSubjectMutes);
        if (typeof update?.pushEnabled === 'boolean') {
          this.pushEnabled = update.pushEnabled;
        }
      }
      const push = this.scenario.collaboration?.push === true;
      return this.json(200, { pushEnabled: this.pushEnabled, pushAvailable: push, publicKey: push ? 'mock-public-key' : null, ...this.alerts.settings() });
    }
    if (path === 'notifications/push-subscription') {
      return this.error('assistant-push-unavailable');
    }
    if (segments[0] === 'admin' && segments[1] === 'agents' && segments[3] === 'runs' && segments.length === 4) {
      return this.result(this.agentRuns.handleAgentRuns(method, segments[2], query, language));
    }
    if (segments[0] === 'admin') {
      // Agent packages have endpoints of their own; every other save runs under their locks, and
      // every read of the administration carries the links of the parts.
      const packaged = this.agentPackages.handle(method, segments, body);
      if (packaged) {
        return this.result(packaged);
      }
      const result = this.agentPackages.guard(method, segments, () => this.adminResult(method, segments, query, body, language));
      return this.result(this.agentPackages.decorate(method, segments, result));
    }
    if (segments[0] === 'boards') {
      return this.result(this.boards.handle(method, segments, query, language) ?? { status: 404 });
    }
    if (segments[0] === 'subjects') {
      return this.result(this.agentRuns.handleSubjects(method, segments, language)
        ?? this.subjects.handle(method, segments, query, language)
        ?? { status: 404 });
    }
    if (segments[0] === 'runs') {
      return this.result(this.agentRuns.handleRuns(method, segments, query, body, language) ?? { status: 404 });
    }
    if (segments[0] === 'threads') {
      return this.result(this.agentRuns.handleThreads(method, segments, query, body, language) ?? { status: 404 });
    }
    if (segments[0] === 'approvals') {
      return this.result(this.proposals.handle(method, segments, query, body) ?? { status: 404 });
    }
    if (segments[0] !== 'conversations') {
      return this.empty(404);
    }

    if (segments.length === 1) {
      if (method === 'GET') {
        return this.json(200, this.list(query));
      }
      if (method === 'POST') {
        return this.create(body as CreateConversationRequest, language);
      }
      return this.empty(405);
    }

    const conversation = this.conversations.get(segments[1]);
    if (!conversation) {
      return this.empty(404);
    }

    if (method === 'GET' && segments[2] === 'artifacts') {
      // Mock turns save no artifacts. The real endpoints list saved versions and download by id.
      return segments.length === 3 ? this.json(200, []) : this.error('assistant-artifact-not-found');
    }

    if (segments.length === 2) {
      if (method === 'GET') {
        return this.json(200, this.view(conversation));
      }
      if (method === 'DELETE') {
        this.conversations.delete(conversation.id);
        this.pendingApprovals.delete(conversation.id);
        this.pendingQuestions.delete(conversation.id);
        this.emitLive({ kind: 'removed', data: { conversationId: conversation.id } });
        return this.empty(204);
      }
      return this.empty(405);
    }

    if (method === 'POST' && segments.length === 3 && segments[2] === 'read') {
      return this.markRead(conversation, (body as { sequence?: number } | undefined)?.sequence);
    }
    if (segments.length === 3 && segments[2] === 'share-link') {
      if (method === 'POST') {
        const token = this.nextId().replace(/-/g, '');
        this.shareTokens.set(conversation.id, token);
        return this.json(200, { token });
      }
      if (method === 'DELETE') {
        this.shareTokens.delete(conversation.id);
        return this.empty(204);
      }
    }
    if (method === 'POST' && segments.length === 3 && segments[2] === 'join') {
      const token = (body as { token?: string } | undefined)?.token;
      return token && this.shareTokens.get(conversation.id) === token
        ? this.json(200, this.view(conversation))
        : this.error('assistant-share-link-invalid');
    }
    if (method === 'GET' && segments.length === 3 && segments[2] === 'participant-candidates') {
      return this.candidates(conversation, query.get('query') ?? '');
    }
    if (method === 'POST' && segments.length === 3 && segments[2] === 'participants') {
      return this.invite(conversation, (body as { actorId?: string } | undefined)?.actorId);
    }
    if (method === 'DELETE' && segments.length === 4 && segments[2] === 'participants') {
      const removed = this.removeMember(conversation.id, segments[3]);
      return removed ? this.empty(204) : this.error('assistant-participant-not-found');
    }

    if (method === 'POST' && segments.length === 3 && segments[2] === 'messages') {
      return this.sendMessage(conversation, body as SendMessageRequest);
    }
    if (method === 'POST' && segments.length === 3 && segments[2] === 'cancel') {
      return this.cancel(conversation);
    }
    if (segments.length === 5 && segments[2] === 'messages' && segments[4] === 'feedback') {
      if (method === 'PUT') {
        return this.rate(conversation, segments[3], body as { rating?: string; category?: string | null; text?: string | null } | undefined);
      }
      if (method === 'DELETE') {
        return this.withdrawRating(conversation, segments[3]);
      }
      return this.empty(405);
    }
    if (method === 'POST' && segments.length === 5 && segments[2] === 'approvals' && segments[4] === 'decide') {
      return this.decide(conversation, segments[3], body as DecideApprovalRequest);
    }
    if (method === 'POST' && segments.length === 5 && segments[2] === 'approvals' && segments[4] === 'resolve') {
      return this.resolve(conversation, segments[3], body as ResolveApprovalRequest);
    }
    if (method === 'POST' && segments.length === 5 && segments[2] === 'questions' && segments[4] === 'answer') {
      return this.answer(conversation, segments[3], body as AnswerQuestionRequest);
    }

    return this.empty(404);
  }

  private list(query: URLSearchParams): { items: ConversationSummary[]; total: number } {
    const page = Math.max(1, Number(query.get('page') ?? 1));
    const itemsPerPage = Math.max(1, Number(query.get('itemsPerPage') ?? 20));
    const all = [...this.conversations.values()]
      .sort((left, right) => right.updatedAt.localeCompare(left.updatedAt))
      .map(conversation => this.summary(conversation));

    return { items: all.slice((page - 1) * itemsPerPage, page * itemsPerPage), total: all.length };
  }

  private create(request: CreateConversationRequest, language: string | null = null): Response {
    const agent = this.admin.offeredAgents().find(item => item.id === request?.agentId);
    if (!agent) {
      return this.empty(400);
    }
    // Like the server: a chat about a subject needs a subject the caller may read (FB25), and an agent
    // that works on it.
    const subject = this.chatSubject(request.subjectType ?? null, request.subjectId ?? null, language);
    if ('code' in subject) {
      return this.error(subject.code);
    }
    const refusal = this.admin.chatRefusal(agent.id, subject.subject?.subjectType ?? null);
    if (refusal) {
      return this.error(refusal);
    }

    const now = new Date().toISOString();
    const conversation: Conversation = {
      id: this.nextId(),
      agentId: agent.id,
      agentVersion: agent.version,
      title: request.title ?? null,
      status: 'idle',
      createdAt: now,
      updatedAt: now,
      messages: [],
      pendingApproval: null,
      ...(subject.subject ? { subject: subject.subject } : {})
    };
    this.conversations.set(conversation.id, conversation);
    this.readPositions.set(conversation.id, 0);

    return this.json(201, this.view(conversation));
  }

  private sendMessage(conversation: Conversation, request: SendMessageRequest): Response {
    const text = request?.text?.trim() ?? '';
    const limit = this.scenario.limits?.maxMessageChars ?? defaultLimits.maxMessageChars;
    if (text.length === 0 || text.length > limit || !request.clientMessageId) {
      return this.empty(400);
    }
    // Like the server: the attachments are checked before the turn claims the conversation.
    const uploads = this.uploadsOf(conversation.agentId);
    const filesCode = this.files.checkMessage(request.files, this.offersFiles(), uploads?.maxFiles ?? 5);
    if (filesCode) {
      return this.error(filesCode);
    }
    // Like the server: a question or an approval that passed its lifetime closes as expired, and the
    // message starts its turn (CS9).
    this.closeExpiredWait(conversation);
    if (!acceptsMessage(this.conversations.get(conversation.id)?.status ?? conversation.status)) {
      return this.empty(409);
    }

    // Like the server: an invalid page context is dropped, never a 400.
    const pageContext = normalizeNhAssistantClientContext(request.clientContext);
    this.pageContexts.set(conversation.id, pageContext);
    const turn = this.findTurn(text, conversation.agentId, pageContext);
    const userMessageId = this.nextId();
    const assistantMessageId = this.nextId();
    const files: FileReference[] = request.files ?? [];
    // The turn opens the attachments with the sender's rights; it ends with the first refusal and the
    // message keeps only what the model read.
    const refusal = files.length === 0 ? null : uploads ? this.files.openCode(conversation.id, files) : 'assistant-files-not-accepted';
    const parts: MessagePart[] = [
      { type: 'text', text },
      ...(refusal ? [] : files.map(file => ({ type: 'file' as const, name: file.name, mediaType: file.mediaType, size: file.size })))
    ];
    this.activeActors.set(conversation.id, this.currentUser.actorId);
    this.update(conversation.id, current => ({
      ...current,
      title: current.title ?? text.slice(0, 60),
      status: 'running',
      messages: [
        ...current.messages,
        { id: userMessageId, role: 'user', createdAt: new Date().toISOString(), parts, authorActorId: this.currentUser.actorId }
      ]
    }));
    // The sender has read their own message.
    this.readPositions.set(conversation.id, lastSequence(this.conversations.get(conversation.id)!));

    return this.stream(conversation.id, async emit => {
      await emit({ type: 'turn.started', data: { turnId: this.nextId(), userMessageId, assistantMessageId } });
      const steps: NhAssistantMockStep[] = refusal
        ? [{ error: { code: refusal, messageKey: `nh-assistant.errors.${refusal}` } }]
        : turn?.steps ?? [];
      await this.playSteps(conversation.id, assistantMessageId, steps, emit);
    });
  }

  /**
   * `POST conversations/{id}/approvals/{approvalId}/decide`: approves or rejects the approval the
   * turn waits for, or leaves a consulted agent's proposal with a `leaveRoute` for the subject's
   * approvers (`leave`). Leaving closes it here, names the proposal that now waits at the subject
   * (`consultation.movedToApprovalId`) and resumes the turn with the step's `left` steps.
   */
  private decide(conversation: Conversation, approvalId: string, request: DecideApprovalRequest): Response {
    const pending = this.pendingApprovals.get(conversation.id);
    if (!pending || pending.approval.approvalId !== approvalId) {
      return this.empty(404);
    }
    const decider = this.activeActors.get(conversation.id);
    if (decider && decider !== this.currentUser.actorId) {
      return this.error('assistant-approval-forbidden');
    }
    const decision = request?.decision;
    if (decision !== 'approve' && decision !== 'reject' && decision !== 'leave') {
      return this.error('assistant-approval-decision-invalid');
    }
    if (decision === 'leave' && !pending.approval.consultation) {
      return this.error('assistant-approval-decision-invalid');
    }
    if (decision === 'leave' && !pending.approval.consultation?.leaveRoute) {
      return this.error('assistant-consult-proposal-refused');
    }
    if (request.expectedProposalHash !== pending.approval.proposalHash) {
      return this.empty(409);
    }
    if (Date.parse(pending.approval.expiresAt) <= Date.now()) {
      return this.empty(409);
    }

    this.pendingApprovals.delete(conversation.id);
    const lastUser = [...conversation.messages].reverse().find(message => message.role === 'user');
    this.update(conversation.id, current => applyNhAssistantApprovalDecision(current, approvalId, decision));
    if (decision === 'leave') {
      const movedToApprovalId = this.nextId();
      this.update(conversation.id, current => withMovedApproval(current, approvalId, movedToApprovalId));
    }

    return this.stream(conversation.id, async emit => {
      await emit({
        type: 'turn.started',
        data: { turnId: this.nextId(), userMessageId: lastUser?.id ?? pending.assistantMessageId, assistantMessageId: pending.assistantMessageId }
      });

      if (decision === 'approve') {
        await emit({
          type: 'tool.completed',
          data: {
            invocationId: pending.invocationId,
            status: 'succeeded',
            resultCode: null,
            resultPreview: pending.step.resultPreview ?? null,
            ...(pending.step.resultPresentation ? { resultPresentation: pending.step.resultPresentation } : {})
          }
        });
        await this.playSteps(conversation.id, pending.assistantMessageId, pending.step.approved, emit);
      } else if (decision === 'leave') {
        // The consult call ends: its proposal now waits for the subject's approvers.
        await emit({
          type: 'tool.completed',
          data: { invocationId: pending.invocationId, status: 'succeeded', resultCode: 'assistant-consult-proposal-moved', resultPreview: null }
        });
        await this.playSteps(conversation.id, pending.assistantMessageId, pending.step.left ?? [], emit);
      } else {
        await this.playSteps(conversation.id, pending.assistantMessageId, pending.step.rejected, emit);
      }
    });
  }

  /**
   * `POST conversations/{id}/approvals/{approvalId}/resolve`: the person who approved a proposal in this
   * chat resolves its uncertain hand-off (`canResolve`), as the server does: `hand-to-application` hands
   * it to the application again with a new report deadline, `mark-resolved` confirms it. Another action
   * is refused, as are an approval in another status and one the caller may not resolve. Returns the
   * conversation.
   */
  private resolve(conversation: Conversation, approvalId: string, request: ResolveApprovalRequest): Response {
    const part = conversation.messages
      .flatMap(message => message.parts)
      .find((item): item is ApprovalPart => item.type === 'approval' && item.approvalId === approvalId);
    if (!part) {
      return this.error('assistant-approval-not-found');
    }
    const action = request?.action;
    if (action !== 'hand-to-application' && action !== 'mark-resolved') {
      return this.error('assistant-approval-decision-invalid');
    }
    if (part.status !== 'execution-unknown') {
      return this.error('assistant-execution-not-uncertain');
    }
    if (part.canResolve !== true) {
      return this.error('assistant-approval-forbidden');
    }

    const reportDueAt = new Date(Date.now() + mockReportWithinMs).toISOString();
    this.update(conversation.id, current => withResolvedApproval(current, approvalId, action, reportDueAt));
    return this.json(200, this.view(this.conversations.get(conversation.id) ?? conversation));
  }

  /**
   * `POST conversations/{id}/questions/{questionId}/answer`: the addressee answers the question the
   * turn waits for with the index of a choice, as on the server. Anyone else is refused, as are a
   * choice the question does not offer and a question whose wait ended, which releases the
   * conversation. The answer resumes the turn with the step's answered steps.
   */
  private answer(conversation: Conversation, questionId: string, request: AnswerQuestionRequest): Response {
    const pending = this.pendingQuestions.get(conversation.id);
    const known = conversation.messages.some(message =>
      message.parts.some(part => part.type === 'question' && part.questionId === questionId));
    if (!known) {
      return this.error('assistant-question-not-found');
    }
    if (pending?.question.questionId === questionId && pending.question.addresseeActorId !== this.currentUser.actorId) {
      return this.error('assistant-question-forbidden');
    }
    if (!pending || pending.question.questionId !== questionId) {
      return this.error('assistant-question-not-pending');
    }
    const choice = request?.choice;
    if (typeof choice !== 'number' || !Number.isInteger(choice) || choice < 0 || choice >= pending.question.choices.length) {
      return this.error('assistant-question-answer-invalid');
    }
    if (Date.parse(pending.question.expiresAt) <= Date.now()) {
      this.pendingQuestions.delete(conversation.id);
      this.update(conversation.id, current => withClosedQuestion(current, questionId, 'expired'));
      return this.error('assistant-question-expired');
    }

    this.pendingQuestions.delete(conversation.id);
    this.activeActors.set(conversation.id, this.currentUser.actorId);
    const lastUser = [...conversation.messages].reverse().find(message => message.role === 'user');
    this.update(conversation.id, current => applyNhAssistantQuestionAnswer(current, questionId, choice));
    const answer = pending.question.choices[choice];
    const steps = typeof pending.step.answered === 'function' ? pending.step.answered(answer, choice) : pending.step.answered;
    const assistantMessageId = this.nextId();

    return this.stream(conversation.id, async emit => {
      await emit({ type: 'turn.started', data: { turnId: this.nextId(), userMessageId: lastUser?.id ?? questionId, assistantMessageId } });
      await emit({
        type: 'tool.completed',
        data: { invocationId: questionId, status: 'succeeded', resultCode: null, resultPreview: JSON.stringify({ answer }) }
      });
      await emit({
        type: 'question.answered',
        data: { ...pending.question, status: 'answered', answerIndex: choice, closedAt: new Date().toISOString() }
      });
      await this.playSteps(conversation.id, assistantMessageId, steps, emit);
    });
  }

  /**
   * Closes the question or the approval a chat waits for once its lifetime passed, as a late answer or
   * decision closes it on the server; one that is still valid keeps the chat busy. Agent threads keep
   * their own rules.
   */
  private closeExpiredWait(conversation: Conversation): void {
    if (conversation.status !== 'waiting-for-approval' || conversation.kind === 'thread') {
      return;
    }
    const now = Date.now();
    const question = this.pendingQuestions.get(conversation.id);
    if (question && Date.parse(question.question.expiresAt) <= now) {
      this.pendingQuestions.delete(conversation.id);
      this.update(conversation.id, current => withClosedQuestion(current, question.question.questionId, 'expired'));
      return;
    }
    const pending = this.pendingApprovals.get(conversation.id);
    if (pending && Date.parse(pending.approval.expiresAt) <= now) {
      this.pendingApprovals.delete(conversation.id);
      this.update(conversation.id, current => withExpiredApproval(current, pending.approval.approvalId, pending.invocationId));
    }
  }

  private cancel(conversation: Conversation): Response {
    const run = this.runs.get(conversation.id);
    if (run) {
      run.cancelled = true;
      return this.empty(202);
    }

    const question = this.pendingQuestions.get(conversation.id);
    if (question) {
      this.pendingQuestions.delete(conversation.id);
      this.update(conversation.id, current => withClosedQuestion(current, question.question.questionId, 'cancelled'));
    }

    const pending = this.pendingApprovals.get(conversation.id);
    if (pending) {
      this.pendingApprovals.delete(conversation.id);
      this.update(conversation.id, current => ({
        ...applyNhAssistantApprovalDecision(current, pending.approval.approvalId, 'reject'),
        status: 'idle'
      }));
    }

    return this.empty(202);
  }

  private async playSteps(conversationId: string, assistantMessageId: string, steps: NhAssistantMockStep[], emit: Emit): Promise<void> {
    const usage: TurnUsage = { inputTokens: 180, outputTokens: 0, toolCalls: 0 };
    const complete = (status: 'completed' | 'failed', errorCode: string | null = null) =>
      emit({ type: 'turn.completed', data: { turnId: this.nextId(), status, usage, errorCode } });

    for (const step of steps) {
      if ('text' in step) {
        const text = typeof step.text === 'function' ? step.text(this.pageContexts.get(conversationId) ?? null) : step.text;
        for (const piece of text.match(/\S+\s*|\s+/g) ?? []) {
          usage.outputTokens++;
          await emit({ type: 'message.delta', data: { messageId: assistantMessageId, text: piece } });
        }
      } else if ('screenshot' in step) {
        await emit({ type: 'page-screenshot.requested', data: step.screenshot });
      } else if ('tool' in step) {
        const invocationId = this.nextId();
        usage.toolCalls++;
        await emit({
          type: 'tool.started',
          data: {
            invocationId,
            toolId: step.tool.toolId,
            toolVersion: step.tool.toolVersion ?? 1,
            displayName: step.tool.displayName,
            argumentsPreview: step.tool.argumentsPreview ?? null
          }
        });
        await emit({
          type: 'tool.completed',
          data: {
            invocationId,
            status: step.tool.status ?? 'succeeded',
            resultCode: step.tool.resultCode ?? null,
            resultPreview: step.tool.resultPreview ?? null,
            // As the server, only a call that succeeded carries the application's card.
            ...(step.tool.resultPresentation && (step.tool.status ?? 'succeeded') === 'succeeded'
              ? { resultPresentation: step.tool.resultPresentation }
              : {})
          }
        });
      } else if ('approval' in step) {
        await this.pauseForApproval(conversationId, assistantMessageId, step.approval, emit);
        usage.toolCalls++;
        await emit({ type: 'turn.completed', data: { turnId: this.nextId(), status: 'waiting-for-approval', usage, errorCode: null } });
        return;
      } else if ('question' in step) {
        await this.pauseForQuestion(conversationId, step.question, emit);
        usage.toolCalls++;
        await emit({ type: 'turn.completed', data: { turnId: this.nextId(), status: 'waiting-for-approval', usage, errorCode: null } });
        return;
      } else if ('plan' in step) {
        // update_plan counts as a call of the turn and shows as the plan.
        usage.toolCalls++;
        await emit({
          type: 'plan.updated',
          data: {
            turnId: this.nextId(),
            messageId: assistantMessageId,
            plan: { steps: step.plan.steps.map(item => ({ ...item })), updatedAt: new Date().toISOString() }
          }
        });
      } else if ('error' in step) {
        await emit({ type: 'error', data: step.error });
        // The mock keeps the conversation usable after a failed turn.
        this.update(conversationId, current => ({ ...current, status: 'idle' }));
        return;
      } else if ('fail' in step) {
        await complete('failed', step.fail.errorCode);
        return;
      } else if ('connectionRequired' in step) {
        const needed = this.admin.connectionNeeded(step.connectionRequired.serverId);
        if (!needed) {
          continue;
        }
        await emit({ type: 'connection.required', data: { serverId: step.connectionRequired.serverId, ...needed } });
        for (const piece of step.connectionRequired.text?.match(/\S+\s*|\s+/g) ?? []) {
          usage.outputTokens++;
          await emit({ type: 'message.delta', data: { messageId: assistantMessageId, text: piece } });
        }
        break;
      }
    }

    await complete('completed');
  }

  private async pauseForApproval(
    conversationId: string,
    assistantMessageId: string,
    step: NhAssistantMockApprovalStep['approval'],
    emit: Emit
  ): Promise<void> {
    const invocationId = this.nextId();
    await emit({
      type: 'tool.started',
      data: {
        invocationId,
        toolId: step.toolId,
        toolVersion: step.toolVersion ?? 1,
        displayName: step.displayName,
        argumentsPreview: step.argumentsPreview
      }
    });

    const approval: ApprovalPart = {
      type: 'approval',
      approvalId: this.nextId(),
      proposalId: this.nextId(),
      proposalHash: `sha256:${this.nextId().replace(/-/g, '')}`,
      toolId: step.toolId,
      summary: step.summary,
      presentation: step.presentation,
      argumentsPreview: step.argumentsPreview,
      targets: step.targets,
      expiresAt: new Date(Date.now() + (step.expiresInSeconds ?? 300) * 1000).toISOString(),
      status: 'pending',
      ...(step.consultation
        ? {
          consultation: {
            consultationId: step.consultation.consultationId ?? this.nextId(),
            agentId: step.consultation.agentId,
            subjectType: step.consultation.subjectType,
            subjectId: step.consultation.subjectId,
            subjectDisplayName: step.consultation.subjectDisplayName ?? null,
            leaveRoute: step.consultation.leaveRoute ?? null,
            answer: step.consultation.answer ?? null,
            movedToApprovalId: null
          }
        }
        : {})
    };
    this.pendingApprovals.set(conversationId, { approval, invocationId, assistantMessageId, step });
    await emit({ type: 'approval.required', data: approval });
  }

  /** Records the `ask_question` call and posts the question; the turn then waits for its answer. */
  private async pauseForQuestion(
    conversationId: string,
    step: NhAssistantMockQuestionStep['question'],
    emit: Emit
  ): Promise<void> {
    const questionId = this.nextId();
    await emit({
      type: 'tool.started',
      data: {
        invocationId: questionId,
        toolId: askQuestionToolId,
        toolVersion: 1,
        displayName: 'ask_question',
        argumentsPreview: JSON.stringify({ question: step.question, choices: step.choices })
      }
    });

    const question: QuestionPart = {
      type: 'question',
      questionId,
      question: step.question,
      choices: [...step.choices],
      addresseeActorId: step.addresseeActorId ?? this.activeActors.get(conversationId) ?? this.currentUser.actorId,
      expiresAt: new Date(Date.now() + (step.expiresInSeconds ?? 900) * 1000).toISOString(),
      status: 'pending'
    };
    this.pendingQuestions.set(conversationId, { question, step });
    await emit({ type: 'question.asked', data: question });
  }

  private stream(conversationId: string, play: (emit: Emit) => Promise<void>): Response {
    const timing = this.scenario.timing ?? {};
    const firstDelay = timing.firstEventDelayMs ?? 200;
    const eventDelay = timing.eventDelayMs ?? 40;
    const chunkSize = Math.max(1, timing.chunkSize ?? 23);
    const encoder = new TextEncoder();
    const run: ActiveRun = { cancelled: false, aborted: false };
    this.runs.set(conversationId, run);

    let first = true;
    let eventCount = 0;

    return new Response(new ReadableStream<Uint8Array>({
      start: controller => {
        const write = (text: string) => {
          const bytes = encoder.encode(text);
          for (let offset = 0; offset < bytes.length; offset += chunkSize) {
            controller.enqueue(bytes.slice(offset, offset + chunkSize));
          }
        };

        const emit: Emit = async event => {
          await delay(first ? firstDelay : eventDelay);
          first = false;
          if (run.aborted) {
            throw new RunStopped();
          }
          if (run.cancelled && event.type !== 'turn.started') {
            throw new RunStopped();
          }

          this.update(conversationId, current => applyNhAssistantEvent(current, event));
          if (eventCount++ % 5 === 2) {
            write(': keep-alive\n\n');
          }
          write(`event: ${event.type}\ndata: ${JSON.stringify(event.data)}\n\n`);
        };

        void play(emit)
          .catch(async error => {
            if (!(error instanceof RunStopped) || run.aborted) {
              return;
            }

            const usage = { inputTokens: 180, outputTokens: 0, toolCalls: 0 };
            const cancelled: NhAssistantSseEvent = { type: 'turn.completed', data: { turnId: this.nextId(), status: 'cancelled', usage, errorCode: null } };
            this.update(conversationId, current => applyNhAssistantEvent(current, cancelled));
            write(`event: ${cancelled.type}\ndata: ${JSON.stringify(cancelled.data)}\n\n`);
          })
          .finally(() => {
            if (this.runs.get(conversationId) === run) {
              this.runs.delete(conversationId);
            }
            if (!run.aborted) {
              controller.close();
            }
          });
      },
      cancel: () => {
        run.aborted = true;
      }
    }), { status: 200, headers: { 'content-type': 'text/event-stream; charset=utf-8', 'cache-control': 'no-cache' } });
  }

  private findTurn(text: string, agentId: string, pageContext: ClientContext | null): NhAssistantMockTurn | undefined {
    return this.scenario.turns.find(turn => {
      const match = turn.match;
      if (match === undefined) {
        return true;
      }
      if (typeof match === 'string') {
        return text.toLowerCase().includes(match.toLowerCase());
      }
      if (match instanceof RegExp) {
        return match.test(text);
      }
      return match(text, agentId, pageContext);
    });
  }

  private update(conversationId: string, change: (conversation: Conversation) => Conversation): void {
    const conversation = this.conversations.get(conversationId);
    if (!conversation) {
      return;
    }
    const updated = withSequences({ ...change(conversation), updatedAt: new Date().toISOString() });
    if (updated.status !== 'running' && updated.status !== 'waiting-for-approval') {
      this.activeActors.delete(conversationId);
    }
    this.conversations.set(conversationId, updated);
    if (updated.status !== conversation.status || updated.title !== conversation.title) {
      this.emitChanged(conversationId);
    }
  }

  /** The conversation as the signed-in user sees it. */
  private view(conversation: Conversation): Conversation {
    const members = this.members.get(conversation.id) ?? [];
    return {
      ...conversation,
      ...this.summary(conversation),
      members,
      shareToken: this.shareTokens.get(conversation.id) ?? null,
      currentActorId: this.currentUser.actorId
    };
  }

  private summary(conversation: Conversation): ConversationSummary {
    const latest = lastSequence(conversation);
    const members = this.members.get(conversation.id) ?? [];
    return {
      id: conversation.id,
      agentId: conversation.agentId,
      title: conversation.title,
      status: conversation.status,
      createdAt: conversation.createdAt,
      updatedAt: conversation.updatedAt,
      role: 'owner',
      participantCount: Math.max(0, members.length - 1),
      lastMessageSequence: latest,
      lastReadSequence: Math.min(this.readPositions.get(conversation.id) ?? latest, latest),
      activeActorId: this.activeActors.get(conversation.id) ?? null,
      ...(conversation.subject ? { subject: conversation.subject } : {})
    };
  }

  /**
   * The subject of a chat that `subjectType` and `subjectId` name, as the server checks it (FB25): none
   * without either, `assistant-subject-invalid` with only one of them or a platform type,
   * `assistant-subject-type-unknown` for a type the scenario does not register and
   * `assistant-subject-not-found` for a subject the caller may not read.
   */
  private chatSubject(
    subjectType: string | null,
    subjectId: string | null,
    language: string | null
  ): { subject: ConversationSubject | null } | { code: string } {
    if (!subjectType && !subjectId) {
      return { subject: null };
    }
    if (!subjectType || !subjectId || subjectType.startsWith('nh-')) {
      return { code: 'assistant-subject-invalid' };
    }

    const described = this.subjects.describe(subjectType, subjectId, language, this.admin.administers);
    if (described === undefined) {
      return { code: 'assistant-subject-type-unknown' };
    }
    if (described === null) {
      return { code: 'assistant-subject-not-found' };
    }

    return {
      subject: {
        subjectType: described.subjectType,
        subjectId: described.subjectId,
        subjectDisplayName: described.displayName,
        subjectTypeName: described.typeName,
        subjectLink: described.link
      }
    };
  }

  private markRead(conversation: Conversation, sequence: number | undefined): Response {
    const latest = lastSequence(conversation);
    const target = Math.min(sequence ?? latest, latest);
    if (target > (this.readPositions.get(conversation.id) ?? 0)) {
      this.readPositions.set(conversation.id, target);
      this.emitLive({ kind: 'read', data: { conversationId: conversation.id, lastReadSequence: target } });
    }
    return this.empty(204);
  }

  private candidates(conversation: Conversation, query: string): Response {
    const directory = this.scenario.collaboration?.directory ?? [];
    if (directory.length === 0) {
      return this.error('assistant-directory-unavailable');
    }
    const text = query.trim().toLowerCase();
    if (text.length < 2) {
      return this.error('assistant-validation');
    }
    const members = new Set((this.members.get(conversation.id) ?? []).map(member => member.actorId));
    return this.json(200, directory
      .filter(person => person.actorId !== this.currentUser.actorId && !members.has(person.actorId))
      .filter(person => person.displayName.toLowerCase().includes(text))
      .map(person => ({ actorId: person.actorId, displayName: person.displayName, detail: person.detail ?? null })));
  }

  private invite(conversation: Conversation, actorId: string | undefined): Response {
    const person = (this.scenario.collaboration?.directory ?? []).find(item => item.actorId === actorId);
    if (!person) {
      return this.error('assistant-participant-not-found');
    }
    const participants = (this.members.get(conversation.id) ?? []).filter(member => member.role === 'participant');
    if (participants.length >= this.maxParticipants()) {
      return this.error('assistant-participant-limit-reached');
    }
    this.addMember(conversation.id, person, 'participant');
    return this.empty(204);
  }

  private addMember(conversationId: string, person: NhAssistantMockPerson, role: ConversationMember['role']): void {
    const members = this.members.get(conversationId) ?? [];
    if (members.some(member => member.actorId === person.actorId)) {
      return;
    }
    const joinedAt = new Date().toISOString();
    const owner: ConversationMember[] = members.length === 0
      ? [{ actorId: this.currentUser.actorId, displayName: this.currentUser.displayName, role: 'owner', joinedAt }]
      : [];
    this.members.set(conversationId, [...members, ...owner, { actorId: person.actorId, displayName: person.displayName, role, joinedAt }]);
    this.emitChanged(conversationId);
  }

  private removeMember(conversationId: string, actorId: string): boolean {
    const members = this.members.get(conversationId) ?? [];
    if (!members.some(member => member.actorId === actorId && member.role === 'participant')) {
      return false;
    }
    const remaining = members.filter(member => member.actorId !== actorId);
    this.members.set(conversationId, remaining.length > 1 ? remaining : []);
    this.emitChanged(conversationId);
    return true;
  }

  private emitChanged(conversationId: string): void {
    const conversation = this.conversations.get(conversationId);
    if (!conversation) {
      return;
    }
    const summary = this.summary(conversation);
    this.emitLive({
      kind: 'changed',
      data: {
        conversationId,
        status: summary.status,
        title: summary.title,
        updatedAt: summary.updatedAt,
        activeActorId: summary.activeActorId ?? null,
        lastMessageSequence: summary.lastMessageSequence ?? 0,
        participantCount: summary.participantCount ?? 0
      }
    });
  }

  /**
   * Announces that the work of an agent changed, as the server does after its runs and proposals:
   * the work of an object reaches the caller, the work of the whole application only when the caller
   * passes the agent's view policy, by default its required policy, and only while a screen watches it
   * (`NhAssistantMockLiveService.watchAgentWork`). The mock runs no agents on its own; call it to show a
   * screen what a run in the background would change. Runs by hand and decisions announce themselves.
   */
  publishAgentWork(change: LiveAgentWorkChanged, agentId: string): void {
    const wholeApplication = change.subjectType === 'nh-system';
    if (wholeApplication && !this.readsApplicationWork(agentId)) {
      return;
    }

    this.emitLive({ kind: 'agent-work', data: change, wholeApplication });
  }

  private emitLive(message: NhAssistantMockLiveMessage): void {
    // Delivered after the current request, as a hub message would arrive.
    queueMicrotask(() => this.liveSubject.next(message));
  }

  private maxParticipants(): number {
    return this.scenario.collaboration?.maxParticipants ?? 20;
  }

  /** A contract error with the one status the server gives its code. */
  /**
   * `PUT conversations/{id}/messages/{messageId}/feedback`: stores or replaces the current user's
   * rating of a finished answer of the assistant, under the rules of the server.
   */
  private rate(
    conversation: Conversation,
    messageId: string,
    request: { rating?: string; category?: string | null; text?: string | null } | undefined
  ): Response {
    const rating = request?.rating;
    const category = request?.category || null;
    const text = request?.text?.trim() || null;
    const known = rating === 'up' || rating === 'down';
    const categoryFits = category === null
      || (rating === 'down' && (NH_ASSISTANT_MESSAGE_FEEDBACK_CATEGORIES as readonly string[]).includes(category));
    if (!known || !categoryFits || (text?.length ?? 0) > NH_ASSISTANT_MAX_MESSAGE_FEEDBACK_TEXT) {
      return this.error('assistant-feedback-invalid');
    }

    const message = conversation.messages.find(item => item.id === messageId);
    if (!message) {
      return this.error('assistant-message-not-found');
    }
    const open = conversation.status === 'running' || conversation.status === 'waiting-for-approval';
    if (!this.messageFeedbackState
      || conversation.kind === 'thread'
      || message.role !== 'assistant'
      || (open && message === conversation.messages.at(-1))) {
      return this.error('assistant-message-feedback-not-accepted');
    }

    const now = new Date().toISOString();
    const feedback: MessageFeedback = {
      messageId,
      rating,
      category: category as MessageFeedbackCategory | null,
      text,
      createdAt: message.feedback?.createdAt ?? now,
      updatedAt: now
    };
    this.replaceMessage(conversation, { ...message, feedback });
    return this.json(200, feedback);
  }

  /** `DELETE conversations/{id}/messages/{messageId}/feedback`: takes the current user's rating back. */
  private withdrawRating(conversation: Conversation, messageId: string): Response {
    const message = conversation.messages.find(item => item.id === messageId);
    if (!message) {
      return this.error('assistant-message-not-found');
    }

    this.replaceMessage(conversation, { ...message, feedback: null });
    return this.empty(204);
  }

  private replaceMessage(conversation: Conversation, message: Message): void {
    this.conversations.set(conversation.id, {
      ...conversation,
      messages: conversation.messages.map(item => item.id === message.id ? message : item)
    });
  }

  private error(code: string): Response {
    return this.result(mockFailure(code));
  }

  /** The path below `apiBaseUrl`, or `null` for another URL. */
  private pathOf(input: string): string | null {
    const url = new URL(input, 'http://mock.local');
    const base = new URL(this.config.apiBaseUrl.replace(/\/+$/, ''), 'http://mock.local').pathname;
    return url.pathname.startsWith(`${base}/`) ? url.pathname.slice(base.length + 1) : null;
  }

  /** Whether the application keeps files for the assistant: an agent of the scenario takes uploads. */
  private offersFiles(): boolean {
    return this.scenario.agents.some(agent => !!agent.uploads);
  }

  /** What people may attach to a message to the agent, as its summary says. */
  private uploadsOf(agentId: string): AgentUploads | null {
    return this.admin.offeredAgents().find(agent => agent.id === agentId)?.uploads
      ?? this.scenario.agents.find(agent => agent.id === agentId)?.uploads
      ?? null;
  }

  /**
   * Whether the caller decides the agent's proposals of the whole application: an approver of the whole
   * application (an administrator in the mock) who passes the agent's view policy, by default its
   * required policy.
   */
  /** Whether the caller passes the agent's view policy, by default its required policy. */
  private readsApplicationWork(agentId: string): boolean {
    const agent = this.admin.allAgents().find(item => item.id === agentId);
    const policy = agent?.viewPolicy ?? agent?.requiredPolicy ?? null;
    return policy === null || (this.scenario.callerPolicies?.includes(policy) ?? true);
  }

  private decidesForApplication(agentId: string): boolean {
    if (!this.admin.administers) {
      return false;
    }
    const agent = this.admin.allAgents().find(item => item.id === agentId);
    const policy = agent?.viewPolicy ?? agent?.requiredPolicy ?? null;
    return policy === null || (this.scenario.callerPolicies?.includes(policy) ?? true);
  }

  /**
   * The scenario's consultations of a thread's agent, newest first, each with the proposals of the
   * scenario that name it, counted per route; `null` when the scenario lists none there.
   */
  private consultationsOf(conversationId: string): AgentConsultationList | null {
    const listed = (this.scenario.consultations ?? []).filter(item => item.conversationId === conversationId);
    if (listed.length === 0) {
      return null;
    }

    const items = listed
      .map(item => {
        const proposals = this.proposals.consultationCounts(item.id);
        const createdAt = item.createdAt ?? consultationStart;
        const status = item.status ?? 'completed';
        return {
          id: item.id,
          askerActorId: item.askerActorId,
          askerDisplayName: item.askerDisplayName ?? null,
          askingAgentId: item.askingAgentId ?? null,
          depth: 1,
          status,
          failureCode: status === 'failed' ? 'assistant-consult-failed' : null,
          toolCalls: 0,
          inputTokens: 0,
          outputTokens: 0,
          proposalCount: proposals.total,
          createdAt,
          endedAt: status === 'running' ? null : createdAt,
          proposalsByRoute: proposals.byRoute
        };
      })
      .sort((left, right) => right.createdAt.localeCompare(left.createdAt));
    return { items, total: items.length };
  }

  private nextId(): string {
    this.sequence++;
    const suffix = this.sequence.toString(16).padStart(12, '0');
    return `00000000-0000-4000-8000-${suffix}`;
  }

  /**
   * The answer of an administration endpoint (`admin/...`) as its area gives it, with the groups of
   * agents and the run catalog in the request's language, without the package locks and links.
   */
  private adminResult(method: string, segments: string[], query: URLSearchParams, body: unknown, language: string | null): NhAssistantMockResult {
    if (segments[1] === 'agents' && segments[3] === 'groups' && segments.length === 4) {
      return this.boards.handleAdminGroups(method, segments[2], body);
    }
    if (segments[1] === 'agents' && segments[3] === 'metadata' && segments.length <= 5) {
      return this.agentMetadata.handle(method, segments[2], segments[4], query, body);
    }

    const result = this.admin.handleAdmin(method, segments, body, query);
    if (method === 'DELETE' && segments[1] === 'agents' && segments.length === 3 && result.status === 204) {
      this.boards.forget(segments[2]);
      this.agentMetadata.forget(segments[2]);
      this.agentPackages.forget(segments[2]);
    }
    // The run catalog lists the subject types and the groups in the request's language, as the
    // server does; agents carry their groups.
    if (method === 'GET' && segments.length === 2 && segments[1] === 'run-catalog' && result.status === 200) {
      return {
        ...result,
        body: {
          ...(result.body as object),
          subjectTypes: this.subjects.catalog(language),
          agentGroups: this.boards.catalog(language),
          agentMetadata: this.agentMetadata.catalog()
        }
      };
    }
    return segments[1] === 'agents' && result.status >= 200 && result.status < 300 ? this.withGroups(result) : result;
  }

  /** An administration request of the agent packages, as `adminResult` answers it, for a path with its query. */
  private adminCall(method: string, path: string, body?: unknown): NhAssistantMockResult {
    const url = new URL(path, 'http://mock.local/');
    const segments = url.pathname.slice(1).split('/').map(segment => decodeURIComponent(segment));
    return this.adminResult(method, segments, url.searchParams, body, null);
  }

  /** An administration answer about agents with each agent's groups, as the server answers it. */
  private withGroups(result: { status: number; body?: unknown }): { status: number; body?: unknown } {
    const enrich = (item: unknown): unknown => {
      const agent = item as { id?: unknown; source?: unknown } | null;
      return agent && typeof agent.id === 'string' && typeof agent.source === 'string'
        ? { ...agent, ...this.groupsOf(agent.id) }
        : item;
    };
    return Array.isArray(result.body) ? { ...result, body: result.body.map(enrich) } : { ...result, body: enrich(result.body) };
  }

  private groupsOf(agentId: string): { groups: string[]; codeGroups: string[] } {
    const membership = this.boards.membership(agentId);
    return { groups: membership.groups, codeGroups: membership.codeGroups };
  }

  private result(result: NhAssistantMockResult): Response {
    if (result.bytes !== undefined) {
      return new Response(result.bytes as BlobPart, { status: result.status, headers: { 'content-type': 'application/octet-stream', ...result.headers } });
    }
    if (result.text !== undefined) {
      return new Response(result.text, { status: result.status, headers: { 'content-type': 'application/json', ...result.headers } });
    }
    return result.body === undefined ? this.empty(result.status) : this.json(result.status, result.body);
  }

  private json(status: number, value: unknown): Response {
    return new Response(JSON.stringify(value), { status, headers: { 'content-type': 'application/json' } });
  }

  private empty(status: number): Response {
    return new Response(null, { status });
  }
}

function languageOf(headers: RequestInit['headers']): string | null {
  const values = new Headers(headers ?? {});
  return values.get('Accept-Language');
}

function delay(milliseconds: number): Promise<void> {
  return new Promise(resolve => setTimeout(resolve, milliseconds));
}

/**
 * A consulted agent's proposal the person left for the subject's approvers, as the server reads it
 * afterwards: closed here and naming the proposal that waits at the subject.
 */
function withMovedApproval(conversation: Conversation, approvalId: string, movedToApprovalId: string): Conversation {
  const moved = (part: MessagePart): MessagePart =>
    part.type === 'approval' && part.approvalId === approvalId && part.consultation
      ? { ...part, status: 'rejected', consultation: { ...part.consultation, leaveRoute: null, movedToApprovalId } }
      : part;
  return {
    ...conversation,
    messages: conversation.messages.map(message => ({ ...message, parts: message.parts.map(moved) }))
  };
}

/** How long the mock's application may take to report after a hand-off. */
const mockReportWithinMs = 4 * 60 * 60 * 1000;

/**
 * The approval after its uncertain hand-off was resolved: handed to the application again, waiting for
 * its report until `reportDueAt`, or resolved. Either way nobody resolves it again.
 */
function withResolvedApproval(
  conversation: Conversation,
  approvalId: string,
  action: 'hand-to-application' | 'mark-resolved',
  reportDueAt: string
): Conversation {
  const resolved = (part: MessagePart): MessagePart => {
    if (part.type !== 'approval' || part.approvalId !== approvalId) {
      return part;
    }

    const { canResolve: _resolved, ...rest } = part;
    return action === 'hand-to-application'
      ? { ...rest, status: 'awaiting-application', executionResultCode: 'hand-off-acknowledged', executionReportDueAt: reportDueAt }
      : { ...rest, status: 'resolved', executionResultCode: 'resolved-by-approver' };
  };
  return {
    ...conversation,
    messages: conversation.messages.map(message => ({ ...message, parts: message.parts.map(resolved) }))
  };
}

/**
 * A question that closed without an answer, as the server reads it afterwards: expired or withdrawn
 * with its stopped turn. Its call ends, and the conversation takes the next message.
 */
function withClosedQuestion(conversation: Conversation, questionId: string, status: 'expired' | 'cancelled'): Conversation {
  const closedAt = new Date().toISOString();
  const closed = (part: MessagePart): MessagePart => {
    if (part.type === 'question' && part.questionId === questionId) {
      return { ...part, status, closedAt };
    }
    if (part.type === 'tool-call' && part.invocationId === questionId) {
      return status === 'expired'
        ? { ...part, status: 'failed', resultCode: 'assistant-question-expired' }
        : { ...part, status: 'not-executed', resultCode: 'assistant-question-cancelled' };
    }
    return part;
  };
  return {
    ...conversation,
    status: 'idle',
    pendingQuestion: null,
    messages: conversation.messages.map(message => ({ ...message, parts: message.parts.map(closed) }))
  };
}

/**
 * An approval that passed its lifetime, as the server closes it when the next message arrives: it
 * expired, its call failed with `assistant-approval-expired`, and the conversation takes the message.
 */
function withExpiredApproval(conversation: Conversation, approvalId: string, invocationId: string): Conversation {
  const expired = (part: MessagePart): MessagePart => {
    if (part.type === 'approval' && part.approvalId === approvalId) {
      return { ...part, status: 'expired' };
    }
    if (part.type === 'tool-call' && part.invocationId === invocationId) {
      return { ...part, status: 'failed', resultCode: 'assistant-approval-expired' };
    }
    return part;
  };
  return {
    ...conversation,
    status: 'idle',
    pendingApproval: null,
    messages: conversation.messages.map(message => ({ ...message, parts: message.parts.map(expired) }))
  };
}

/** Like the server: a new message starts in an idle conversation or after a failed turn. */
function acceptsMessage(status: Conversation['status']): boolean {
  return status === 'idle' || status === 'failed';
}

/** Numbers messages in order, as the server does, keeping numbers that are already set. */
function withSequences(conversation: Conversation): Conversation {
  let next = lastSequence(conversation);
  if (conversation.messages.every(message => message.sequence !== undefined)) {
    return conversation;
  }
  return {
    ...conversation,
    messages: conversation.messages.map(message => message.sequence === undefined ? { ...message, sequence: ++next } : message)
  };
}

function lastSequence(conversation: Conversation): number {
  return conversation.messages.reduce((maximum, message) => Math.max(maximum, message.sequence ?? 0), 0);
}
