import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  input,
  linkedSignal,
  output,
  signal
} from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';
import { Subscription } from 'rxjs';
import {
  MessageFeedback,
  MessageFeedbackCategory,
  MessageFeedbackRating,
  NH_ASSISTANT_MAX_MESSAGE_FEEDBACK_TEXT,
  NH_ASSISTANT_MESSAGE_FEEDBACK_CATEGORIES
} from '../../models/assistant-api.models';
import { nhAssistantErrorKeys, toNhAssistantError } from '../../internal/nh-assistant-errors';
import { NhAssistantIconComponent } from '../../internal/nh-assistant-icon.component';
import { NhAssistantTranslatePipe } from '../../internal/nh-assistant-translate.pipe';
import { NhAssistantApiService } from '../../services/nh-assistant-api.service';
import type { NhAssistantError } from '../../services/nh-assistant.store';
import { NhAssistantTokensDirective } from '../../internal/nh-assistant-tokens';

let nextId = 0;

/**
 * Lets a person say whether an assistant message of a chat helped: a thumb up or a thumb down, each
 * stored at once with `PUT conversations/{id}/messages/{messageId}/feedback`. After a thumb down it
 * asks what was wrong, with a reason from a fixed set and a text, both optional; people skip that
 * question with one action and the rating stays. Selecting the chosen thumb again takes the rating
 * back. With `initial` it shows the caller's own rating, as the conversation reports it.
 */
@Component({
  selector: 'nh-assistant-message-feedback',
  standalone: true,
  hostDirectives: [NhAssistantTokensDirective],
  imports: [TranslatePipe, NhAssistantTranslatePipe, NhAssistantIconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './nh-assistant-message-feedback.component.html',
  styleUrl: './nh-assistant-message-feedback.component.scss'
})
export class NhAssistantMessageFeedbackComponent {
  private readonly api = inject(NhAssistantApiService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  private subscription?: Subscription;

  readonly conversationId = input.required<string>();
  readonly messageId = input.required<string>();
  /** The caller's current rating of the message; `null` when they gave none. */
  readonly initial = input<MessageFeedback | null>(null);
  /** Emits the caller's rating after the server stored it, and `null` after they took it back. */
  readonly changed = output<MessageFeedback | null>();

  readonly id = `nh-assistant-message-feedback-${nextId++}`;
  readonly categories = NH_ASSISTANT_MESSAGE_FEEDBACK_CATEGORIES;
  readonly maxText = NH_ASSISTANT_MAX_MESSAGE_FEEDBACK_TEXT;

  /** A new rating when the host passes another message or another stored rating. */
  private readonly subject = computed(() => ({ messageId: this.messageId(), initial: this.initial() }));

  readonly feedback = linkedSignal<MessageFeedback | null>(() => this.subject().initial);
  readonly rating = computed(() => this.feedback()?.rating ?? null);
  readonly category = linkedSignal<MessageFeedbackCategory | null>(() => this.subject().initial?.category ?? null);
  readonly text = linkedSignal(() => this.subject().initial?.text ?? '');
  /**
   * True while the question about a thumb down is open. It follows the message alone: the host passes
   * the stored rating back as `initial`, and that must not close the question the rating just opened.
   */
  readonly asking = linkedSignal({ source: this.messageId, computation: () => false });
  readonly thanked = linkedSignal({ source: this.messageId, computation: () => false });
  readonly busy = signal(false);
  readonly error = linkedSignal<unknown, NhAssistantError | null>({ source: this.messageId, computation: () => null });
  readonly errorKeys = computed(() => nhAssistantErrorKeys(this.error()));
  readonly textLength = computed(() => this.text().length);
  readonly tooLong = computed(() => this.textLength() > this.maxText);
  readonly canSend = computed(() => !this.busy() && !this.tooLong());

  constructor() {
    inject(DestroyRef).onDestroy(() => this.subscription?.unsubscribe());
  }

  /** Stores the rating, or takes it back when it is the one already chosen. */
  rate(rating: MessageFeedbackRating): void {
    if (this.busy()) {
      return;
    }

    if (this.rating() === rating) {
      this.withdraw();
      return;
    }

    this.category.set(null);
    this.text.set('');
    this.store(rating, null, null, rating === 'down');
  }

  choose(category: MessageFeedbackCategory): void {
    this.category.set(this.category() === category ? null : category);
    this.error.set(null);
  }

  onText(event: Event): void {
    this.text.set((event.target as HTMLTextAreaElement).value);
  }

  /** Closes the question; the thumb down itself is already stored. */
  skip(): void {
    this.asking.set(false);
    this.thanked.set(true);
  }

  /** Adds the reason and the text to the thumb down. */
  send(): void {
    if (!this.canSend()) {
      return;
    }

    this.store('down', this.category(), this.text().trim() || null, false);
  }

  private store(
    rating: MessageFeedbackRating,
    category: MessageFeedbackCategory | null,
    text: string | null,
    ask: boolean
  ): void {
    this.busy.set(true);
    this.error.set(null);
    this.subscription?.unsubscribe();
    this.subscription = this.api.giveMessageFeedback(this.conversationId(), this.messageId(), rating, category, text).subscribe({
      next: stored => {
        this.busy.set(false);
        this.feedback.set(stored);
        this.asking.set(ask);
        this.thanked.set(!ask);
        this.changed.emit(stored);
        if (ask) {
          // The question opens below the last answer, where the thread ends: bring all of it into view.
          afterNextRender(() => this.host.nativeElement.scrollIntoView({ block: 'nearest' }), { injector: this.injector });
        }
      },
      error: failure => {
        this.busy.set(false);
        this.error.set(toNhAssistantError(failure));
      }
    });
  }

  private withdraw(): void {
    this.busy.set(true);
    this.error.set(null);
    this.subscription?.unsubscribe();
    this.subscription = this.api.withdrawMessageFeedback(this.conversationId(), this.messageId()).subscribe({
      next: () => {
        this.busy.set(false);
        this.feedback.set(null);
        this.category.set(null);
        this.text.set('');
        this.asking.set(false);
        this.thanked.set(false);
        this.changed.emit(null);
      },
      error: failure => {
        this.busy.set(false);
        this.error.set(toNhAssistantError(failure));
      }
    });
  }
}
