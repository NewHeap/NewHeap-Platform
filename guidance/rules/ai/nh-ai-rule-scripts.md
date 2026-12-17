---
id: nh-ai-rule-scripts
title: "Let administrators write an agent's rules as a script stored as data"
area: backend
reference: ai-scripting
summary: "Set the ceiling of rule scripts in code, let a live version replace a code rule without a model, opt writes in per version within the ceiling, dry-run versions and go live with the administration policy and optional four eyes, let rule scripts of agent packages arrive as candidates; administrators write, check, dry-run, compare and set versions live in the rule script section of the agent's Build tab in nh-assistant-admin."
sample-cases: ["SPM-393", "SPM-395", "SPM-412", "SPM-408", "SPM-409", "SPM-418", "SPM-428"]
public-symbols: ["UseRuleScriptsAsData", "NhAssistantRuleScriptCeiling", "NhAssistantRuleScriptAgentCeiling", "NhAssistantRuleScriptCeilingBuilder", "ImportAsCandidate", "NhAssistantRuleScriptAgentCeilingBuilder", "NhAssistantRuleScriptLimits", "NhAssistantRuleScriptStatuses", "NhAssistantRuleScriptAuthor", "INhAssistantRuleScriptEngine", "NhAssistantRuleScriptMode", "NhAssistantRuleScriptRun", "NhAssistantRuleScriptProblem", "NhAssistantRuleScriptEndKind", "NhAssistantRuleScriptEnd", "NhAssistantRuleScriptCall", "NhAssistantRuleScriptOutcome", "NhAssistantRuleScriptDeclarations", "NhAssistantRuleScriptToolSignature", "NhAssistantRuleScriptTool", "NhAssistantRuleScriptCallInput", "INhAssistantRuleScripts", "NhAssistantRuleScriptCodes", "NhAssistantRuleScriptWouldOutcomes", "NhAssistantRuleScriptDto", "NhAssistantRuleScriptCeilingDto", "NhAssistantRuleScriptVersionDto", "NhAssistantRuleScriptSaveRequest", "NhAssistantRuleScriptChangeRequest", "NhAssistantRuleScriptShadowRequest", "NhAssistantRuleScriptDryRunRequest", "NhAssistantRuleScriptSubjectDto", "NhAssistantRuleScriptLiveDto", "NhAssistantRuleScriptCheckDto", "NhAssistantRuleScriptCatalogDto", "NhAssistantRuleScriptToolDto", "NhAssistantRuleScriptRunRecordDto", "NhAssistantRuleScriptSubjectRunDto", "NhAssistantRuleScriptEndDto", "NhAssistantRuleScriptCallDto", "NhAssistantRuleScriptWriteDto", "NhAssistantRuleScriptProposalDto", "NhAssistantRuleScriptAlertDto", "NhAssistantRuleScriptAlertKeyDto", "NhAssistantRuleScriptComparisonDto", "NhAssistantRuleScriptLineDto", "NhAssistantRuleScriptCheckRequest", "NhAssistantRuleScriptMemoryUpdate", "NhAssistantRuleScriptMemoryPatchDto", "NhAssistantRuleScriptMemoryOutcomes", "MaxMemorySchemaLength", "RuleScriptMemoryPatch", "RuleScriptMemoryOutcome", "NH_ASSISTANT_MAX_MEMORY_SCHEMA_LENGTH", "AssistantRuleScript", "AssistantRuleScriptVersion", "AssistantRuleScriptRunRecord", "NhAssistantRuleScriptRunKinds", "NhAssistantPackageRuleScript", "PackageRuleScript", "ConfigureRuleScripts", "RuleScriptLimitsOf", "getRuleScript", "getRuleScriptCatalog", "checkRuleScript", "saveRuleScriptVersion", "dryRunRuleScriptVersion", "getRuleScriptDryRun", "getRuleScriptShadowRuns", "setRuleScriptVersionLive", "setRuleScriptVersionShadow", "discardRuleScriptVersion", "compareRuleScriptVersions", "RuleScript", "RuleScriptStatus", "RuleScriptCeiling", "RuleScriptVersion", "RuleScriptSaveRequest", "RuleScriptChangeRequest", "RuleScriptShadowRequest", "RuleScriptSubject", "RuleScriptDryRunRequest", "RuleScriptCheck", "RuleScriptTool", "RuleScriptCatalog", "RuleScriptRunKind", "RuleScriptSubjectRunStatus", "RuleScriptEnd", "RuleScriptCall", "RuleScriptWouldOutcome", "RuleScriptWrite", "RuleScriptProposal", "RuleScriptAlert", "RuleScriptAlertKey", "RuleScriptSubjectRun", "RuleScriptRunRecord", "RuleScriptLive", "RuleScriptLine", "RuleScriptComparison", "NH_ASSISTANT_RULE_SCRIPT_MAX_DRY_RUN_SUBJECTS", "NH_ASSISTANT_RULE_SCRIPT_MAX_LENGTH", "NH_ASSISTANT_RULE_SCRIPT_MAX_REASON", "NhAssistantMockRuleScriptCeiling", "NhAssistantMockRuleScriptAgent", "NhAssistantMockRuleScriptTool", "NhAssistantMockRuleScriptVersion", "NhAssistantLimitsInEffectDto", "AssistantLimitsInEffect", "NH_ASSISTANT_DEFAULT_LIMITS", "NhAssistantLimitFloorDto", "AssistantLimitFloor"]
skills: ["newheap-backend-development"]
providers: ["provider-neutral"]
risk: high
---
## Preferred approach

A rule that runs without a model is a code rule (`UseRuleHandler<T>`) or, where the application allows
it, a rule script: the body of an async JavaScript function stored as data on the agent, or on one of its
skills, that an administrator writes, dry-runs and sets live in the administration, or the agent builder
for them. A live version takes the place of the code rule in every rule turn of its agent or skill; it
runs from the existing triggers and subject sets, calls no model and ends the run as a rule does. A live
script and a code rule are alternatives: the live script wins, and the administration shows which code
rule it replaces (`codeRule`).

Set the ceiling in code with `UseRuleScriptsAsData(scripts => ...)`: `ForAgent(agentId, ...)` for an
agent in code and `ForAgentsCreatedInAdministration(...)` for agents created in the administration;
per agent the writing tools a version may opt in to (`AllowWrites`), the most writes one run makes
(`MaxWritesPerRun`, one by default, at most the writes per run of the limits in effect: 16 unless the
assistant's `ConfigureLimits` raised `NhAssistantLimitOptions.MaxRuleScriptWritesPerRun`, up to 64; a
ceiling above what `ConfigureLimits` allows stops the host) and the destructive tools among them that may run in a script at all
(`AllowDestructive`); `RequireFourEyes()` when another administrator than a version's author sets it
live; and `ImportAsCandidate()` so that a rule script an agent package brings arrives as the candidate
instead of going live (AO-18). An application without four eyes on rule scripts turns `ImportAsCandidate()`
on: otherwise an import, a folder of files or the promotion of a package-linked shadow variant sets code
nobody on the installation reviewed live. Without the call no agent has rule scripts and nothing changes. Rule scripts run on the engine of
`NewHeap.Platform.AI.Scripting`: call `AddNewHeapPlatformAIScripting`, whose `ConfigureRuleScripts` sets
their `NhAiScriptLimits` (statements, time, memory, recursion, tool calls and result size); the writes per
run follow the ceiling. A version stores a script of at most the script length of the limits in effect
(`NhAssistantLimitOptions.MaxScriptLength`, 10,000 characters by default, up to 40,000 with
`ConfigureLimits`; raise the agent's rule script limits with `ConfigureRuleScripts` along), keeps the
newest shadow runs per version up to `MaxShadowRunsKept` (20 by default) and the dry run takes up to
`MaxDryRunSubjects` subjects (20 by default); `NewHeap:AI:Assistant:Limits` chooses within what code set. The application fails at startup when the engine is missing.

A script reads its run through frozen values and works through platform functions:

- `subject` (`type`, `id`, `displayName`, `wholeApplication`), `inputs` (the trigger's events, ticks and
  messages with their payload) and `run` (agent, skill, version, trigger, run, `now` on the application's
  clock and `mode`: `live`, `shadow` or `dry-run`);
- `memory`, the working memory of the run's thread as the run started, frozen: `{}` before anything was
  kept, `null` for an agent that keeps none; and `await updateMemory(patch)`, a JSON Merge Patch with the
  rules of `NhAssistantRuleContext.UpdateMemoryAsync`: kept only when the memory then fits the agent's memory
  schema and stays within 16 KB. It answers `{ updated, memory, code?, message? }`: a patch that does not fit
  is `assistant-memory-invalid` and changes nothing, an agent without a memory gets
  `assistant-memory-not-configured`, a concurrent change `assistant-memory-conflict`, and in shadow and in a
  dry run the patch is checked against the same schema and recorded with what the memory would become, as
  `assistant-rule-script-dry-run`, and never kept. A patch that is no object is a `TypeError`. The schema is
  `Memory<TMemory>(schemaVersion)` for an agent in code, or the JSON Schema in the run settings of an agent
  created in the administration (below);
- `tools.<function name>(input)` for every tool its run may use: every read, and only the writes its
  version opted in to within the ceiling; a write that is not opted in stops the script with
  `ai-script-tool-refused`, a tool the run may not use with `ai-script-unknown-tool`, and one write more
  than the ceiling allows with `ai-script-mutation-limit`;
- `alerts.raise({ kind, key, urgency, parameters, recipients, expiresAt, subject })` and
  `alerts.resolve({ kind, key, subject })` for the kinds the agent lists, with `Alerts(...)` in code or in
  the run settings of an agent created in the administration (SPM-395); another kind stops the script with
  `ai-script-runtime-error`, and a kind that asks for it resolves by omission when the run's script
  raised it no more, never on a run on the whole application;
- `await propose({ tool, input, rationale })`, the rules' path of `NhAssistantRuleContext.ProposeAsync`;
- `done(summary)`, `handOver(reason)` or `useSkill(skillId, reason)` once; text the script returns is
  its summary otherwise. In a skill with a result schema (AO-11) the script ends with
  `done(summary, result)`, an object the run checks against the schema when it completes; a dry run and a
  candidate in shadow record it with the code a live run would fail with (`ResultCode`), and a result that is
  no object stops the script.

Every tool call runs through the step runtime as a step of the rule script's call in the run, with the
run's grants and accountability and the decision the same call gets on its own: a write that needs
approval records a deferred proposal and the script goes on, one that needs none runs, and an agent that
only proposes, answers for itself or runs in a shadow thread proposes every write. A write that needs approval
runs without one only when the ceiling lets the agent's rule scripts use the administrator's switches
(`AllowWithoutApproval()` on `ForAgent` or `ForAgentsCreatedInAdministration`, SPM-409) and the switch for the agent and
the tool is live: it still counts toward the writes per run and passes every guard, and a new live version makes
the switch read as shadow (`scriptChanged`) until an administrator puts it live again. A dry run of the live version
reports it as `would-run-without-approval`; see `nh-ai-agent-runs`. Each call's origin
names `NhAssistantRuleScriptTool.ToolId`, the version's hash and `NhAiToolCallOrigin.RuleScriptVersion`. The
script's end becomes the rule result of today, so alerts, proposals, revalidation, the run history and
the run's result work unchanged; a stopped script fails the run with its script code.

An agent created in the administration keeps a working memory once its run settings hold a JSON Schema of it
with a version (`NhAssistantAgentRunSettingsRequest.MemorySchema` and `MemorySchemaVersion`, SPM-412): at most
`NhAssistantAgentConfigurationLimits.MaxMemorySchemaLength` characters, an object schema at its root, with only
the keywords the platform enforces (`type`, `properties`, `required`, `additionalProperties`, `minProperties`,
`maxProperties`, `items`, `minItems`, `maxItems`, `uniqueItems`, `enum`, `const`, `minLength`, `maxLength`,
`format` `date-time`, `date` or `uuid`, `minimum`, `maximum`, `exclusiveMinimum`, `exclusiveMaximum`) and the
annotations `$schema`, `$comment`, `title`, `description`, `default` and `examples`. Any other keyword, such as
`$ref`, `anyOf` or `pattern`, is refused (`memorySchema: invalid`) rather than ignored; a longer schema is
`memorySchema: too-long`; the version is required with a schema and refused without one. Left out keeps the
stored schema, an empty text removes it. The schema gives the agent what `Memory<TMemory>` gives an agent in code:
its model's `memory_get` and `memory_update`, the continuity block, its rules and rule scripts and
`GET threads/{id}/memory`. Raise the version when the schema changes: memory kept under another version goes
through the application's `INhAssistantAgentMemoryMigrator`, and memory that no longer fits the schema is
cleared before a run reads it, also under the same version. Agent packages carry the schema with its version
(lockable field `memorySchema`, written only with a schema), and the agent builder's `builder_save_run_settings`
takes it. The data schema never applies to an agent in code.

Administer versions through `INhAssistantRuleScripts`, the one service the administration's endpoints
(`admin/agents/{id}/rule-script` and `admin/agents/{id}/skills/{skillId}/rule-script`) and the agent
builder's tools call, behind the administration policy. Versions are append-only: save a version as a
candidate, which may run in shadow next to the live rules and records what it would do, or straight live;
set a candidate live, discard it or compare two versions. Every change expects the rule script's revision
and is audited content-free (`AdminRuleScriptSaved` to `AdminRuleScriptDryRun`). A dry run runs a version
on up to the dry run subjects of the limits in effect (twenty by default) without effects: reads run with the rights of the agent's runs, writes,
proposals and alerts are recorded with what they would become and never happen. Going live returns the
version's latest dry run, or says there is none; a dry run is not required. A version's live script
travels in agent packages (part `ruleScript` or `ruleScript:{skillId}`) with the package's locks. Every path
that applies a package (the JSON import, a folder of files and the promotion of a package-linked shadow
variant) adds the package's script as the next version: live, or, under `ImportAsCandidate()` or four eyes,
as the candidate in the importing administrator's name, in the import's own transaction, while the live
version keeps running; a new agent or skill gets the candidate and no live script. The candidate replaces
one that waited, as a save does, and goes live through the normal flow (with four eyes by another
administrator), so a switch without approval reads as shadow (`scriptChanged`) only then. The preview names
such a part (`NhAssistantAgentPackagePartDto.AsCandidate`); a part whose candidate already is the package's
version stays `unchanged`, and the package link counts the candidate as the package's version, so the
import reports no local change while it waits. The ceiling's choice is
`NhAssistantRuleScriptCeilingDto.ImportAsCandidate`.

In `@newheap/platform-ai-chat` the agent's Build tab of `nh-assistant-admin` holds a "Rule script" section
for the agent's own rules and, one at a time, for each of its skills. It shows only when the ceiling
allows the agent rule scripts (`allowed`), so an application without `UseRuleScriptsAsData` sees no
change. It names the version in effect, the candidate and whether it runs in shadow, the code rule a live
version takes the place of and what the ceiling allows, including that imported rule scripts arrive as
candidates (`RuleScriptCeiling.importAsCandidate`). The editor is a plain text area (Tab indents,
Escape and then Tab leaves it) with the caret's line and column, next to what the script sees from
`GET .../catalog?writes=` for the writes chosen now: the tools with their signatures, writes and destructive
tools marked and the reason a tool cannot be called, the alert kinds, the platform functions and the limits,
each with a helper that inserts its call. "Check" (`POST .../check`) names the line and column of a problem
and moves the caret there. The writes are chosen only within the ceiling, with its writes per run; a version
is saved as the candidate, as the candidate in shadow or, unless four eyes applies, straight live, with an
optional reason and the rule script's revision. Every version lists with its author (a person, or an agent
such as the builder for a person), reason and times, and opens its script, a dry run on up to the dry run
subjects of the limits in effect chosen with the subject picker of "Run now", a comparison with another version (line diff, writes
added and removed and both latest dry runs) and, for the candidate, shadow on or off, its shadow runs,
discarding and going live. The catalog shows the working memory: its schema and version
(`NhAssistantRuleScriptCatalogDto.MemorySchema`), or that the agent keeps none, with a helper that inserts
reading `memory` and a call of `updateMemory`; the run settings form of an agent created in the administration
holds the schema and its version under "Working memory", checks JSON and an object schema itself and sends them
only when they changed. Going live first shows the version's latest dry run or says it has none, and
explains four eyes; a dry run there replaces what it shows. Each record shows per subject its status, end,
calls in order, writes with what they would become and their input, proposals, alerts raised and resolved
and its log, and each patch of the working memory (`MemoryPatches`) with what the memory would become or why
it would be refused. The calls are `NhAssistantAdminApiService` methods (`getRuleScript` to `compareRuleScriptVersions`)
with the `RuleScript*` models; the mock API of `@newheap/platform-ai-chat/testing` serves the same routes from
a scenario's `admin.ruleScripts`. The section names the limits in effect (`RuleScript.limits`,
`AssistantLimitsInEffect`): the longest script, the writes of one run and the subjects of a dry run; the
editor counts against that script length and the dry run takes that many subjects. A server without
limits reads as today's values (`NH_ASSISTANT_DEFAULT_LIMITS`), and the mock takes them from `admin.limits`.
The limits carry their floor, today's values (`floor`, `AssistantLimitFloor`; `NhAssistantLimitFloorDto` on
the server, AO-14), and when the server raised one of the three the section names, it says what every
installation allows, since a script beyond that may not work where an agent package goes. A server without
a floor reads it as `NH_ASSISTANT_DEFAULT_LIMITS`.

## Avoid

- Granting rule scripts to every agent instead of the agents whose rules administrators own.
- Allowing writes in the ceiling that people should decide one by one, or raising `MaxWritesPerRun` to loop over changes.
- Treating a write that became a proposal as done, or a dry run's `would-run` as a promise.
- Letting an application-wide script stand in for per-subject runs over large sets.
- Writing a script that relies on a code rule running next to it: a live script replaces the code rule.
- Hiding a dry run's stopped subjects or showing a write's `would-run` as something that happened; the
  administration shows every subject and says that nothing of a record happened.
- Keeping a cursor or a list of what a script handled anywhere but the working memory, or a memory schema that
  allows any property: a misspelled patch should be refused, not kept.
- Changing a memory schema without raising its version, or relying on memory a dry run "updated".
- Leaving `ImportAsCandidate()` off in an application without four eyes on rule scripts, or holding imported
  scripts back by hand after the import: that is not one transaction, and the administration's import still sets
  them live.

## Verification

Prove the engine without a database: the run's values are frozen, alerts of a listed kind are raised and
resolved, an unlisted kind is a `TypeError`, the run ends once, a tool the run does not offer, a write not
opted in, one write more than the ceiling and a destructive write without `AllowDestructive` are refused
before they reach a tool. On SQL Server and PostgreSQL: a live script runs instead of the code rule, its
write without approval runs and its write that needs approval records a proposal; a dry run changes no row,
records no proposal and delivers nothing; a candidate in shadow runs next to the code rule without
effects; four eyes refuses the author; an application-wide script resolves nothing by omission; a
version without the administration policy cannot be saved or set live; a live script round-trips an agent
package with its lock. In the administration, an Angular spec on the mock API proves that the section
shows only within the ceiling, the editor's catalog, Tab, the check's line and column and the writes within
the ceiling, saving as candidate and in shadow, a dry run per subject with its calls, writes and alerts, a
dry run stopped at a write not opted in, the latest dry run before going live, four eyes refusing the author,
shadow runs, comparing, discarding and a stale revision that keeps the editor's text. For the working memory,
prove without a database that a schema outside the subset is refused with its place and a memory is checked
against the schema, and on the engine that `memory` is frozen and `updateMemory` answers what the platform
decided; on SQL Server and PostgreSQL that a live script resumes from its cursor, that a patch outside the
schema and one without a schema are refused with their codes and change nothing, that a dry run and a candidate
in shadow record the patch and keep nothing, that agent packages carry and lock the schema, that only an
administrator saves it over HTTP and that the agent builder sets it after the approval. For imports (AO-18),
on SQL Server and PostgreSQL: with `ImportAsCandidate()` a JSON import, a folder of files and a promoted
variant save a new or changed rule script as the candidate of the importing administrator while the live
version keeps running, the preview names it, a part that fails while the import writes leaves no candidate, the
link reports no local change, and without the option an import sets it live as before. SPM-393 is the
executable reference, SPM-412 for the working memory, SPM-428 for imported rule scripts as candidates.
