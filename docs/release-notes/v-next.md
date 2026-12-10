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

| Breaking change | Required action |
| --- | --- |
| The `PreferenceLanguageLevel` migrations add the nullable column `LanguageLevel` to `AssistantUserPreference` on SQL Server and PostgreSQL. | Apply the assistant migrations before the new version starts (`RunMigrations`, or your deployment's migration step). |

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
and validates it. No action is required.
