import { CdkVirtualScrollViewport, ScrollingModule } from '@angular/cdk/scrolling';
import { DOCUMENT, NgTemplateOutlet } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  DestroyRef,
  Injector,
  afterNextRender,
  computed,
  effect,
  inject,
  input,
  linkedSignal,
  output,
  signal,
  untracked,
  viewChild
} from '@angular/core';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { ApprovalDecision, ApprovalPart, ApprovalResolution, ConversationMember, ElicitationPart, FilePart, Message, MessageFeedback, QuestionPart, TextPart } from '../../models/assistant-api.models';
import { nhAssistantPrefetchCardViews } from '../../internal/nh-assistant-card-views';
import { nhAssistantFileTypeLabel, nhAssistantFormatFileSize } from '../../internal/nh-assistant-files';
import { NhAssistantIconComponent } from '../../internal/nh-assistant-icon.component';
import { NhAssistantMarkdownPipe } from '../../internal/nh-assistant-markdown.pipe';
import { NhAssistantMessageLinkComponent } from '../../internal/nh-assistant-message-link.component';
import { NhAssistantPartGroupsPipe, nhAssistantSupersededPlans } from '../../internal/nh-assistant-part-groups';
import { NhAssistantApprovalCardComponent } from '../approval-card/nh-assistant-approval-card.component';
import { NhAssistantConnectionRequiredComponent } from '../connection-required/nh-assistant-connection-required.component';
import { NhAssistantElicitationAnswer, NhAssistantElicitationCardComponent } from '../elicitation-card/nh-assistant-elicitation-card.component';
import { NhAssistantAnswerAdjustmentsComponent } from '../answer-adjustments/nh-assistant-answer-adjustments.component';
import { NhAssistantMessageFeedbackComponent } from '../message-feedback/nh-assistant-message-feedback.component';
import { NhAssistantPlanComponent } from '../plan/nh-assistant-plan.component';
import { NhAssistantQuestionCardComponent } from '../question-card/nh-assistant-question-card.component';
import { NhAssistantToolCallGroupComponent } from '../tool-call-group/nh-assistant-tool-call-group.component';
import { NhAssistantToolResultComponent } from '../tool-result/nh-assistant-tool-result.component';
import type { NhAssistantApprovalRight } from '../../services/nh-assistant.store';
import { Subscription } from 'rxjs';
import { AgentArtifact } from '../../models/assistant-agent-run.models';
import { NhAssistantAnswerAdjustmentOffer, NhAssistantAnswerAdjustmentRequest } from '../../services/nh-assistant-answer-adjustments';
import { NhAssistantApiService } from '../../services/nh-assistant-api.service';
import { nhAssistantReloadOnAgentWork } from '../../internal/nh-assistant-agent-work';
import { NhAssistantArtifactsComponent } from '../saved-files/nh-assistant-artifacts.component';
import { NhAssistantTokensDirective } from '../../internal/nh-assistant-tokens';

/** A decision about one approval of the thread. */
export interface NhAssistantApprovalChoice {
  approvalId: string;
  decision: ApprovalDecision;
}

/** The answer the user chose for a question of the thread. */
export interface NhAssistantQuestionAnswer {
  questionId: string;
  /** The zero-based index of the chosen answer. */
  choice: number;
}

/** The user's answer to a request for input of an MCP server of the thread. */
export interface NhAssistantElicitationReply extends NhAssistantElicitationAnswer {
  elicitationId: string;
}

/** How the user resolves the uncertain hand-off of one approval they made in this chat. */
export interface NhAssistantApprovalResolutionChoice {
  approvalId: string;
  resolution: ApprovalResolution;
}

/** Above this number of messages the thread renders through CDK virtual scrolling. */
export const NH_ASSISTANT_VIRTUAL_SCROLL_THRESHOLD = 200;

/** Distance from the bottom, in pixels, within which new content keeps the thread pinned to the end. */
const stickToBottomDistance = 120;

/** The last text of a message: where an answer ends, whatever tool calls or cards follow it. */
function lastTextOf(message: Message): TextPart | null {
  for (let index = message.parts.length - 1; index >= 0; index--) {
    const part = message.parts[index];
    if (part.type === 'text') {
      return part;
    }
  }

  return null;
}

/**
 * The messages of a conversation as a live log. Assistant text renders as sanitized
 * Markdown, with the trailing "Technical details" section of a finished answer closed until the
 * reader opens it, consecutive tool calls as one collapsible group that counts along, and
 * approvals as cards. The files a person attached show by name, type and size. Messages a
 * trigger wrote into an agent thread read as events, not as a person, and a message the application
 * posted reads as the application's, with its sender, title, Markdown text and link, and a label when
 * the assistant follows it as an instruction. While a turn runs without visible progress, a working
 * indicator shows the elapsed time: under the answer `writingMessageId` names, also when the
 * application's or another person's message arrived after it, and at the end without it. The thread
 * follows new content while the user is at the bottom. With `answerAdjustments`, the latest finished
 * answer offers to say it simpler, shorter, with more detail or more technically.
 */
@Component({
  selector: 'nh-assistant-thread',
  standalone: true,
  hostDirectives: [NhAssistantTokensDirective],
  imports: [
    NgTemplateOutlet,
    NhAssistantArtifactsComponent,
    ScrollingModule,
    TranslatePipe,
    NhAssistantIconComponent,
    NhAssistantMarkdownPipe,
    NhAssistantMessageLinkComponent,
    NhAssistantPartGroupsPipe,
    NhAssistantToolCallGroupComponent,
    NhAssistantApprovalCardComponent,
    NhAssistantConnectionRequiredComponent,
    NhAssistantQuestionCardComponent,
    NhAssistantToolResultComponent,
    NhAssistantElicitationCardComponent,
    NhAssistantMessageFeedbackComponent,
    NhAssistantAnswerAdjustmentsComponent,
    NhAssistantPlanComponent
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './nh-assistant-thread.component.html',
  styleUrl: './nh-assistant-thread.component.scss'
})
export class NhAssistantThreadComponent {
  private readonly injector = inject(Injector);
  private readonly translate = inject(TranslateService, { optional: true });

  /** The type and size of an attached file, in the current language. */
  fileMeta(file: FilePart): { type: string; size: string } {
    return {
      type: nhAssistantFileTypeLabel(file.mediaType),
      size: nhAssistantFormatFileSize(file.size, this.translate?.getCurrentLang())
    };
  }

  readonly messages = input.required<readonly Message[]>();
  /** Enables files on the messages that produced them; the panel supplies the conversation. */
  readonly conversationId = input<string | null>(null);
  private readonly files = signal<readonly AgentArtifact[]>([]);
  private fileSubscription?: Subscription;
  private filesConversationId: string | null = null;
  readonly filesFailed = signal(false);
  readonly filesByMessage = computed(() => {
    const grouped = new Map<string, AgentArtifact[]>();
    for (const file of this.files()) {
      if (file.messageId) {
        const group = grouped.get(file.messageId) ?? [];
        group.push(file);
        grouped.set(file.messageId, group);
      }
    }
    return grouped;
  });
  /** Older servers and files without a tool call cannot identify a message. */
  readonly unassociatedFiles = computed(() => this.files().filter(file => !file.messageId));
  readonly streaming = input(false);
  readonly deciding = input(false);
  readonly markdown = input(true);
  /**
   * Whether a finished answer of the assistant that ends with a section headed "Technical details" or
   * "Technische details" shows that section closed, for the reader to open: the heading the plain
   * language level asks for. On by default; `false` shows the section as ordinary Markdown.
   */
  readonly collapseTechnicalDetails = input(true);
  /** The owner and participants of a shared conversation; empty while it is not shared. */
  readonly members = input<readonly ConversationMember[]>([]);
  /** The current user, to tell their own messages from those of others. */
  readonly currentActorId = input<string | null>(null);
  /** False when the pending approval belongs to another participant's turn. */
  readonly canDecide = input(true);
  /** Name of the participant who decides the pending approval, when it is someone else. */
  readonly decisionOwner = input<string | null>(null);
  /**
   * Who may decide each pending approval, by approval id, for example `NhAssistantStore.approvalRights`.
   * An agent thread can hold several open proposals that the subject's approvers decide. Approvals
   * without an entry use `canDecide` and `decisionOwner`. An entry with `canGiveFeedback` lets the
   * card of a rejected proposal ask what was wrong.
   */
  readonly approvalRights = input<ReadonlyMap<string, NhAssistantApprovalRight> | null>(null);
  /**
   * The answer the running turn writes, for example `NhAssistantStore.writingMessageId`. The working
   * indicator stays under that answer, also when the application's or a colleague's message arrives
   * after it during the turn. Without it, or when it names no message of `messages`, the indicator
   * shows at the end of the thread.
   */
  readonly writingMessageId = input<string | null>(null);
  /**
   * Whether people rate the assistant's answers here: the server takes ratings
   * (`AssistantStatus.messageFeedback`) and the conversation is a chat, not an agent thread. Each
   * finished answer with text then shows a thumb up and a thumb down; `conversationId` is required.
   */
  readonly messageFeedback = input(false);
  /** The ratings given or taken back in this thread since the messages were loaded, by message. */
  private readonly ratings = signal<ReadonlyMap<string, MessageFeedback | null>>(new Map());

  /**
   * Whether the message shows the rating: a finished answer of the assistant with text. An answer
   * that still streams, the summary of an agent's rules and a message that asks for an approval, an
   * answer or input are no answers to rate.
   */
  canRate(message: Message): boolean {
    if (!this.messageFeedback() || message.role !== 'assistant' || message.authorKind === 'rule' || message.canGiveFeedback === false) {
      return false;
    }

    if (this.streaming() && (message.id === this.writingMessageId() || message.id === this.messages().at(-1)?.id)) {
      return false;
    }

    return message.parts.some(part => part.type === 'text' && part.text.trim().length > 0)
      && !message.parts.some(part => part.type === 'approval' || part.type === 'question' || part.type === 'elicitation');
  }

  /**
   * The last message as it stood when no turn ran, by its id and the text it ended with. A turn shows
   * as `streaming` before its first message arrives: the answer before it is then still the last
   * message, and it is finished. While a turn runs the value stays what it was before the turn.
   */
  private readonly lastMessageBeforeTurn = linkedSignal<{ streaming: boolean; last: Message | undefined }, { id: string; text: string | null } | null>({
    source: () => ({ streaming: this.streaming(), last: this.messages().at(-1) }),
    computation: (source, previous) => {
      if (source.streaming) {
        return previous?.value ?? null;
      }

      return source.last ? { id: source.last.id, text: lastTextOf(source.last)?.text ?? null } : null;
    }
  });

  /**
   * Whether the text closes a finished answer of the assistant, so its trailing "Technical details"
   * section shows closed. The answer a turn still writes renders as ordinary Markdown and its section
   * closes once, when the turn ends: every delta replaces the answer's HTML, which would close a
   * disclosure the reader just opened, and only the end of the answer tells that the section is the
   * last one. A finished answer keeps its HTML, so a section the reader opened stays open, also when
   * the next turn starts. A person's, the application's and a rule's message never collapse.
   */
  collapsesTechnicalDetails(message: Message, part: TextPart): boolean {
    // Read on every check, so the value from before a turn is there when the turn starts.
    const beforeTurn = this.lastMessageBeforeTurn();
    if (!this.collapseTechnicalDetails() || message.role !== 'assistant' || message.authorKind === 'rule') {
      return false;
    }

    if (lastTextOf(message) !== part) {
      // More of the answer follows this text.
      return false;
    }

    if (!this.streaming()) {
      return true;
    }

    if (message.id === this.writingMessageId()) {
      return false;
    }

    if (message.id !== this.messages().at(-1)?.id) {
      return true;
    }

    // Without `writingMessageId` the turn writes the last message, unless that is the answer from
    // before the turn, unchanged: a turn that continues in the same answer changes its last text.
    return beforeTurn !== null && beforeTurn.id === message.id && beforeTurn.text === part.text;
  }

  /** The caller's rating of the message: what they did in this thread, otherwise what the server reported. */
  ratingOf(message: Message): MessageFeedback | null {
    const ratings = this.ratings();
    return ratings.has(message.id) ? ratings.get(message.id) ?? null : message.feedback ?? null;
  }

  onRated(message: Message, feedback: MessageFeedback | null): void {
    this.ratings.update(ratings => new Map(ratings).set(message.id, feedback));
  }

  /**
   * Whether the latest finished answer of the assistant offers the adjustments "Simpler", "Shorter",
   * "More detail" and "More technical" (`nh-assistant-answer-adjustments`). Off by default, so a host
   * that sets nothing sees no change. The host sends the chosen one (`answerAdjustment`).
   */
  readonly answerAdjustments = input(false);
  /**
   * Whether an adjustment can be sent now, for example `NhAssistantStore.canAdjustAnswer()`: false
   * while a turn runs, an approval or a question waits, or the conversation takes no messages. The
   * buttons then show disabled.
   */
  readonly canAdjustAnswer = input(true);
  /** The offer to make an adjustment permanent, for example `NhAssistantStore.answerAdjustmentOffer()`. */
  readonly answerAdjustmentOffer = input<NhAssistantAnswerAdjustmentOffer | null>(null);
  /**
   * The adjustment the person chose with its fixed message in their language, for example for
   * `NhAssistantStore.adjustAnswer(request.adjustment, request.text)`.
   */
  readonly answerAdjustment = output<NhAssistantAnswerAdjustmentRequest>();
  /**
   * The person's answer to the offer: `true` for `NhAssistantStore.acceptAnswerAdjustmentOffer()`,
   * `false` for `dismissAnswerAdjustmentOffer()`.
   */
  readonly answerAdjustmentOfferAnswer = output<boolean>();

  /**
   * Whether the message shows the adjustments: the last message of the thread, when it is a finished
   * answer of the assistant with text. The answer of a turn that still runs, the summary of an agent's
   * rules and an answer that waits for an approval, an answer or input show none.
   */
  canAdjust(message: Message): boolean {
    if (!this.answerAdjustments() || this.streaming() || message.role !== 'assistant' || message.authorKind === 'rule'
      || message.id !== this.messages().at(-1)?.id) {
      return false;
    }

    return message.parts.some(part => part.type === 'text' && part.text.trim().length > 0)
      && !message.parts.some(part =>
        (part.type === 'approval' || part.type === 'question' || part.type === 'elicitation') && part.status === 'pending');
  }

  /** Passes the chosen adjustment on; the buttons leave with the turn it starts, so the thread takes the focus. */
  adjustAnswer(request: NhAssistantAnswerAdjustmentRequest): void {
    this.answerAdjustment.emit(request);
    this.scroller()?.nativeElement.focus({ preventScroll: true });
  }

  /** The decision about an approval card, without the approval it belongs to. */
  readonly approvalDecision = output<ApprovalDecision>();
  /** The decision about an approval card together with its approval id. */
  readonly approvalChoice = output<NhAssistantApprovalChoice>();
  /** How the user resolves an uncertain hand-off they approved in this chat, with its approval id. */
  readonly approvalResolution = output<NhAssistantApprovalResolutionChoice>();
  /**
   * The answer the user chose for a question addressed to them, for example for
   * `NhAssistantStore.answerQuestion`. Only the addressee of a pending question gets choice buttons.
   */
  readonly questionAnswer = output<NhAssistantQuestionAnswer>();
  /**
   * The user's answer to a request for input of an MCP server whose tool their turn runs, for example
   * for `NhAssistantStore.answerElicitation`. Only the person whose turn it is gets the form or link.
   */
  readonly elicitationAnswer = output<NhAssistantElicitationReply>();
  /** The request for input the host sends an answer to now, for example `NhAssistantStore.answeringElicitationId`. */
  readonly answeringElicitationId = input<string | null>(null);
  /**
   * The question to ask again after the viewer connected an MCP server from a connection card: the
   * text of the user message the card answered. The panel sends it.
   */
  readonly retryMessage = output<string>();

  private readonly names = computed(() => new Map(this.members().map(member => [member.actorId, member.displayName])));

  /** Asks the question again that the assistant message with a connection card answered. */
  retryAfterConnect(message: Message): void {
    const messages = this.messages();
    const index = messages.findIndex(item => item.id === message.id);
    for (let position = index - 1; position >= 0; position--) {
      const candidate = messages[position];
      if (candidate.role !== 'user') {
        continue;
      }
      const text = candidate.parts.map(part => part.type === 'text' ? part.text : '').join('').trim();
      if (text.length > 0) {
        this.retryMessage.emit(text);
      }
      return;
    }
  }

  /**
   * The agent messages whose plan a later agent message of the same turn replaced: a turn that waited
   * for a person continues in a new message, which carries the plan on. Each turn shows its newest plan.
   */
  readonly supersededPlans = computed(() => nhAssistantSupersededPlans(this.messages()));

  readonly virtualThreshold = NH_ASSISTANT_VIRTUAL_SCROLL_THRESHOLD;
  readonly virtual = computed(() => this.messages().length > NH_ASSISTANT_VIRTUAL_SCROLL_THRESHOLD);
  /**
   * True while the turn runs and nothing else shows progress: before the first part and
   * between tool calls while the model decides what to do next. Streaming text and a
   * running tool group show their own progress; an approval waits for the user. With
   * `writingMessageId`, the answer it names decides, as if the messages after it were not there.
   */
  readonly working = computed(() => {
    if (!this.streaming()) {
      return false;
    }

    const messages = this.messages();
    const last = this.answerBeingWritten() ?? messages[messages.length - 1];
    if (!last || last.role === 'user' || last.role === 'application' || last.parts.length === 0) {
      return true;
    }

    const lastPart = last.parts[last.parts.length - 1];
    return lastPart.type === 'tool-call'
      && lastPart.status !== 'running'
      && lastPart.status !== 'awaiting-approval'
      && lastPart.status !== 'awaiting-answer'
      && lastPart.status !== 'awaiting-client';
  });
  /**
   * The message in whose row the working indicator shows: the answer `writingMessageId` names.
   * `null` puts the indicator at the end of the thread.
   */
  readonly workingAfterId = computed(() => this.answerBeingWritten()?.id ?? null);
  /** While a turn runs: the answer `writingMessageId` names, when `messages` holds it. */
  private readonly answerBeingWritten = computed<Message | null>(() => {
    const writingMessageId = this.writingMessageId();
    if (!this.streaming() || !writingMessageId) {
      return null;
    }

    return this.messages().find(message => message.id === writingMessageId) ?? null;
  });
  /** Whole seconds since the running turn started. */
  readonly elapsedSeconds = computed(() => {
    const startedAt = this.turnStartedAt();
    return startedAt === null ? 0 : Math.max(0, Math.floor((this.now() - startedAt) / 1000));
  });

  private readonly turnStartedAt = signal<number | null>(null);
  private readonly now = signal(Date.now());

  private readonly scroller = viewChild<ElementRef<HTMLElement>>('scroller');
  private readonly viewport = viewChild(CdkVirtualScrollViewport);

  constructor() {
    inject(DestroyRef).onDestroy(() => this.fileSubscription?.unsubscribe());
    effect(() => {
      const id = this.conversationId();
      const busy = this.streaming();
      untracked(() => {
        if (id !== this.filesConversationId) {
          this.fileSubscription?.unsubscribe();
          this.files.set([]);
          this.filesFailed.set(false);
          this.filesConversationId = id;
          this.loadFiles();
        } else if (!busy) {
          this.loadFiles();
        }
      });
    });
    nhAssistantReloadOnAgentWork(
      change => change.conversationId === this.conversationId() && change.reason !== 'feedback',
      () => this.loadFiles()
    );
    // Plans, requests for input and result cards load on first use; once the thread shows, their views
    // arrive while the browser is idle, so such a card shows at once instead of its placeholder.
    const view = inject(DOCUMENT).defaultView;
    afterNextRender(() => nhAssistantPrefetchCardViews(view));

    effect(onCleanup => {
      if (!this.streaming()) {
        this.turnStartedAt.set(null);
        return;
      }

      untracked(() => {
        const now = Date.now();
        this.now.set(now);
        if (this.turnStartedAt() === null) {
          this.turnStartedAt.set(now);
        }
      });
      const timer = setInterval(() => this.now.set(Date.now()), 1000);
      onCleanup(() => clearInterval(timer));
    });

    effect(() => {
      this.messages();
      this.files();
      this.working();
      const element = this.scrollElement();
      const pinned = !element || element.scrollHeight - element.scrollTop - element.clientHeight <= stickToBottomDistance;
      if (pinned) {
        afterNextRender(() => this.scrollToEnd(), { injector: this.injector });
      }
    });
  }

  /** Reload the conversation's files once, shared by all its message cards. */
  loadFiles(): void {
    const id = this.conversationId();
    if (!id) {
      return;
    }
    this.fileSubscription?.unsubscribe();
    this.filesFailed.set(false);
    this.fileSubscription = this.injector.get(NhAssistantApiService).getArtifacts(id).subscribe({
      next: files => this.files.set(files),
      error: () => this.filesFailed.set(true)
    });
  }

  trackMessage(_index: number, message: Message): string {
    return message.id;
  }

  /** True for a user message a trigger wrote into an agent thread. */
  isTrigger(message: Message): boolean {
    return message.role === 'user' && message.authorKind === 'trigger';
  }

  /** True for a message the application posted into the conversation. */
  isApplication(message: Message): boolean {
    return message.role === 'application';
  }

  /** True for an assistant message the agent's rules wrote without a model. */
  isRule(message: Message): boolean {
    return message.role === 'assistant' && message.authorKind === 'rule';
  }

  /** True for a user message of an author the application does not know, which its channel delivered. */
  isExternal(message: Message): boolean {
    return message.role === 'user' && message.authorKind === 'external' && !!message.externalAuthorName;
  }

  /** True for a user message written by another person in a shared conversation. */
  isOthers(message: Message): boolean {
    return message.role === 'user'
      && !this.isTrigger(message)
      && !this.isExternal(message)
      && !!message.authorActorId
      && !!this.currentActorId()
      && message.authorActorId !== this.currentActorId();
  }

  /** Whether and why the current user may decide an approval card. */
  rightFor(approval: ApprovalPart): NhAssistantApprovalRight {
    return this.approvalRights()?.get(approval.approvalId) ?? {
      canDecide: this.canDecide(),
      waitingFor: 'turn',
      decisionOwner: this.decisionOwner()
    };
  }

  choose(approval: ApprovalPart, decision: ApprovalDecision): void {
    this.approvalDecision.emit(decision);
    this.approvalChoice.emit({ approvalId: approval.approvalId, decision });
  }

  resolveApproval(approval: ApprovalPart, resolution: ApprovalResolution): void {
    this.approvalResolution.emit({ approvalId: approval.approvalId, resolution });
  }

  /** Whether the current user may answer the question: it waits and is addressed to them. */
  canAnswer(question: QuestionPart): boolean {
    const currentActorId = this.currentActorId();
    return question.status === 'pending' && !!currentActorId && question.addresseeActorId === currentActorId;
  }

  /** The name of the person a question is addressed to, or `null` when the application provides none. */
  addresseeName(question: QuestionPart): string | null {
    return this.names().get(question.addresseeActorId) ?? null;
  }

  answerQuestion(question: QuestionPart, choice: number): void {
    this.questionAnswer.emit({ questionId: question.questionId, choice });
  }

  /** Whether the current user may answer the request for input: it waits and their turn runs the tool. */
  canAnswerElicitation(elicitation: ElicitationPart): boolean {
    const currentActorId = this.currentActorId();
    return elicitation.status === 'pending' && !!currentActorId && elicitation.addresseeActorId === currentActorId;
  }

  answerElicitation(elicitation: ElicitationPart, answer: NhAssistantElicitationAnswer): void {
    this.elicitationAnswer.emit({ ...answer, elicitationId: elicitation.elicitationId });
  }

  /** Display name of another person's message, or `null` when the application provides none. */
  authorName(message: Message): string | null {
    return message.authorActorId ? this.names().get(message.authorActorId) ?? null : null;
  }

  private scrollElement(): HTMLElement | null {
    return this.viewport()?.elementRef.nativeElement ?? this.scroller()?.nativeElement ?? null;
  }

  private scrollToEnd(): void {
    const viewport = this.viewport();
    if (viewport) {
      viewport.scrollToIndex(this.messages().length - 1);
      viewport.scrollTo({ bottom: 0 });
      return;
    }

    const element = this.scroller()?.nativeElement;
    if (element) {
      element.scrollTop = element.scrollHeight;
    }
  }
}
