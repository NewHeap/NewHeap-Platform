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

## @newheap/platform-ai-chat: host-own metadata stays out of an agent package (AO-28)

- `AgentMetadataEntry.hostOwn`, `AgentMetadata.hostOwn` and `AgentPackagePart.hostOwn`, and the warning code
  `host-own-metadata` of `AgentPackageWarningCode`.
- The export dialog offers no lock for a value that stays on this host and names such values under "Stays on this
  host"; the import dialog shows such a part as "This host's own", kept as the host has it, without the choice to take
  the package's version, in English and Dutch.
- The mock API's `NhAssistantMockAgentMetadataEntry.hostOwn` plays the server's rules in export, read and import.

## @newheap/platform-ai-chat: an existing agent joins a package explicitly (AO-27)

- `AgentPackageImportOptions.join` and `AgentPackagePart.joinsPackage`.
- The import dialog offers "Let the existing agent join the package" for an agent the host made here outside every
  package and sends it as `join` instead of a `relink` of the whole agent, and shows "Joins the package" for every
  agent the check marks so, in English and Dutch. The options it sends now always carry `join` (`null` without one).
- The mock API plays `join` with the server's rules (`join: invalid`, `joinsPackage`).

| Breaking change | Required action |
| --- | --- |
| The import dialog sends `join` instead of a `relink` of the whole agent to let an existing agent join a package. | Update the server with the library; a host on an older server ignores `join` and still refuses such an agent with `assistant-agent-exists`. |

## @newheap/platform-ai-chat: the layer that lowered running without approval (AO-24)

- `WithoutApprovalSetting.loweredBy` (`WithoutApprovalSettingLayer`: `code`, `configuration` or the name of the
  application's source). An agent's Rollout and "Ran on its own" say next to the setting what lowered it ("Lowered by
  the application's code", "… this installation's configuration", "… the application's own setting {name}"), in
  English and Dutch.
- The mock API takes `withoutApproval.setting.loweredBy` (`configuration` by default below `allowed`) and answers the
  refusal `assistant-without-approval-setting` with `errors.loweredBy`, as the server does.

## @newheap/platform-ai-chat: the history of the switches in "Ran on its own" (AO-30)

- "Ran on its own" shows "Changes of the switches": per version what it did ("Went live", "Raised to shadow",
  "Lowered", "Fell back to shadow", "Changed"), from which mode to which, the version, by whom and when, a new daily
  maximum, the platform's reason and the reason given, each opening its switch on the agent's Rollout, in English and
  Dutch.
- `WithoutApprovalReport.changes` and `changesTruncated` with `WithoutApprovalSwitchChange`,
  `WithoutApprovalChangeKind` and `NH_ASSISTANT_WITHOUT_APPROVAL_REPORT_MAX_CHANGES`; the mock API's example carries a
  history of both switches, narrowed by the filters as on the server, or the scenario's
  `withoutApproval.report.changes`.

## @newheap/platform-ai-chat: a public base address for webhook triggers (AO-25)

- The webhook trigger in the run configuration, "Schedule" and the package import dialog show the server's full
  address when it has one (`DataTriggerWebhook.address`, `WebhookTriggerSecret.address`, `ScheduleTrigger.webhookAddress`,
  `AgentPackagePart.webhookAddress`), and otherwise keep building it from the administration's own API base. The
  import dialog names it per webhook trigger part ("The calling system posts to", in English and Dutch).
- The mock API takes `admin.publicBaseUrl` and names every webhook trigger's address below it, as the server does.

## @newheap/platform-ai-chat: the administration's location opens a new agent and the agent builder (AO-31)

- `NhAssistantAdminLocation.newAgent` (`NhAssistantNewAgentView`: `form` for "New agent", `with-help` for "New agent with
  help") opens those views from a host's location, such as a link or the application's own button, without pressing the
  administration's buttons; `nh-assistant-admin-agents` takes it as `newAgent`. `nhAssistantNewAgentView` reads it from a
  URL parameter and `NH_ASSISTANT_NEW_AGENT_VIEWS` lists the views.
- `locationChange` of `nh-assistant-admin` and `navigated` of `nh-assistant-admin-agents` name `newAgent` only while
  such a view is open, so a host that does not keep it reports exactly the same locations as before; a location
  without it closes the view, as the browser's back button does.
- "New agent with help" opened by a location where the application has no agent builder says so ("The agent builder is
  not switched on in this application", in English and Dutch) instead of a chat.
