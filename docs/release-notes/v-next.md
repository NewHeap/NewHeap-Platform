# v-next

## NewHeap.Platform.Media.FileStructureStorage.SqlServer: patched SQL Client cryptography dependency

The SQL Server media provider now requires `Microsoft.Bcl.Cryptography` 10.0.16 or later
(11.0.1 on .NET 11) to address CVE-2026-128145 (GHSA-jhxf-6qff-p2jg). Upgrade the Media release
unit so the patched minimum reaches consuming applications; no API or schema changes are required.

## NewHeap.Platform.AspNet.Common: patched ASP.NET Core Identity dependencies

The package now requires the patched Microsoft servicing versions of December 2026:
`Microsoft.Extensions.Identity.Core` 10.0.16 (11.0.1 on .NET 11) and
`Microsoft.AspNetCore.Identity.EntityFrameworkCore` 10.0.16, for GHSA-fq9x-gv3c-8fxr and
GHSA-47j5-f64q-w7xc. Upgrade the owning Common release unit so the patched minimum reaches
consuming applications; no API or schema changes are required.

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
