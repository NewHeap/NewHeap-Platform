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

## @newheap/platform-ai-chat: imported rule scripts arrive as candidates (AO-18)

- The import dialog of `nh-assistant-admin` labels rule script parts ("Rule script", "Rule script of skill …")
  and says per part that arrives as a candidate "Will be saved as a candidate" in the check, "Saved as a candidate"
  after the import and "Waits as a candidate" for an unchanged rule script whose candidate already is the package's
  version, with the hint that the live version keeps running, in English and Dutch.
- `AgentPackagePart.asCandidate`, `RuleScriptCeiling.importAsCandidate` (the rule script section names it),
  `PackageAgent.ruleScripts` with `PackageRuleScript`, the part kind `ruleScript` and its lockable fields
  `NH_ASSISTANT_PACKAGE_LOCK_FIELDS.ruleScript` (`script`, `writes`).
- The mock API reads and writes rule scripts in packages with the server's rules, from the scenario's
  `admin.ruleScripts.importAsCandidate` (`NhAssistantMockRuleScriptCeiling.importAsCandidate`) and four eyes.

| Breaking change | Required action |
| --- | --- |
| `AgentPackagePartKind` has the member `ruleScript`. | Add the case to a `Record<AgentPackagePartKind, …>` or an exhaustive `switch` over it. |

## @newheap/platform-ai-chat: a rights check when a switch goes live (AO-19)

- The error code `assistant-without-approval-not-approver` with an English and Dutch message that explains the
  refusal; the switch's change form on the agent's Rollout and next to the numbers says, for a step to shadow or live,
  that only a person who may approve the tool themselves can take it.
- The mock API refuses the tools a scenario names in `admin.withoutApproval.notApproverOf` as the server does: `403`
  for shadow, live and a new maximum while live; switching off and lowering stay open.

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

## @newheap/platform-ai-chat: the host source of HTTP connections (AO-24)

- `HttpConnectionSettings.hostSource` says whether the application allows hosts its own data names; the HTTP
  connections section then no longer warns about an empty list of allowed hosts, and the editor says that such hosts
  are checked at every request, in English and Dutch.
- The mock API's `admin.httpConnections.sourceHosts` stands for the hosts of such a source: they are allowed next to
  the settings' hosts, and the settings say `hostSource: true`.
