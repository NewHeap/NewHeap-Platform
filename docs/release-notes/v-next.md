# v-next

## NewHeap.Platform.AI.Chat, NewHeap.Platform.AI.Chat.AspNet and NewHeap.Platform.AI.Mcp: larger results from connected MCP servers

`NhAssistantMcpOptions.MaxToolResultBytes` (`NewHeap:AI:Assistant:Mcp:MaxToolResultBytes`, 64 KiB by
default as before, from 64 KiB to 16 MiB, checked when the host starts) is how large a result of a
read-only tool of a connected server may be. Until now that was always 64 KiB, and a larger result failed
its call with `ai-tool-result-too-large`. The size is that of the whole result as JSON, where a structured
answer usually counts twice, as structure and as text. A tool that changes something keeps 64 KiB, so the
contract its approvals and its use without approval are bound to stays the same.

Every call of an imported MCP tool now tells the server that limit, as the number
`com.newheap/max-result-bytes` (`NhAiMcpRequestMetadata.MaxResultBytesKey`) in the request's `_meta`, with an
invocation binder and without one. A server that knows the key can answer with what fits, such as a
shorter page, instead of having its whole answer refused. The key names nobody and grants nothing.

No action is required. Raise `MaxToolResultBytes` for servers with long texts, no further than one model call of
the profiles in use may read. A changed limit changes the contract hash of the read-only tools, not their
input schema, so they stay enabled.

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
