# v-next

## NewHeap.Platform.Media.FileStructureStorage.SqlServer: patched SQL Client cryptography dependency

The SQL Server media provider now requires `Microsoft.Bcl.Cryptography` 10.0.16 or later
(11.0.1 on .NET 11) to address CVE-2026-128145 (GHSA-jhxf-6qff-p2jg). Upgrade the Media release
unit so the patched minimum reaches consuming applications; no API or schema changes are required.

## NewHeap.Platform.Common, NewHeap.Platform.AspNet.Common, NewHeap.Platform.AspNet.Common.SqlServer, NewHeap.Platform.AspNet.Common.PostgreSql, NewHeap.Platform.AI.Chat, NewHeap.Platform.AI.Chat.SqlServer, NewHeap.Platform.AI.Chat.PostgreSql, NewHeap.Platform.Events.Cap and NewHeap.Platform.DatabaseRead.Tool: December 2026 servicing versions of the Microsoft dependencies

The packages of the Common release unit now require the Microsoft servicing versions of December
2026 of the framework-aligned packages they reference: `Microsoft.Extensions.*`,
`Microsoft.AspNetCore.*`, `Microsoft.EntityFrameworkCore.*`, `System.Text.Json` and the like at
10.0.16 (11.0.1 on .NET 11). They address CVE-2026-133289 (GHSA-fq9x-gv3c-8fxr) and
CVE-2026-136581 (GHSA-47j5-f64q-w7xc), denial of service in ASP.NET Core. The patched packages ask
for newer versions of three others, which moved with them: `Microsoft.OpenApi` 2.13.0 (3.11.0 on
.NET 11, as before), `Microsoft.Data.SqlClient` 6.1.8 and `Azure.Identity` 1.17.1. No API or schema
changes. Run the application on the patched ASP.NET Core runtime as well; the packages alone do not
patch a shared runtime.

| Breaking change | Required action |
| --- | --- |
| The framework-aligned Microsoft and System dependencies require 10.0.16 (11.0.1 on .NET 11), `Microsoft.OpenApi` 2.13.0, `Microsoft.Data.SqlClient` 6.1.8 and `Azure.Identity` 1.17.1. | Raise your own central versions of these packages to at least these; a lower pin fails the restore with a package downgrade (`NU1109` or `NU1605`). |

## NewHeap.Platform.Media.Core, NewHeap.Platform.Media.FileStructureStorage.SqlServer, NewHeap.Platform.Media.FileStructureStorage.PostgreSql, NewHeap.Platform.Media.MediaStorage.FileSystem and NewHeap.Platform.Media.MediaStorage.S3Bucket: December 2026 servicing versions of the Microsoft dependencies

The Media packages now require the Microsoft servicing versions of December 2026 of the
framework-aligned packages they reference (`Microsoft.Extensions.*` and
`Microsoft.EntityFrameworkCore.*` at 10.0.16), and the SQL Server provider `Microsoft.Data.SqlClient`
6.1.8 through EF Core. No API or schema changes.

| Breaking change | Required action |
| --- | --- |
| The framework-aligned Microsoft dependencies require 10.0.16 and `Microsoft.Data.SqlClient` 6.1.8. | Raise your own central versions of these packages to at least these; a lower pin fails the restore with a package downgrade (`NU1109` or `NU1605`). |

## NewHeap.Platform.AspNet.Proxy.Sqlite: December 2026 servicing version of Microsoft.Data.Sqlite

The package now requires `Microsoft.Data.Sqlite` 10.0.16 (11.0.1 on .NET 11). No API or schema
changes.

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
