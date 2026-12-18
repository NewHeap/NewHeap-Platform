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

## NewHeap.Platform.AI.Chat and NewHeap.Platform.AI.Chat.AspNet: private networks blocked for HTTP connections (AO-17)

- HTTP connections block private networks (10/8, 172.16/12, 192.168/16, 100.64/10 and IPv6 unique local addresses)
  by a switch of their own, `NewHeap:AI:Assistant:HttpConnections:BlockPrivateNetworks`
  (`NhAssistantHttpConnectionOptions.BlockPrivateNetworks`), `true` unless configured otherwise. It is checked when the
  connection is made, on every address the DNS lookup returned, so a public name that resolves inward, or later
  changes its answer, is refused too. `NewHeap:AI:Assistant:Mcp:BlockPrivateNetworks` now governs MCP servers only.
- Code names the few private hosts an application really needs, exactly (a host name or IP address, never a
  pattern): `AddHttpConnections(http => http.AllowPrivateHosts("billing.internal"))`. That list is the ceiling:
  `NewHeap:AI:Assistant:HttpConnections:AllowedPrivateHosts` can only shorten it, the host must still be an allowed
  host, and the allowed hosts never lift the block. Loopback stays under the loopback rule, and link-local addresses
  and cloud metadata hosts stay refused under every setting.
- A request refused for a private network fails with the new code `assistant-http-private-network-blocked` (400 in
  the status table), for the tools and a connection's test, which records it as its last test and audits it as
  `AdminHttpConnectionTested`. `NhAssistantHttpConnectionSettingsDto.PrivateNetworksBlocked` and
  `AllowedPrivateHosts` (also on `GET admin/http-connections/settings`) say what applies.

| Breaking change | Required action |
|---|---|
| HTTP connections (since 41.3.0) refuse a host that resolves into a private network by default, whatever `Mcp:BlockPrivateNetworks` says. | Name each private host an HTTP connection must reach with `AddHttpConnections(http => http.AllowPrivateHosts("billing.internal"))`, or set `NewHeap:AI:Assistant:HttpConnections:BlockPrivateNetworks` to `false` explicitly. |
| A request refused for its private network fails with `assistant-http-private-network-blocked` instead of `assistant-http-host-blocked`. | Handle the new code where you matched `assistant-http-host-blocked` for a private address. |

## @newheap/platform-ai-chat: private networks of HTTP connections (AO-17)

- `HttpConnectionSettings.privateNetworksBlocked` and `allowedPrivateHosts` say whether a host in a private network
  is refused and which private hosts the application's code still allows; the HTTP connection editor shows it under
  the base address. An older server leaves both out, and the editor then says nothing.
- `assistant-http-private-network-blocked` is in `NH_ASSISTANT_SERVER_ERROR_CODES` with English and Dutch texts, so a
  test the server refused for a private network shows why.
- The mock API's `admin.httpConnections` blocks private networks by default: a test of a connection on a private
  IPv4 address the scenario's `allowedPrivateHosts` does not name answers `assistant-http-private-network-blocked`.

| Breaking change | Required action |
|---|---|
| The mock API's test of a connection on a private IPv4 address answers `assistant-http-private-network-blocked` unless the scenario allows it. | Set `privateNetworksBlocked: false` or `allowedPrivateHosts` in the scenario's `admin.httpConnections.settings`, or give the connection a `testOutcomes` entry. |

## NewHeap.Platform.AI.Chat.AspNet: the HTTP tool catalog follows changed bounds (AO-26)

- Fix: the descriptors of `http.get`, `http.send` and the send tools of single connections (`http.send.{id}`) read
  their bounds from the options in effect instead of keeping the values of their first use: a reloaded
  configuration that changes `NewHeap:AI:Assistant:HttpConnections:RequestTimeout`, `MaxResponseBytes` or
  `MaxRequestBytes` gives the next listing and turn the new timeout, result limit and input limit. The send tools of
  single connections are rebuilt at the next listing, without waiting for the check interval. The bounds are part of
  no contract or attestation hash, so no contract, proposal or switch changes.

## NewHeap.Platform.AI.Chat.AspNet: a host source for HTTP connections, read per call (AO-24)

- `INhAssistantHttpConnectionHostSource` lets the hosts of HTTP connections come from the application's own data:
  register it with `AddHttpConnections(http => http.UseHostSource<THostSource>())` (scoped) or as a scoped service
  of your own; several sources add up. The platform asks it on every call that checks a host, when a connection is
  saved or tested and for every request of the tools, so no post-configure, change token or poller is needed.
- Its hosts (names or `*.` patterns) are added to `NewHeap:AI:Assistant:HttpConnections:AllowedHosts`; they never lift
  the block of private networks (AO-17), and every other host rule applies to them.
- `NhAssistantHttpConnectionSettingsDto.HostSource` (also on `GET admin/http-connections/settings`) says whether a host
  source is registered.

## @newheap/platform-ai-chat: the host source of HTTP connections (AO-24)

- `HttpConnectionSettings.hostSource` says whether the application allows hosts its own data names; the HTTP
  connections section then no longer warns about an empty list of allowed hosts, and the editor says that such hosts
  are checked at every request, in English and Dutch.
- The mock API's `admin.httpConnections.sourceHosts` stands for the hosts of such a source: they are allowed next to
  the settings' hosts, and the settings say `hostSource: true`.
