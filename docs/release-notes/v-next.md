# v-next

## NewHeap.Platform.Media.FileStructureStorage.SqlServer: patched SQL Client cryptography dependency

The SQL Server media provider now requires `Microsoft.Bcl.Cryptography` 10.0.16 or later
(11.0.1 on .NET 11) to address CVE-2026-128145 (GHSA-jhxf-6qff-p2jg). Upgrade the Media release
unit so the patched minimum reaches consuming applications; no API or schema changes are required.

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
