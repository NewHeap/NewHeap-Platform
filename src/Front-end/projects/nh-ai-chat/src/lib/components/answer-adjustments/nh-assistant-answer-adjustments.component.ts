import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  effect,
  inject,
  input,
  output,
  untracked
} from '@angular/core';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { NhAssistantIconComponent } from '../../internal/nh-assistant-icon.component';
import { NhAssistantTokensDirective } from '../../internal/nh-assistant-tokens';
import {
  NH_ASSISTANT_ANSWER_ADJUSTMENTS,
  NhAssistantAnswerAdjustment,
  NhAssistantAnswerAdjustmentOffer,
  NhAssistantAnswerAdjustmentRequest
} from '../../services/nh-assistant-answer-adjustments';

let nextId = 0;

/**
 * Four quiet buttons under the assistant's latest answer: Simpler, Shorter, More detail and More
 * technical. A click emits `adjust` with a fixed message in the person's language, which the host
 * sends as the person's next message (`NhAssistantStore.adjustAnswer`), so the adjustment is an
 * ordinary turn with the person's own rights. With an `offer`, which the store makes after the second
 * use of the same adjustment, the component asks once whether to always answer like this: Yes emits
 * `offerAnswered` with `true`, No with `false`, and a stored preference is confirmed in one line.
 */
@Component({
  selector: 'nh-assistant-answer-adjustments',
  standalone: true,
  hostDirectives: [NhAssistantTokensDirective],
  imports: [TranslatePipe, NhAssistantIconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './nh-assistant-answer-adjustments.component.html',
  styleUrl: './nh-assistant-answer-adjustments.component.scss'
})
export class NhAssistantAnswerAdjustmentsComponent {
  private readonly translate = inject(TranslateService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  /** True while no message can be sent: a turn runs, an approval or a question waits, or the conversation is closed. */
  readonly disabled = input(false);
  /** The offer to make an adjustment permanent, such as `NhAssistantStore.answerAdjustmentOffer()`; `null` without one. */
  readonly offer = input<NhAssistantAnswerAdjustmentOffer | null>(null);
  /** The adjustment the person chose, with the message that asks for it. */
  readonly adjust = output<NhAssistantAnswerAdjustmentRequest>();
  /** The person's answer to the offer: `true` to always answer like this, `false` to dismiss it. */
  readonly offerAnswered = output<boolean>();

  readonly id = `nh-assistant-answer-adjustments-${nextId++}`;
  readonly adjustments = NH_ASSISTANT_ANSWER_ADJUSTMENTS;

  constructor() {
    // The confirmation replaces the buttons the person just used: keep the keyboard focus with it.
    let previous: string | null = null;
    effect(() => {
      const state = this.offer()?.state ?? null;
      const before = previous;
      previous = state;
      if (state === 'saved' && before === 'saving') {
        untracked(() => afterNextRender(
          () => this.host.nativeElement.querySelector<HTMLElement>('.confirmation')?.focus({ preventScroll: true }),
          { injector: this.injector }));
      }
    });
  }

  choose(adjustment: NhAssistantAnswerAdjustment): void {
    if (this.disabled()) {
      return;
    }

    this.adjust.emit({
      adjustment,
      text: this.translate.instant(`nh-assistant.answer-adjustments.messages.${adjustment}`)
    });
  }
}
