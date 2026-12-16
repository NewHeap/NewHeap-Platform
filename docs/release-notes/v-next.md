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

## NewHeap.Platform.AI.Chat, NewHeap.Platform.AI.Chat.SqlServer, NewHeap.Platform.AI.Chat.PostgreSql, NewHeap.Platform.AI.Chat.AspNet and NewHeap.Platform.AI.Scripting: working memory in rule scripts and memory schemas as data (AO-7)

- A rule script reads the working memory of its run's thread as the frozen value `memory` (`{}` before anything was
  kept, `null` for an agent without a memory) and changes it with `await updateMemory(patch)`, a JSON Merge Patch with
  the rules of `NhAssistantRuleContext.UpdateMemoryAsync`: kept only when the memory then fits the schema and stays
  within 16 KB. It answers `{ updated, memory, code?, message? }` with `assistant-memory-invalid`,
  `assistant-memory-not-configured` or `assistant-memory-conflict` when nothing was kept. The engine receives them as
  `NhAssistantRuleScriptRun.MemoryJson` and `UpdateMemory` (`NhAssistantRuleScriptMemoryUpdate`), and the catalog
  names the schema (`NhAssistantRuleScriptCatalogDto.MemorySchema`, `MemorySchemaVersion`).
- In a dry run and in a shadow run a patch is checked against the same schema and recorded with what the memory would
  become (`NhAssistantRuleScriptSubjectRunDto.MemoryPatches`, `NhAssistantRuleScriptMemoryPatchDto`,
  `NhAssistantRuleScriptMemoryOutcomes`); the script gets `assistant-rule-script-dry-run` and nothing is kept. A
  candidate in shadow reads the memory the live rules of the same run read.
- The run settings of an agent created in the administration take an optional JSON Schema of the working memory
  with a version (`NhAssistantAgentRunSettingsRequest.MemorySchema`, `MemorySchemaVersion`, shown on
  `NhAssistantAgentRunSettingsDto`): at most `NhAssistantAgentConfigurationLimits.MaxMemorySchemaLength` (8,000)
  characters, an object schema within the subset the platform enforces. Another keyword, such as `$ref`, `anyOf` or
  `pattern`, is refused with `memorySchema: invalid`, a longer schema with `memorySchema: too-long`, and the version
  is required with a schema. `null` keeps the stored schema and an empty text removes it. The schema gives the agent
  the memory `Memory<TMemory>` gives an agent in code: the model's memory functions, the continuity block, code
  rules, rule scripts and `GET threads/{id}/memory`. Memory that no longer fits it is cleared before a run reads it.
- A code rule now reads `MemoryJson` brought to the current schema version, as the model does.
- Agent packages carry the schema (`NhAssistantPackageRunSettings.MemorySchema`, `MemorySchemaVersion`), written only
  with a schema so existing hashes stay, lockable as the run settings field `memorySchema`. The agent builder's
  `builder_save_run_settings` takes `memorySchema` and `memorySchemaVersion`, its blocker `memory-schema-missing` names
  a rule script that keeps memory without a schema, and its instructions are version 4 of their asset.

| Breaking change | Required action |
|---|---|
| The `AgentRunSettingsMemorySchema` migrations add the nullable columns `MemorySchemaJson` and `MemorySchemaVersion` to `AssistantAgentRunConfiguration` on SQL Server and PostgreSQL. | Apply the assistant migrations for your provider, or keep `RunMigrations` on. |

## @newheap/platform-ai-chat: working memory in rule scripts and memory schemas as data (AO-7)

- The run settings form of `nh-assistant-admin` holds "Working memory": the JSON Schema of an agent's memory and its
  version (`AgentRunSettings.memorySchema`, `AgentRunSettingsRequest.memorySchema`, `memorySchemaVersion`,
  `NH_ASSISTANT_MAX_MEMORY_SCHEMA_LENGTH`). It checks JSON and an object schema itself, sends the schema only when it
  changed and removes it when it is emptied.
- The rule script editor shows the memory schema next to what the script sees (`RuleScriptCatalog.memorySchema`) with
  a helper that inserts reading `memory` and a call of `updateMemory`, and the record of a dry run or shadow run shows
  each patch with what the memory would become (`RuleScriptSubjectRun.memoryPatches`, `RuleScriptMemoryPatch`,
  `RuleScriptMemoryOutcome`). Agent packages carry `PackageRunSettings.memorySchema`, lockable as `memorySchema`.
- The mock API of `@newheap/platform-ai-chat/testing` checks a memory schema as the server does, takes a schema in code
  for an agent's rule scripts (`NhAssistantMockRuleScriptAgent.memorySchema`) and records each `updateMemory` a script
  names in its dry runs. English and Dutch texts.

