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

## NewHeap.Platform.AI.Chat, NewHeap.Platform.AI.Chat.AspNet, NewHeap.Platform.AI.Chat.SqlServer and NewHeap.Platform.AI.Chat.PostgreSql: a send tool per HTTP connection (AO-15)

- `AddHttpConnections(http => http.AllowSendToolPerConnection(...))` lets an administrator give a connection a send
  tool of its own, `http.send.{id}` with the function name `http_send_{id}_v1` (`NhAssistantHttpConnections.SendToolPrefix`,
  `SendToolIdOf`, `SendExportNameOf`, `ConnectionOfSendTool`): the input of `http.send` without `connection`, the same
  external side effect with approval that never runs without approval. Its contract hash names the connection's base
  address and authentication mode, so a proposal made before a change of either sends nothing
  (`assistant-http-send-tool-unavailable`). Without the call nothing changes, and the generic `http.send` stays as it is.
- Each request of such a tool is decided on its own until an administrator drops that per connection, which only
  `NhAssistantHttpSendToolCeilingBuilder.AllowWithoutIndividualDecision()` allows; its proposals are then decided with a
  filter of the approval inbox at once. A decision reads the tool of a connection that is not offered now as the
  generic `http.send`, decided on its own. `ReadOnly()` with `AllowSendToolPerConnection` stops the host at startup.
- `NhAssistantHttpConnectionRequest.OwnSendTool` and `OwnSendToolRequiresIndividualDecision` (`null` keeps what is
  stored; a value beyond the code's ceiling is `not-allowed`), `NhAssistantHttpConnectionDto.OwnSendTool`,
  `OwnSendToolRequiresIndividualDecision` and `OwnSendToolId`, and `NhAssistantHttpConnectionSettingsDto.SendToolPerConnectionAllowed`
  and `SendToolWithoutIndividualDecisionAllowed`, also on `admin/http-connections`.
- Agents get the tools by tool selector and grant, `http.send.{id}` or `http.send.*`, which never selects the generic
  `http.send`. `AllowWrites` of a rule script's ceiling now takes a prefix ending in `.*` as tool selectors do
  (`NhAssistantRuleScriptAgentCeiling.AllowsWrite`), so `AllowWrites("http.send.*")` allows the tools of connections
  administrators add; a version still opts in to each tool by its id.

| Breaking change | Required action |
|---|---|
| The `SendToolPerConnection` migrations add the columns `OwnSendTool` and `OwnSendToolWithoutIndividualDecision` (both `false`) to `AssistantMcpServer` on SQL Server and PostgreSQL. | Apply the assistant migrations for your provider, or keep `RunMigrations` on. |
| A write in `AllowWrites` that ends in `.*` allows every tool with that prefix; it was an id that matched no tool, and `NhAssistantRuleScriptAgentCeiling.Writes` may now hold such prefixes. | Remove such a write unless it should allow those tools, and read the ceiling with `AllowsWrite(toolId)` instead of `Writes.Contains(toolId)`. |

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
