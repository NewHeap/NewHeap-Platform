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

## @newheap/platform-ai-chat: thumbs under the assistant's answers

On a server that reports `messageFeedback` in `GET status`, the panel shows
`nh-assistant-message-feedback` under every finished answer of a chat: a thumb up and a thumb
down, and after a thumb down an optional reason and text. `NhAssistantApiService` has
`giveMessageFeedback` and `withdrawMessageFeedback`, `Message` has `canGiveFeedback` and
`feedback`, and `nh-assistant-thread` takes `messageFeedback`. Nothing changes on other servers.

| Breaking change | Required action |
| --- | --- |
| `NhAssistantIconName` has the names `thumb-up` and `thumb-down`. | Add them to an exhaustive `Record<NhAssistantIconName, string>` of your own; `NH_ASSISTANT_ICONS` stays partial. |

## NewHeap.Platform.AspNet.Common, NewHeap.Platform.AspNet.Common.SqlServer, NewHeap.Platform.AI.AspNet.Mvc, NewHeap.Platform.AI.Chat.SqlServer, NewHeap.Platform.Events.Cap and NewHeap.Platform.DatabaseRead.Tool: patched ASP.NET Core and cryptography dependencies

These packages now require the patched Microsoft servicing versions of December 2026:
`Microsoft.AspNetCore.Mvc.NewtonsoftJson` 10.0.16 (11.0.1 on .NET 11) for CVE-2026-133292
(GHSA-ffhp-5cmr-mj35), `Microsoft.Bcl.Cryptography` 10.0.16 (11.0.1 on .NET 11) for
CVE-2026-128145 (GHSA-jhxf-6qff-p2jg), `Microsoft.Extensions.Identity.Core` 10.0.16 (11.0.1 on
.NET 11) for CVE-2026-133289 (GHSA-fq9x-gv3c-8fxr) and
`Microsoft.AspNetCore.Identity.EntityFrameworkCore` 10.0.16 for CVE-2026-136581
(GHSA-47j5-f64q-w7xc). An explicit package dependency carries the patched
`Microsoft.Bcl.Cryptography` into consuming applications instead of the vulnerable 10.0.2 that
`Microsoft.IdentityModel.Tokens` and SQL Client ask for. Upgrade the owning Common release unit;
no API or schema changes are required.

## NewHeap.Platform.Media.FileStructureStorage.SqlServer: patched SQL Client cryptography dependency

The SQL Server media provider now requires `Microsoft.Bcl.Cryptography` 10.0.16 or later
(11.0.1 on .NET 11) to address CVE-2026-128145 (GHSA-jhxf-6qff-p2jg). Upgrade the Media release
unit so the patched minimum reaches consuming applications; no API or schema changes are required.
