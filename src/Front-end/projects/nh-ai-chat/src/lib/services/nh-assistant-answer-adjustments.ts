import {
  AssistantLanguageLevel,
  AssistantPreferences,
  AssistantResponseLength,
  NH_ASSISTANT_LANGUAGE_LEVELS
} from '../models/assistant-admin.models';

/**
 * A quick change a person asks of the assistant's last answer: say it simpler, shorter, with more
 * detail or more technically. Each is an ordinary message of the person, sent in their own name.
 */
export type NhAssistantAnswerAdjustment = 'simpler' | 'shorter' | 'more-detail' | 'more-technical';

/** The adjustments in the order the thread shows them. */
export const NH_ASSISTANT_ANSWER_ADJUSTMENTS: readonly NhAssistantAnswerAdjustment[] = ['simpler', 'shorter', 'more-detail', 'more-technical'];

/** An adjustment with the message that asks for it, in the person's language. */
export interface NhAssistantAnswerAdjustmentRequest {
  readonly adjustment: NhAssistantAnswerAdjustment;
  /** The fixed, translated message the thread sends as the person's next message. */
  readonly text: string;
}

/**
 * The offer to make an adjustment permanent, which follows the second use of the same adjustment:
 * `offered` waits for Yes or No, `saving` stores the preference, `saved` confirms it in one line and
 * `failed` says that it could not be stored and offers again.
 */
export interface NhAssistantAnswerAdjustmentOffer {
  readonly adjustment: NhAssistantAnswerAdjustment;
  readonly state: 'offered' | 'saving' | 'saved' | 'failed';
}

const responseLengths: readonly AssistantResponseLength[] = ['short', 'normal', 'long'];

/**
 * The preferences that make an adjustment permanent: one step from what applies to the person now.
 * `simpler` moves the language level one step towards `plain` and `more-technical` one step towards
 * `technical`; a person without a level goes to `plain` or `technical` at once. `shorter` and
 * `more-detail` move the answer length one step. Returns `null` when there is no step left, such as
 * `simpler` at `plain`. The result is a request for `NhAssistantApiService.updatePreferences`: it holds
 * the person's other preferences as they apply now and leaves out a language level that is the
 * application's default rather than the person's own choice.
 */
export function nhAssistantAdjustedPreferences(
  current: AssistantPreferences,
  adjustment: NhAssistantAnswerAdjustment
): AssistantPreferences | null {
  const level = current.languageLevel ?? null;
  let languageLevel: AssistantLanguageLevel | null = current.languageLevelChosen === false ? null : level;
  let responseLength = current.responseLength;

  if (adjustment === 'simpler' || adjustment === 'more-technical') {
    const next = nextLanguageLevel(level, adjustment === 'simpler' ? -1 : 1);
    if (next === null) {
      return null;
    }
    languageLevel = next;
  } else {
    const index = responseLengths.indexOf(responseLength) + (adjustment === 'shorter' ? -1 : 1);
    if (index < 0 || index >= responseLengths.length) {
      return null;
    }
    responseLength = responseLengths[index];
  }

  return {
    style: current.style,
    addressForm: current.addressForm,
    responseLength,
    customInstructions: current.customInstructions ?? null,
    ...(languageLevel ? { languageLevel } : {})
  };
}

/** One step from a level, or from no level straight to the end the person asks for; `null` at that end. */
function nextLanguageLevel(level: AssistantLanguageLevel | null, direction: -1 | 1): AssistantLanguageLevel | null {
  if (level === null) {
    return direction < 0 ? 'plain' : 'technical';
  }

  const index = NH_ASSISTANT_LANGUAGE_LEVELS.indexOf(level) + direction;
  return index < 0 || index >= NH_ASSISTANT_LANGUAGE_LEVELS.length ? null : NH_ASSISTANT_LANGUAGE_LEVELS[index];
}
