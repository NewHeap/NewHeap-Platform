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

## NewHeap.Platform.AI.Common, NewHeap.Platform.AI.Chat, NewHeap.Platform.AI.Chat.AspNet, NewHeap.Platform.AI.Chat.SqlServer, NewHeap.Platform.AI.Chat.PostgreSql and NewHeap.Platform.AI.Scripting: running without approval within the application's setting and bounds (AO-1, AO-2, AO-3, AO-5)

- One setting for the whole application (AO-1): `NhAssistantBuilder.ConfigureWithoutApproval(options => ...)` with
  `NhAssistantWithoutApprovalOptions.Mode` (`NhAssistantWithoutApprovalSetting`: `Off`, `ShadowOnly` or `Allowed`, the
  default) sets the ceiling in code, and `NewHeap:AI:Assistant:WithoutApproval` (`NhAssistantOptions.WithoutApproval`)
  can only lower it per installation. Both are read for every call: under `ShadowOnly` a live switch reads as shadow,
  under `Off` every switch reads as off; the switches stay stored. `PUT admin/agents/{id}/tools/{toolId}/without-approval`
  refuses a mode beyond it with `409 assistant-without-approval-setting`, also for the agent builder, and
  `GET admin/agents/{id}/without-approval` returns it as `setting` (`NhAssistantWithoutApprovalSettingDto`,
  `NhAssistantWithoutApprovalSettings`) with per tool `setMode`, `scriptChanged`, `maxRunsPerDay`,
  `maxRunsPerDayInEffect`, `runsToday`, `reasonCode`, `executedByApplication` and `applies`, and per agent `ruleScripts`
  and `rules`.
- Rules run a routine write alone where the agent opts in (AO-2): `NhAssistantRuleScriptAgentCeilingBuilder.AllowWithoutApproval()`
  for rule scripts (`NhAssistantRuleScriptAgentCeiling.AllowsWithoutApproval`) and
  `NhAssistantAgentRunBuilder.AllowRulesWithoutApproval()` for code rules (`NhAssistantAgentRunOptions.RulesWithoutApproval`).
  The switch then applies in a rule turn of an agent that executes in its live thread; a rule script's write must still
  be opted in and counts toward its writes per run, and a code rule's `ProposeAsync` returns the new outcome
  `NhAssistantProposeOutcome.Ran` with `NhAssistantRuleProposal.Result`. The switch remembers the agent's live rule
  scripts (`AssistantAgentToolSwitch.RuleScriptsHash`); a new live version makes it read as shadow with `scriptChanged`.
  A dry run of the live version reports such a write as `would-run-without-approval`
  (`NhAssistantRuleScriptWouldOutcomes.RunWithoutApproval`). `NhAiAgentInvocationScope.AllowWithoutApprovalSwitch` lets a
  switch lift the approval of a scope that requires approval for every effect.
- Tools the application executes run alone where their declaration opts in (AO-3):
  `ExecuteInApplication(toolId, reportWithin, options => options.AllowWithoutApproval())`. A live switch records the
  proposal as approved by `assistant-system`, marked `approved` (`AssistantApproval.WithoutApprovalMark`,
  `NhAssistantWithoutApprovalMarks`), audited as `AgentProposalApprovedWithoutApproval` with the tool result
  `assistant-proposal-approved-without-approval`, and hands it to `INhAssistantProposalExecutor` as after a person's
  approval with `NhAssistantProposalHandOff.WithoutApproval` (`NhAssistantWithoutApprovalEvidence`). Such proposals
  count in no approval number of the feedback summary or the view per kind of action.
- Bounds and a fallback (AO-5), off by default: `MaxRunsPerDay`, `FallbackAfterFailures` and `FallbackPeriod` in code
  and configuration, the stricter of both applying; an administrator may set a lower `maxRunsPerDay` with a switch
  (`NhAssistantWithoutApprovalRequest.MaxRunsPerDay`, 0 removes it). A call beyond the day's maximum becomes a proposal
  marked `daily-maximum`, audited as `AgentToolWithoutApprovalHeld` (`assistant-without-approval-daily-maximum`); after
  the failures a live switch returns to shadow as a version by `assistant-system` with the reason `repeated-failures`
  (`NhAssistantWithoutApprovalReasons`), audited as `AgentToolWithoutApprovalFellBack` and notified as
  `NhAssistantAgentNotificationKind.WithoutApprovalFellBack` (push kind `agent-without-approval-fell-back`). Every run is
  an `AssistantWithoutApprovalRun` with its outcome (`NhAssistantWithoutApprovalOutcomes`), and
  `INhAssistantWithoutApprovalReport` reads them across agents with the switches that fell back.

| Breaking change | Required action |
|---|---|
| The `AgentToolWithoutApprovalRuns` migrations add the table `AssistantWithoutApprovalRun`, the columns `MaxRunsPerDay`, `RuleScriptsHash` and `ReasonCode` to `AssistantAgentToolSwitch` and `WithoutApprovalMark` to `AssistantApproval` on SQL Server and PostgreSQL. | Apply the assistant migrations for your provider, or keep `RunMigrations` on. |
| `NhAssistantProposeOutcome` has the new member `Ran`, which only occurs with `AllowRulesWithoutApproval`. | Add a case to an exhaustive `switch` over the outcome of `ProposeAsync`. |
| `NhAssistantAgentNotificationKind` has the new member `WithoutApprovalFellBack`, sent only with a fallback configured. | Add a case to an exhaustive `switch` in a notification channel or policy. |
| `NhAssistantAuditEventKind` has the new members `AgentProposalApprovedWithoutApproval` (190), `AgentToolWithoutApprovalHeld` (191) and `AgentToolWithoutApprovalFellBack` (192). | Add them to an exhaustive mapping of audit kinds in a business audit sink. |

## @newheap/platform-ai-chat: running without approval within the setting and bounds in the administration

- The agent's Rollout in `nh-assistant-admin` shows the application's setting in effect and its daily maximum and
  fallback, whether the agent's rule scripts and code rules use the switches, a switch the setting keeps lower, one a
  new rule script or repeated failures put back in shadow, a tool the application carries out and today's runs against
  the daily maximum. A switch offers no step beyond the setting and takes the administrator's daily maximum when it goes
  to shadow or live. Models `WithoutApprovalSetting`, `WithoutApprovalSettingMode`, `WithoutApprovalReasonCode`,
  `AgentWithoutApproval.setting`, `ruleScripts` and `rules`, the new optional fields of `WithoutApprovalSwitch`,
  `WithoutApprovalRequest.maxRunsPerDay` and `WithoutApprovalVersion`, the constant
  `NH_ASSISTANT_WITHOUT_APPROVAL_MAX_RUNS_PER_DAY` and the server code `assistant-without-approval-setting`, with English
  and Dutch texts.
- The mock API of `@newheap/platform-ai-chat/testing` takes `admin.withoutApproval` (`NhAssistantMockWithoutApprovalSetup`
  with the setting, the agents whose rules use the switches and preset switches, `NhAssistantMockWithoutApprovalSwitch`),
  caps every switch by the setting and keeps the daily maximum as the server does.

| Breaking change | Required action |
|---|---|
| The mock API's `GET admin/agents/{id}/without-approval` and switch answers carry the new fields (`setting`, `setMode`, `runsToday`, ...). | Use `jasmine.objectContaining` or add the fields in a spec that compares the whole answer. |

## NewHeap.Platform.AI.Chat.AspNet: what ran without approval across agents over HTTP (AO-12)

`GET admin/without-approval/report` serves `INhAssistantWithoutApprovalReport` behind the administration policy, for the
view "Ran on its own": the setting in effect, per agent, tool and day the runs without approval with their outcomes, the
newest runs with the switch version that let each run, its source, outcome and the run and conversation to open it with,
the switches that are not off and the switches the platform returned to shadow. Filters `from` and `to` (days as
`yyyy-MM-dd`, the last 30 days by default, at most 366 days), `agentId`, `toolId` and `maxRuns` (1 to 1,000, 200 by
default). A refused filter answers `400 assistant-run-filter-invalid` with the refused fields, as the runs view does; a
caller without the administration policy gets `403`. Nothing changes for an application that does not call it.

## @newheap/platform-ai-chat: the view "Ran on its own" in the administration (AO-12)

- `nh-assistant-admin` has the section "Ran on its own" after "Kinds of action" (`NhAssistantAdminWithoutApprovalReportComponent`,
  `nh-assistant-admin-without-approval-report`): the setting in effect, per kind of action and agent the runs with their
  outcomes and the busiest day against the daily maximum, the switches that are not off, the switches that fell back to
  shadow with their reason and time, and the newest runs with the switch version that let each run, which open as in the
  runs view. Filters on agent, kind of action and period. `openSwitch` (`NhAssistantWithoutApprovalSwitchTarget`) opens a
  switch on its agent's Rollout, which the page reports through `locationChange`. English and Dutch texts.
- `NhAssistantAdminApiService.getWithoutApprovalReport` with the models `WithoutApprovalReport`,
  `WithoutApprovalReportFilter`, `WithoutApprovalReportDay`, `WithoutApprovalReportRun`, `WithoutApprovalReportSwitch`,
  `WithoutApprovalFallback`, `WithoutApprovalOutcome`, `WithoutApprovalSource` and the constant
  `NH_ASSISTANT_WITHOUT_APPROVAL_REPORT_MAX_RUNS`.
- The mock API of `@newheap/platform-ai-chat/testing` answers `GET admin/without-approval/report` with a fixed example over
  the first agent, or the scenario's `admin.withoutApproval.report` (`NhAssistantMockWithoutApprovalReport`), within the
  filters, and refuses a filter as the server does.

| Breaking change | Required action |
|---|---|
| `NhAssistantAdminTab` has the new section `without-approval`, which `nh-assistant-admin` shows after `proposal-kinds`. | Add a case to an exhaustive `switch` over `NhAssistantAdminTab`, for example where a host keeps the section in its URL. |
## NewHeap.Platform.AI.Chat, NewHeap.Platform.AI.Chat.AspNet, NewHeap.Platform.AI.Chat.SqlServer and NewHeap.Platform.AI.Chat.PostgreSql: the governed HTTP tool on named connections (AO-8)

- `AddNewHeapAssistant(assistant => assistant.AddHttpConnections(...))` opts in to `http.get` and `http.send`: governed
  tools that reach an ordinary API through a connection an administrator set up, by name and relative path, never by
  address. Without the call nothing changes. The code chooses the kinds of connection (`AllowAuthModes`: `none`,
  `bearer`, `api-key`, `basic` and the application's organization modes of `AddMcpCredentialProvider`), the tools'
  policy (`RequirePolicy`), the approvers' policy (`UseApprovalPolicy`), `ReadOnly()` and the classification;
  agents use the tools by tool selector and grant.
- `NewHeap:AI:Assistant:HttpConnections` (`NhAssistantOptions.HttpConnections`, `NhAssistantHttpConnectionOptions`)
  lists the hosts connections may use (`AllowedHosts`, none while empty) and bounds a request (`RequestTimeout`,
  `MaxResponseBytes`, `MaxRequestBytes`); the other network rules of `NewHeap:AI:Assistant:Mcp` apply, and a
  connection in a private network is refused while `BlockPrivateNetworks` is on.
- `http.get` is a read; `http.send` is an external side effect with approval, decided on its own and never run
  without approval; a rule script needs it in `AllowWrites` and its write becomes a proposal. A dry run and a shadow
  run record the request without sending it. Only JSON, text and CSV come back, marked untrusted
  (`NhAssistantHttpResponse`); a full address, a redirect, a too-large answer and another type are refused with the
  codes of `NhAssistantHttpCodes`.
- `INhAssistantHttpConnections` and `admin/http-connections` (with `settings` and `{id}/test`, behind the
  administration policy, mapped only with `AddHttpConnections`) create, change, test and remove connections; the
  secret is protected, never returned and audited content-free as `AdminHttpConnectionCreated` to
  `AdminHttpConnectionTested`. Connections are rows of `AssistantMcpServer` with `Kind = http`
  (`NhAssistantMcpServerKinds`), sharing the namespace of MCP server ids; the MCP administration never lists or
  changes them.

| Breaking change | Required action |
|---|---|
| The `HttpConnections` migrations add the column `Kind` (default `mcp`) to `AssistantMcpServer` on SQL Server and PostgreSQL. | Apply the assistant migrations for your provider, or keep `RunMigrations` on. |

## @newheap/platform-ai-chat: HTTP connections in the administration (AO-8)

- The Tools & connections tab of `nh-assistant-admin` shows "HTTP connections" below the MCP servers when the server
  has them (`NhAssistantAdminHttpConnectionsComponent`, `NhAssistantAdminHttpConnectionEditorComponent`): list,
  create and edit with a write-only secret, test and remove, with the allowed hosts and the server's refusals. A server
  without them answers `404` and the section stays out.
- `NhAssistantAdminApiService.getHttpConnectionSettings`, `getHttpConnections`, `createHttpConnection`,
  `updateHttpConnection`, `deleteHttpConnection` and `testHttpConnection` with the models `HttpConnection`,
  `HttpConnectionInput`, `HttpConnectionTestResult`, `HttpConnectionSettings` and the constants
  `NH_ASSISTANT_HTTP_CONNECTION_MAX_ID` and `NH_ASSISTANT_HTTP_TOOL_IDS`; the codes `assistant-http-*` in
  `NH_ASSISTANT_SERVER_ERROR_CODES` with English and Dutch texts.
- The mock API of `@newheap/platform-ai-chat/testing` serves `admin/http-connections` from a scenario's
  `admin.httpConnections` (`NhAssistantMockHttpConnectionSetup`) and keeps the shared namespace with MCP servers.

## NewHeap.Platform.AI.Chat, NewHeap.Platform.AI.Chat.AspNet, NewHeap.Platform.AI.Chat.SqlServer and NewHeap.Platform.AI.Chat.PostgreSql: webhook triggers as data (AO-10)

`NhAssistantBuilder.UseWebhookTriggersAsData(webhooks => ...)` lets administrators, and the agent builder for
them, define a data trigger with the source `webhook` for the agents code names (`ForAgent`,
`ForAgentsCreatedInAdministration`), within limits code sets (`NhAssistantWebhookTriggerCeiling`): the largest
body (`MaxBodyBytes`, 65,536 by default), the verified calls per minute per trigger (`MaxCallsPerMinute`, 60),
the allowed clock skew (`AllowedClockSkew`, five minutes) and how long the previous secret verifies calls after
a rotation (`PreviousSecretValidFor`, 24 hours). An external system calls it at `POST {prefix}/triggers/{triggerId}`,
signed exactly as a webhook trigger in code. The trigger maps the payload's field `SubjectField` to a subject
of `SubjectType`, or starts the agent on the whole application, gives every run its stored message and passes
the body to the rules as the event's payload within `MaxInputPayloadCharacters`. It starts in shadow and has
versions and candidates like every data trigger. The platform generates its secret, stores it protected with
Data Protection and gives it out once through `INhAssistantWebhookTriggerSecrets` (`POST
admin/agents/{id}/triggers/{triggerId}/webhook-secret`, and `.../webhook-secret/rotate` for a new one), audited
as `AdminAgentWebhookSecretFetched` and `AdminAgentWebhookSecretRotated`; it never appears in a trigger's DTO,
the audit, a log or an agent package. A call is refused with `assistant-webhook-timestamp-invalid`,
`assistant-webhook-signature-invalid`, `assistant-webhook-replayed`, `assistant-webhook-rate-limited`,
`assistant-webhook-payload-too-large`, `assistant-webhook-trigger-not-allowed` or `assistant-trigger-not-found`;
a save for an agent code does not allow with `assistant-webhook-triggers-not-allowed`. The run catalog names the
ceiling (`NhAssistantRunCatalogDto.WebhookTriggers`), a webhook trigger its address and the state of its secret
(`NhAssistantDataTriggerDto.Webhook`), and an import that creates one says that its new secret must be fetched
(`NhAssistantAgentPackagePartDto.WebhookSecretToFetch`). Without the call nothing changes.

| Breaking change | Required action |
| --- | --- |
| The `WebhookTriggersAsData` migrations add the tables `AssistantAgentWebhookSecret` and `AssistantWebhookDelivery` and the columns `SubjectType` and `SubjectField` to `AssistantAgentTriggerDefinition` on SQL Server and PostgreSQL. | Apply the assistant migrations for your provider, or keep `RunMigrations` on. |
| `NhAssistantAuditEventKind` has the new members `AdminAgentWebhookSecretFetched` (220) and `AdminAgentWebhookSecretRotated` (221). | Add them to an exhaustive mapping of audit kinds in a business audit sink. |
| The schema of the agent builder's `builder_save_trigger` names the source `webhook`, `subjectType` and `subjectField`, so its contract hash changes. | Ask the agent builder again for a trigger change whose proposal waited across the upgrade; it closes as changed. |
| A package trigger and a stored trigger have the lockable fields `subjectType` and `subjectField`, empty for every source but `webhook`. | Nothing for existing triggers; lock them in a package with a webhook trigger where the subject must not change. |

## @newheap/platform-ai-chat: webhook triggers as data in the administration (AO-10)

The trigger form of `nh-assistant-admin` offers the source `webhook` where the run catalog's `webhookTriggers`
allow it for the agent, with the message, the subject mapping (an object type with the payload's field, or the
whole application) and the limits of a call. After a new webhook trigger is saved it shows the secret once, with
the address and how to sign a call; the run configuration shows a webhook's address, whether its secret waits to
be fetched, its rotation and until when the previous secret is valid, and fetches or rotates it with an in-page
confirmation. The package import names a webhook trigger whose new secret must be fetched. Models
`WebhookTriggerSecret`, `WebhookTriggerCeiling`, `DataTriggerWebhook`, `DataTrigger.webhook`, `subjectType` and `subjectField`,
`RunCatalog.webhookTriggers` and `AgentPackagePart.webhookSecretToFetch`; `NhAssistantAdminApiService.fetchWebhookSecret`,
`rotateWebhookSecret` and `webhookAddress`, and `NhAssistantTransport.address`; English and Dutch texts and the
messages of the six new server codes. The mock API takes `webhookTriggersAsData`, gives a secret out once and
rotates it.

| Breaking change | Required action |
| --- | --- |
| The mock API's run catalog answers with `webhookTriggers` when a scenario sets `webhookTriggersAsData`. | Use `jasmine.objectContaining` or add the field in a spec that compares the whole answer of such a scenario. |

## NewHeap.Platform.AI.Chat, NewHeap.Platform.AI.Chat.AspNet, NewHeap.Platform.AI.Chat.SqlServer, NewHeap.Platform.AI.Chat.PostgreSql and NewHeap.Platform.AI.Scripting: an agent as a step of the application's own flow (AO-11)

- `INhAssistantAgentTriggers.StartAsync(NhAssistantAgentStart)` starts an agent as a step of the application's own
  flow: on a subject, in a skill (`SkillId`), with a payload for its rules (`Payload`, JSON with the web defaults,
  at most `MaxInputPayloadCharacters`, otherwise rejected with `assistant-agent-start-payload-too-large`), an
  idempotency key (`IdempotencyKey`, at most 200 characters: a second start with it answers `deduplicated` with the
  first start's run, thread and input), an optional initiator and message. Each start is a run of its own under the
  reserved trigger `NhAssistantTriggerIds.ApplicationStep` (kind `NhAssistantTriggerKinds.Step`); an agent or skill
  that is off ignores it, a paused one lets it wait, an unknown skill is rejected with `assistant-skill-not-found`.
- A skill declares the typed result its runs end with: `NhAssistantSkillBuilder.ResultSchema<TResult>()` in code
  (`NhAssistantSkillOptions.ResultType`, `ResultSchema`, `HasResultSchema`), read strictly as the type; and
  `NhAssistantDataSkillRequest.ResultSchema` for a skill defined as data, the subset of JSON Schema of a memory
  schema of at most `NhAssistantAgentConfigurationLimits.MaxResultSchemaLength` (8,000) characters
  (`resultSchema: invalid` or `too-long`; left out keeps the live version's, an empty text removes it), shown on
  `NhAssistantDataSkillDto.ResultSchema` and read-only on `NhAssistantCodeSkillDto.ResultSchema`.
- A code rule ends with `NhAssistantRuleResult.Done(...).WithResult(result)` (`ResultJson`), a rule script with
  `done(summary, result)` (`NhAssistantRuleScriptEnd.ResultJson`), and a model gives the result as the JSON object its
  final answer ends with, which the run asks for with the schema. A completed run checks the result against the schema
  of the skill it ended in and keeps it (`NhAssistantAgentRunFacts.ResultJson` with `GetResult<TResult>()`,
  `NhAssistantRunResultDto.ResultJson`); a missing one fails the run with `assistant-run-result-missing`, one that does
  not fit with `assistant-run-result-invalid`. A skill without a schema keeps no result. Dry runs and candidates in
  shadow record the result with the code a live run would fail with (`NhAssistantRuleScriptEndDto.Result`,
  `ResultCode`, `ResultMessage`).
- `NhAssistantAgentRunFacts` also names `SkillId`, `SkillVersion`, `TriggerEventKey` and `TenantId`.
- `INhAssistantAgentRunEndedHandler`, registered with `AddRunEndedHandler<THandler>()`, learns of every run's end once
  it is committed, with the run's facts, at least once with the run id as the key: a background operation per end
  (`NhAssistantAgentRunOperationTypes.RunEnded`, `NhAssistantRunEndedRequest`) of `AddAssistantAgentRuns` calls every
  handler, again when one throws. The end marks the run in the same update (`AssistantRun.EndSignalPending`) and the
  maintenance queues a signal whose queuing was lost. Without a handler nothing is queued. A handler registered with a
  filter (`AddRunEndedHandler<THandler>(filter => ...)`, `NhAssistantRunEndedFilterBuilder` with `ForAgents`,
  `ForTriggerKinds` and `ForApplicationSteps`) learns only of the runs of the agents and trigger kinds it names, and an
  end no handler wants queues nothing; without a filter a handler learns of every run.
- Agent packages carry a data skill's schema (`NhAssistantPackageSkill.ResultSchema`, written only with one, so
  existing hashes stay), lockable as the skill field `resultSchema`; the agent builder's `builder_save_skill` takes
  `resultSchema` as a JSON object, or `null` to remove it.

| Breaking change | Required action |
| --- | --- |
| The `AgentStepResults` migrations add the columns `ResultJson` and `EndSignalPending` with an index on `EndSignalPending` and `EndedAt` to `AssistantRun`, and `ResultSchemaJson` to `AssistantAgentSkillDefinition`, on SQL Server and PostgreSQL. | Apply the assistant migrations for your provider, or keep `RunMigrations` on. |
| `INhAssistantAgentTriggers` has the new member `StartAsync(NhAssistantAgentStart, CancellationToken)`. | Implement it in a hand-written test double of the interface; a substitute needs no change. |
| The trigger id `application-step` is reserved. | Rename a trigger registered with that id; the host refuses it at startup. |
| The schema of the agent builder's `builder_save_skill` names `resultSchema`, so its contract hash changes. | Ask the agent builder again for a skill change whose proposal waited across the upgrade; it closes as changed. |
| A package skill and a stored skill have the lockable field `resultSchema`. | Nothing for existing skills; lock it in a package whose skills' results an application's flow reads. |

## @newheap/platform-ai-chat: an agent as a step of the application's own flow in the administration (AO-11)

The skill form of `nh-assistant-admin` takes the JSON Schema of a data skill's typed result, checks JSON and an
object schema itself, maps the server's refusal of a keyword it does not enforce and sends the schema only when it
changed; an emptied schema removes it. A skill in code shows the schema of its type read-only, and
`nh-assistant-run-result` shows the typed result a run ended with as data. Models `DataSkill.resultSchema`,
`DataSkillRequest.resultSchema`, `CodeSkill.resultSchema`, `PackageSkill.resultSchema` (lockable as `resultSchema`)
and `AgentRunResult.resultJson`, the constant `NH_ASSISTANT_MAX_RESULT_SCHEMA_LENGTH`, English and Dutch texts and the
messages of the codes `assistant-run-result-missing`, `assistant-run-result-invalid` and
`assistant-agent-start-payload-too-large`. The mock API checks a result schema as the server does, carries it in
packages, takes the schema of a code skill (`NhAssistantMockAdminAgent.skills[].resultSchema`) and returns the typed
result of a seeded run (`NhAssistantMockRun.resultJson`).

| Breaking change | Required action |
| --- | --- |
| `NH_ASSISTANT_PACKAGE_LOCK_FIELDS.skill` lists `resultSchema`. | Expect it in a spec that compares the whole list. |

## NewHeap.Platform.AI.Chat.AspNet: what starts the agents when across agents over HTTP (AO-12)

`GET admin/schedule` serves `INhAssistantScheduleReport` behind the administration policy, for the view "Schedule": every
trigger in effect of every agent, in code and defined as data, read through the registration's snapshot that every fire
reads, with its source (`event`, `schedule`, `webhook`, or a newer source by its name), origin, skill, whether its runs
work live or in shadow and why (`NhAssistantScheduleShadowReasons`), a candidate version marked, what keeps it from firing
now (`NhAssistantScheduleBlocks`: agent work off on the host, the agent off in code, stopped, paused or off, or its skill
stopped, paused or off), for an event trigger its event, for a schedule its cron, time zone, subject set and the next tick
after the application's clock as Hangfire computes it, for a webhook its address, and the last run it started with its
status, time and outcome. The response says whether this host runs the schedules and whether agents work on it, and how
many triggers defined as data are out of effect. Filters `agentId`, `source`, `mode` (`live` or `shadow`) and
`maxTriggers` (1 to 1,000, 200 by default) with the `total` that matches. A refused filter answers
`400 assistant-run-filter-invalid` with the refused fields, as the runs view does; a caller without the administration
policy gets `403`. No migration: the last runs are read from the existing runs and threads. Nothing changes for an
application that does not call it.

## @newheap/platform-ai-chat: the view "Schedule" in the administration (AO-12)

- `nh-assistant-admin` has the section "Schedule" after "Ran on its own" (`NhAssistantAdminScheduleComponent`,
  `nh-assistant-admin-schedule`): the schedules by their next tick with cron, time zone and subjects, the event triggers
  grouped by their event, the webhooks with their address and the triggers of any other source by its name, each live or
  in shadow with why, a candidate marked, what keeps it from firing and its last run, which opens as in the runs view.
  Filters on agent, source and live or shadow, within a bound with the count. `openTrigger`
  (`NhAssistantScheduleTriggerTarget`) opens a trigger on its agent's Build, which the page reports through
  `locationChange`. English and Dutch texts.
- `NhAssistantAdminApiService.getSchedule` with the models `ScheduleReport`, `ScheduleReportFilter`, `ScheduleTrigger`,
  `ScheduleTriggerRun`, `ScheduleTriggerSource`, `ScheduleTriggerBlock`, `ScheduleShadowReason` and the constant
  `NH_ASSISTANT_SCHEDULE_MAX_TRIGGERS`.
- The mock API of `@newheap/platform-ai-chat/testing` answers `GET admin/schedule` with a fixed example over the first two
  agents, or the scenario's `admin.schedule` (`NhAssistantMockSchedule`), in the server's order within the filters, and
  refuses a filter as the server does.

| Breaking change | Required action |
|---|---|
| `NhAssistantAdminTab` has the new section `schedule`, which `nh-assistant-admin` shows after `without-approval`. | Add a case to an exhaustive `switch` over `NhAssistantAdminTab`, for example where a host keeps the section in its URL. |

## NewHeap.Platform.AI.Chat and NewHeap.Platform.AI.Chat.AspNet: agent packages as a folder of files (AO-13)

`NhAssistantAgentPackageFiles` converts an agent package to a folder of files and back, so an application can keep
its packages in a repository and review them: `package.json` holds the layout (`newheap.assistant.agent-package-files`
version 1), the package with its agents, groups and locks, every part's hash and a reference to each part's file
(`{ "$file": "..." }`); per agent under `agents/{agentId}/` the definition is `agent.json` with `instructions.md`,
the run settings `run-settings.json` with `memory-schema.json`, a rule script `rules.json` with `rules.js` (the
agent's own, or a skill's under `skills/{skillId}/`), a skill `skills/{skillId}/skill.json` with `instructions.md` and its result schema in `result-schema.json`,
and triggers, consultations, hand-offs and metadata values JSON files of their own. The conversion follows the
format's records, so a part the layout does not name yet travels as a JSON file named after it. `ToFiles` and
`FromFiles` are deterministic and lossless: the same package gives the same files (UTF-8, `\n`, a final newline),
and an exported package comes back byte for byte. A part whose files a person edited no longer has its recorded
hash: `FromFiles` takes it with its fresh hash and names it in `EditedParts` (`NhAssistantPackageEditedPart`,
`NhAssistantPackageEditedPartChanges`). Reading is strict and bounded: a path outside the folder, a missing or
unnamed file and a file that is no JSON are refused with the new code `assistant-package-files-invalid` (400), more
than 5,000 files, 2 MiB of files or a ZIP above 4 MiB with `assistant-package-too-large`. `ToZip`, `ReadZip` and
`FromZip` write and read the folder as a ZIP. Behind the administration policy, `POST admin/agent-packages/export-files`
exports as the ZIP `agent-package-{packageId}.zip` with the export's options, warnings and audit, and
`POST admin/agent-packages/read-files` reads such a ZIP (`application/zip`) into the package for the existing
preview and import (`NhAssistantAgentPackageFilesReadDto`), changing and auditing nothing. The platform does nothing
with version control. Nothing changes for an application that does not call them.

| Breaking change | Required action |
| --- | --- |
| `NhAssistantErrorCodes` has the new code `assistant-package-files-invalid` (HTTP 400). | Let code that maps assistant codes handle values it does not know. |

## @newheap/platform-ai-chat: agent packages as a folder of files in the administration (AO-13)

The export dialog of `nh-assistant-admin` downloads a package as one JSON file or as the ZIP of its folder of
files; the import dialog takes such a ZIP next to a JSON file, has the server read it, names the parts edited by
hand and checks and imports the package as one written as JSON. `NhAssistantAdminApiService.exportAgentPackageFiles`
and `readAgentPackageFiles` with the models `AgentPackageFilesExport`, `AgentPackageFilesRead`,
`AgentPackageEditedPart` and `AgentPackageEditedPartChange` and the constants `NH_ASSISTANT_AGENT_PACKAGE_FILES_LAYOUT`
and `NH_ASSISTANT_AGENT_PACKAGE_MAX_ZIP_BYTES`; the transport sends a `Blob` body with its own type. English and
Dutch texts, and the message of `assistant-package-files-invalid`. The mock API of `@newheap/platform-ai-chat/testing`
writes and reads the same folder layout and ZIP, with the server's refusals.

| Breaking change | Required action |
| --- | --- |
| `NH_ASSISTANT_SERVER_ERROR_CODES` has `assistant-package-files-invalid`. | Add its text when your application overrides the library's texts (`translations: 'host'`). |

## NewHeap.Platform.AI.Common, NewHeap.Platform.AI.AspNet.Mvc, NewHeap.Platform.AI.Chat, NewHeap.Platform.AI.Chat.AspNet, NewHeap.Platform.AI.Chat.SqlServer and NewHeap.Platform.AI.Chat.PostgreSql: subject sets composed in the administration (AO-9)

`NhAssistantBuilder.AddGatewaySubjectSource(resource, subjectType, idField, maxSubjectsPerTick)` declares that a
resource of the API bridge gateway lists objects of a registered subject type, with their id in a result field
(`id` by default) and at most `maxSubjectsPerTick` (100 by default, `NhAssistantSubjectSetLimits.HardMaxSubjectsPerTick`
500) per tick; startup checks it against the gateway once the pipeline is configured. Administrators, and the agent
builder for them after an approval (`builder_save_subject_set`, with the sources in `builder_read_catalog`'s
`subjectSources`), then compose subject sets over it as data through `INhAssistantSubjectSets` and `admin/subject-sets`:
filters and an order the gateway offers for the resource (`NhAssistantSubjectSetFilter`, `NhAssistantSubjectSetOrder`)
and a maximum per tick within the source's. Sets have append-only versions (`GET admin/subject-sets/{name}/versions`),
are audited as `AdminSubjectSetDefinitionChanged`, and a data schedule names one as `subjectSet` exactly as it names a
set of `AddSubjectSet`; the run catalog lists them with `NhAssistantRunBlockDto.DefinedAsData` and their subject type.
Every tick reads the set through the gateway's own `query` in the agent's scope, with the delegated gateway read of
the technical account the agent answers to, so an agent never starts on an object that account may not read; an agent
without gateway reads or a technical account cannot use a set (`assistant-subject-set-unreadable` at save and at a
tick, which then starts nothing, audited as `AgentSubjectSetRefused`). `POST admin/subject-sets/preview` reads what a
definition selects now with the administrator's own rights, with the count and at most 20 objects. Refusals have their
codes: `assistant-subject-source-not-found`, `assistant-subject-set-field-invalid` (with a field error per filter or
order), `assistant-subject-set-in-code`, `assistant-subject-set-in-use` and `assistant-subject-set-not-found`. The
gateway's internal seam for NewHeap's own code gains the resource's query shape and its `query` with the current
reader. Without `AddGatewaySubjectSource` nothing changes.

An agent package carries the sets as data its agent's live triggers name, as the part `subjectSet:{name}`
(`NhAssistantPackageAgent.SubjectSets` with `NhAssistantPackageSubjectSet`, `NhAssistantPackageSubjectSetFilter` and
`NhAssistantPackageSubjectSetOrder`, `NhAssistantPackagePartKinds.SubjectSet`): its name, description, source name,
filters, order and maximum per tick, never the objects it lists; as a folder of files it is
`agents/{agentId}/subject-sets/{name}.json`. The preview reports the part; the import checks it as a save does,
creates it before the triggers that name it, keeps a set the host has with the same definition and changes one only
when an earlier version of the package brought it or the import relinks it. A set whose source the host does not
declare is refused with `assistant-subject-source-not-found`, a set the host has with another definition the
package did not bring with the new code `assistant-subject-set-conflict` (409); then nothing of the package is
imported. A package may lock the set's `description`, `source`, `filters`, `orderBy` and `maxSubjectsPerTick`
(`NhAssistantPackageLockFields.SubjectSet`), which every save of the set keeps; a locked set cannot be removed
(`assistant-package-locked`) until it is unlinked.

| Breaking change | Required action |
| --- | --- |
| The `SubjectSetDefinitions` migrations add the table `AssistantSubjectSetDefinition` on SQL Server and PostgreSQL. | Apply the assistant migrations for your provider, or keep `RunMigrations` on. |
| `NhAssistantAuditEventKind` has the new members `AdminSubjectSetDefinitionChanged` (230) and `AgentSubjectSetRefused` (231). | Add them to an exhaustive mapping of audit kinds in a business audit sink. |
| The agent builder has the tool `builder_save_subject_set`, and its instructions are version 5 of their asset. | Nothing, unless an application pins the builder's tool list or the hash of its instructions. |
| An export of an agent whose live triggers name a subject set as data now carries the set (`subjectSets` with the part `subjectSet:{name}` in its hashes); a host before this version refuses such a package as an unknown property. | Import such packages on hosts of this version; an agent without data sets exports as before. |
| `NhAssistantErrorCodes.SubjectSetConflict` (`assistant-subject-set-conflict`, 409) is new. | Add its text where your application overrides the texts of server codes. |

## @newheap/platform-ai-chat: subject sets in the administration (AO-9)

`nh-assistant-admin` has the section "Subject sets" after "Alerts" (`NhAssistantAdminSubjectSetsComponent`,
`nh-assistant-admin-subject-sets`): the sources the application declares with the fields the gateway offers, the sets
with their filters, order, maximum, the triggers that name them and whether they are in effect, a form that composes
a set from the source's filter and order fields, a preview with the administrator's own rights and the count, the
versions of a set and its removal after an in-page confirmation. The trigger form and the work setup offer a set
composed here only to an agent that works on its objects and say that it is read with the agent's gateway reads.
Models `SubjectSets`, `SubjectSource`, `SubjectSourceField`, `SubjectSet`, `SubjectSetFilter`, `SubjectSetOrder`,
`SubjectSetUse`, `SubjectSetVersion`, `SubjectSetRequest`, `SubjectSetPreview` and `SubjectSetPreviewSubject`,
`RunBlock.definedAsData` and the constant `NH_ASSISTANT_SUBJECT_SET_LIMITS`; `NhAssistantAdminApiService.getSubjectSets`,
`getSubjectSetVersions`, `saveSubjectSet`, `removeSubjectSet` and `previewSubjectSet`; English and Dutch texts and the
messages of the seven new server codes. The mock API takes `admin.subjectSets` with sources, sets and the objects a
preview reads, and its run catalog lists the sets. Agent packages carry the sets an agent's triggers name
(`PackageAgent.subjectSets`, `PackageSubjectSet`, `PackageSubjectSetFilter`, `PackageSubjectSetOrder`, the part kind
`subjectSet` with its lockable fields in `NH_ASSISTANT_PACKAGE_LOCK_FIELDS`); the export dialog offers them for locks
and the import preview names them. The mock's agent packages export, preview, import and lock them as the server
does, and keep the subject sets in a preview's or failed import's snapshot.

| Breaking change | Required action |
|---|---|
| `NhAssistantAdminTab` has the new section `subject-sets`, which `nh-assistant-admin` shows after `alert-kinds`. | Add a case to an exhaustive `switch` over `NhAssistantAdminTab`, for example where a host keeps the section in its URL. |
| `AgentPackagePartKind` has the new kind `subjectSet`, and `NH_ASSISTANT_PACKAGE_LOCK_FIELDS` its entry. | Add the kind to an exhaustive `switch` or `Record` over `AgentPackagePartKind`. |
| The mock API's package preview keeps a refused part's own code next to its field errors, as the server does (only a plain validation failure has none). | Expect the code in a spec that compares a refused part with field errors whole. |
