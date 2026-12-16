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
