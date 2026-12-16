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

## NewHeap.Platform.AI.Chat, NewHeap.Platform.AI.Chat.AspNet, NewHeap.Platform.AI.Chat.SqlServer, NewHeap.Platform.AI.Chat.PostgreSql and NewHeap.Platform.AI.Scripting: limits of agent work at one place

`NhAssistantBuilder.ConfigureLimits(limits => ...)` raises the limits of agent work above today's
values, up to a hard maximum the platform enforces (`NhAssistantLimitOptions`, AO-6): the steps of one
composition or script call (`MaxToolSteps`, 64 up to 256), the length of a script (`MaxScriptLength`,
10,000 up to 40,000), the writes of one rule script run (`MaxRuleScriptWritesPerRun`, 16 up to 64), the
subjects of a dry run (`MaxDryRunSubjects`, 20 up to 100), the shadow runs kept per version
(`MaxShadowRunsKept`, 20 up to 200), the payload of a trigger or hand-off for rules
(`MaxInputPayloadCharacters`, 4,000 up to 32,000), the stored arguments and results of a tool call
(`MaxStoredJsonCharacters`, 65,536 up to 262,144) and the result of a run (`MaxRunResultCharacters`,
20,000 up to 100,000). Each has a `Default…` and a `HardMax…` constant; the former constants
(`NhAssistantToolStepLimits.MaxSteps`, `NhAiScriptLimits.HardMaxScriptLength` and `HardMaxToolCalls`,
`NhAssistantRuleScriptLimits.MaxScriptLength`, `MaxWritesPerRun`, `MaxDryRunSubjects` and
`MaxShadowRunsKept`, `NhAssistantLimits.MaxInputPayloadCharacters`, `MaxStoredJsonCharacters` and
`MaxRunResultCharacters`) keep today's values as those defaults. A value set in code outside its range,
or a script whose stored arguments would not hold it when every character is escaped, stops the host
at startup with a message that names the limit; so do a composition, a rule script ceiling
(`MaxWritesPerRun`) or script limits of `NhAiScriptingBuilder` beyond what `ConfigureLimits` allows.
`NhAiScriptLimits.Validate` and `MaxWritesPerRun` accept values up to the hard maxima.

The configuration section `NewHeap:AI:Assistant:Limits` (`NhAssistantOptions.Limits`) chooses within the
ceiling of code per installation: a configured value counts from today's value up to the value code set,
and a value outside that range counts as the nearest bound. Without `ConfigureLimits` nothing changes.
The limits are read for every piece of work they bound, so a reloaded configuration applies to the next
one; a step request or a rule script ceiling above them runs within them. The rule script DTO
(`NhAssistantRuleScriptDto.Limits`) and the run catalog (`NhAssistantRunCatalogDto.Limits`) return the
limits in effect as `NhAssistantLimitsInEffectDto`, and the rule script ceiling's `MaxWritesPerRun` reads
as the writes per run in effect.

| Breaking change | Required action |
| --- | --- |
| The `WorkLimits` migrations widen `AssistantRuleScriptVersion.Script` to 40,000, `AssistantQueuedInput.PayloadJson` to 32,000 and `AssistantRun.Result` to 100,000 characters on SQL Server and PostgreSQL. | Apply the assistant migrations before the new version starts (`RunMigrations`, or your deployment's migration step). |
| The schemas of `scripts.run` and of the agent builder's `builder_save_rule_script` and `builder_dry_run_rule_script` name the hard maxima, so their contract hashes change. | Ask the agent builder again for a rule script change whose proposal waited across the upgrade; it closes as changed. |
| `GET admin/run-catalog` and the rule script endpoints answer with the extra field `limits`. | Ignore unknown fields in a client that validates the response strictly. |

## @newheap/platform-ai-chat: limits of agent work in the administration

The administration shows the limits of agent work in effect where they matter (AO-6): the rule script
section names the longest script, the writes of one run and the subjects of a dry run, the editor
counts against the script length in effect, the dry run takes as many subjects as it allows, and the
trigger form says how large an event's payload may be when it reaches the agent's rules. The models
`RuleScript` and `RunCatalog` have the optional `limits` (`AssistantLimitsInEffect`); a server without
them reads as today's values (`NH_ASSISTANT_DEFAULT_LIMITS`). English and Dutch texts. The mock API
takes `admin.limits` (today's values for what it leaves out), returns them from the run catalog and the
rule scripts, and refuses a longer script or more dry run subjects as the server does.

| Breaking change | Required action |
| --- | --- |
| The mock API's run catalog and rule scripts answer with `limits`, as the server does. | Use `jasmine.objectContaining` or add the field in a spec that compares the whole answer. |
