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

## NewHeap.Platform.AI.Chat and NewHeap.Platform.AI.Chat.AspNet: imported rule scripts arrive as candidates (AO-18)

- `UseRuleScriptsAsData(scripts => scripts.ImportAsCandidate())` makes every path that applies an agent package
  (the JSON import, the import of a folder of files and the promotion of a package-linked shadow variant) save a
  new or changed rule script, the agent's own and each skill's, as the candidate in the importing administrator's
  name, in the import's own transaction, while the live version keeps running. A new agent or skill gets the
  candidate and no live rule script. The candidate goes live through the normal flow; a switch without approval
  reads as shadow (`scriptChanged`) only once it does. Off by default: an import sets a changed rule script live as
  before.
- **An application without four eyes on rule scripts (`RequireFourEyes()`) should turn `ImportAsCandidate()` on**,
  so code nobody on the installation reviewed never goes live through an import. Under four eyes an import already
  made candidates and still does.
- The candidate replaces one that waited, as a save in the administration does. A rule script part whose package
  version already waits as the candidate is now `unchanged` and keeps that candidate (its author, shadow and dry
  runs), also under four eyes, where a repeated import used to replace it with the same script.
- The preview and the import name such a part with `NhAssistantAgentPackagePartDto.AsCandidate` (`asCandidate`,
  written only when `true`); a changed skill or trigger under `apply: shadow` carries it too. `CandidateVersion`
  stays the import's own.
- The package link counts a rule script's candidate as the package's version, as for skills and triggers, so a
  later import and `GetLinkAsync`, `GetPackageAsync` and the administration's DTOs report no local change while it
  waits. Before, every linked rule script part read as changed locally.
- `NhAssistantRuleScriptCeiling.ImportAsCandidate` and `NhAssistantRuleScriptCeilingDto.ImportAsCandidate` (the
  rule script endpoints' `ceiling.importAsCandidate`) show the choice; the agent builder's catalog names it next to
  `requireFourEyes`. No migration, no new code and no audit kind.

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
