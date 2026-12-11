# v-next

## NewHeap.Platform.AI.Chat, NewHeap.Platform.AI.Chat.AspNet, NewHeap.Platform.AI.Chat.SqlServer and NewHeap.Platform.AI.Chat.PostgreSql: people rate the assistant's answers

With `NewHeap:AI:Assistant:MessageFeedback` on (`NhAssistantOptions.MessageFeedback`, off by
default), the owner and the participants of a chat say whether an answer of the assistant helped:
`PUT conversations/{id}/messages/{messageId}/feedback` stores `up` or `down`, with `down`
optionally a reason and a text, and `DELETE` takes it back. Each person keeps one rating per
answer and reads only their own in `GET conversations/{id}`. `AddMessageFeedbackSink` forwards
each rating to the application's analytics, and the audit sink receives
`MessageFeedbackGiven` and `MessageFeedbackWithdrawn` without the text. Agent threads keep their
proposal feedback.

| Breaking change | Required action |
| --- | --- |
| The `MessageFeedback` migrations add the table `AssistantMessageFeedback` on SQL Server and PostgreSQL. | Apply the assistant migrations before the new version starts (`RunMigrations`, or your deployment's migration step). |
| `NhAssistantAuditEventKind` has the values `MessageFeedbackGiven` and `MessageFeedbackWithdrawn`. | Handle or ignore them in an `INhAssistantBusinessAuditSink` that switches over every kind. |

## NewHeap.Platform.AI.Chat, NewHeap.Platform.AI.Chat.AspNet, NewHeap.Platform.AI.Chat.SqlServer and NewHeap.Platform.AI.Chat.PostgreSql: answers at the person's own language level

`GET` and `PUT preferences` have the optional `languageLevel`: `plain`, `professional` or
`technical` (`NhAssistantLanguageLevels`). A chosen level adds one fixed English or Dutch line to
the user's preferences in the prompt; `plain` asks for everyday words and puts unavoidable
technical details last under the heading "Technical details". There is no library default: a
person without a level keeps the prompt, the preferences hash and the prompt version they had, and
a request without `languageLevel` stores none. Another value answers `400 assistant-validation`
with `languageLevel: invalid`.

An application sets default preferences with `UseDefaultPreferences`, and administrators edit them
with `GET` and `PUT admin/default-preferences` and `expectedVersion`. A person gets their own
preferences once they saved any, otherwise the application's defaults, otherwise the library's; a
person who saved preferences without a language level follows the default level. `GET preferences`
returns the values that apply and adds `chosen`, `languageLevelChosen` and `applicationDefaults`.
An application without defaults keeps its prompts.

| Breaking change | Required action |
| --- | --- |
| The `PreferenceLanguageLevel` migrations add the nullable column `LanguageLevel` to `AssistantUserPreference` on SQL Server and PostgreSQL. | Apply the assistant migrations before the new version starts (`RunMigrations`, or your deployment's migration step). |
| The `DefaultPreferences` migrations add the table `AssistantDefaultPreference` on SQL Server and PostgreSQL. | Apply the assistant migrations before the new version starts. |
| `NhAssistantAuditEventKind` has the value `AdminDefaultPreferencesUpdated`. | Handle or ignore it in an `INhAssistantBusinessAuditSink` that switches over every kind. |
| `GET` and `PUT preferences` answer with the extra fields `chosen` and `languageLevelChosen`, and `applicationDefaults` once the application has defaults. | Ignore unknown fields in a client that validates the response strictly. |

## @newheap/platform-ai-chat: thumbs under the assistant's answers

On a server that reports `messageFeedback` in `GET status`, the panel shows
`nh-assistant-message-feedback` under every finished answer of a chat: a thumb up and a thumb
down, and after a thumb down an optional reason and text. `NhAssistantApiService` has
`giveMessageFeedback` and `withdrawMessageFeedback`, `Message` has `canGiveFeedback` and
`feedback`, and `nh-assistant-thread` takes `messageFeedback`. Nothing changes on other servers.

| Breaking change | Required action |
| --- | --- |
| `NhAssistantIconName` has the names `thumb-up` and `thumb-down`. | Add them to an exhaustive `Record<NhAssistantIconName, string>` of your own; `NH_ASSISTANT_ICONS` stays partial. |

## @newheap/platform-ai-chat: answers at the person's own language level

`nh-assistant-preferences` offers a language level: plain, professional or technical, each with a
description and an example answer, and none selected until the person chooses.
`AssistantPreferences` has the optional `languageLevel` (`AssistantLanguageLevel`, listed in
`NH_ASSISTANT_LANGUAGE_LEVELS`); a request without it stores none, as before. The mock API stores
and validates it.

Administrators edit the application's default preferences in
`nh-assistant-admin-default-preferences`, which `nh-assistant-admin` shows below the application
context (`NhAssistantAdminApiService.getDefaultPreferences` and `updateDefaultPreferences`).
`nh-assistant-preferences` shows the defaults until the person chooses and marks the choices that
are the application's default; `AssistantPreferences` has the optional `chosen`,
`languageLevelChosen` and `applicationDefaults`. The mock API takes `admin.defaultPreferences`.

With `[answerAdjustments]="true"` on `nh-assistant-panel` (off by default), the latest finished
answer of a chat shows `nh-assistant-answer-adjustments`: Simpler, Shorter, More detail and More
technical. A click sends a fixed message in the person's language through
`NhAssistantStore.adjustAnswer`, an ordinary turn. After the second use of the same adjustment the
panel asks once "Always answer like this?" and, on Yes, saves the matching preference one step
further. `nh-assistant-thread` takes `answerAdjustments`, `canAdjustAnswer` and
`answerAdjustmentOffer` and emits `answerAdjustment` and `answerAdjustmentOfferAnswer`.

A finished answer of the assistant that ends with a section headed "Technical details" or
"Technische details" shows that section as a closed disclosure: a Markdown heading of any level or
that text alone in bold, in any case and with at most one colon, with text before and after it.
The answer a turn still writes reads as ordinary Markdown and its section closes once, when the
turn ends; a section the reader opened stays open. The renderer writes the `<details>` element
itself around separately sanitized parts; the allowed tags of model text are unchanged.

| Breaking change | Required action |
| --- | --- |
| The mock API's `GET preferences` answers with `chosen` and `languageLevelChosen`, as the server does. | Use `jasmine.objectContaining` or add the two fields in a spec that compares the whole answer. |
| A finished answer of the assistant that ends with a section headed "Technical details" or "Technische details" shows that section closed. | Set `[collapseTechnicalDetails]="false"` on `nh-assistant-panel` or `nh-assistant-thread` to show it as ordinary Markdown. |
