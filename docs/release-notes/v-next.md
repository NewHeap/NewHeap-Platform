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

## @newheap/platform-ai-chat: a send tool per HTTP connection in the administration (AO-15)

- Where `GET admin/http-connections/settings` says the code allows it (`sendToolPerConnectionAllowed`,
  `sendToolWithoutIndividualDecisionAllowed`), the connection editor shows "Send tool of its own" with the tool's id and
  "Decide each request on its own"; beyond the ceiling it shows neither and sends neither, so the stored settings stay.
  The list shows the tool's id and when its requests are decided together.
- `HttpConnection.ownSendTool`, `ownSendToolRequiresIndividualDecision` and `ownSendToolId`, `HttpConnectionInput.ownSendTool`
  and `ownSendToolRequiresIndividualDecision`, `HttpConnectionSettings.sendToolPerConnectionAllowed` and
  `sendToolWithoutIndividualDecisionAllowed`, the constant `NH_ASSISTANT_HTTP_SEND_TOOL_PREFIX`, and the code
  `assistant-http-send-tool-unavailable` in `NH_ASSISTANT_SERVER_ERROR_CODES`, with English and Dutch texts.
- The mock API keeps both settings, refuses them beyond the scenario's settings with `not-allowed` and answers
  `ownSendToolId` as the server does.

## @newheap/platform-ai-chat: where a typed result did not fit in the run result (AO-16)

`nh-assistant-run-result` shows where a failed run's typed result did not fit its skill's result schema
(`AgentRunResult.resultProblem`, content-free with the place first) as text next to why the run stopped, in English
and Dutch. The mock API returns it for a seeded run (`NhAssistantMockRun.resultProblem`).

| Breaking change | Required action |
| --- | --- |
| The mock API's `GET runs/{id}` answers with `resultProblem`. | Use `jasmine.objectContaining` or add the field in a spec that compares the whole answer. |

## @newheap/platform-ai-chat: the floor of the limits in the administration (AO-14)

`AssistantLimitsInEffect` has the optional `floor` (`AssistantLimitFloor`), today's values as the server
returns them; a server without it reads as `NH_ASSISTANT_DEFAULT_LIMITS`. When the server raised the
longest script, the writes of one run or the dry run subjects, the rule script section of
`nh-assistant-admin` says so and names what every installation allows, since a script beyond that may not
work where an agent package goes. The codes `assistant-trigger-payload-too-large` and
`assistant-handoff-payload-too-large` have texts in English and Dutch. The mock API returns the floor with
the limits.

| Breaking change | Required action |
| --- | --- |
| The mock API's run catalog and rule scripts answer `limits` with `floor`. | Use `jasmine.objectContaining` or add the field in a spec that compares the whole answer. |

## @newheap/platform-ai-chat: the channel of a message, external authors and context messages (EC-3, EC-6, EC-7)

The thread shows a small "via <channel name>" label on a user message that came through a channel the
application named, the name of an author the application does not know with a Guest tag (`authorKind`
`external`, `externalAuthorName`), and a tag on a message that did not address the assistant (`isContext`), in
English and Dutch. `Message` has `channel`, `channelName`, `externalAuthorName` and `isContext`, and the new
failure codes have texts.

| Breaking change | Required action |
| --- | --- |
| `MessageAuthorKind` has the value `external`. | Handle `external` where code switches over the author kind exhaustively. |
