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

## NewHeap.Platform.AI.Chat and NewHeap.Platform.AI.Chat.AspNet: a rights check when a switch goes live (AO-19)

- A switch that lets an agent run a tool without approval goes to shadow, stays above off or goes live only for a
  person who could approve a proposal of that tool by that agent themselves: who passes the tool's approve policies
  (`ApprovalPolicy`, otherwise its authorization policies) and is not shut out by an approval policy of the agent's
  runs (the agent's policy for the tool, each skill's, each trigger's, else `trigger-default`). A policy whose
  approvers are all authorization policies (`NhAiApprovers.Policy`) needs one the person passes; a subject role and
  the initiator can only be decided at a proposal and never refuse. Both are evaluated without a subject: as the
  administration's own policies are (a division policy reads the division the person works in now), otherwise in one
  of the divisions `INhDivisionDirectory` lists. The approval policy selector is not asked.
- Otherwise `PUT admin/agents/{id}/tools/{toolId}/without-approval`, `INhAssistantWithoutApprovalSwitches.SetAsync`
  and the agent builder's `builder_set_switch` refuse the change with the new code
  `assistant-without-approval-not-approver` (`NhAssistantErrorCodes.WithoutApprovalNotApprover`, 403). This covers
  off to shadow, shadow to live and a new daily maximum of a live switch; switching off and lowering from live to
  shadow stay open to everyone, and the platform's own fallback to shadow is exempt.
- The endpoint checks the person of the request and the agent builder the person it acts for, also one the platform
  cannot rebuild, who is refused. An actor the platform knows as no person is application code that decides for
  itself, as under `UseAgentRightsPolicy`. Agent packages and the promotion of a shadow variant carry no switches.
- Switches that are live today stay live; their next change meets the check.

| Breaking change | Required action |
| --- | --- |
| Changing a switch that lets an agent run a tool without approval (to shadow, to live, or a new daily maximum while live) now requires the approval rights of that tool; others get `403 assistant-without-approval-not-approver`. | Let the person who puts switches live hold those rights (the tool's approve policy, and a policy rule of an approval policy that names its approvers by policy only), or ask someone who does; code that seeds a switch in a person's name outside a request needs a person who passes in one of the listed divisions, or an actor the platform knows as no person. |

## NewHeap.Platform.AI.Chat and NewHeap.Platform.AI.Chat.AspNet: decision audit events carry the subject and run (AO-21)

- `AgentToolRanWithoutApproval` now carries `RunId`, `SubjectType` and `SubjectId` of the run whose call a live switch
  ran, as `ApprovalApproved` does; `AgentProposalApprovedWithoutApproval`, `AgentToolWithoutApprovalHeld` and
  `AgentProposalWouldRunWithoutApproval` carried them already and are now proven to.
- `AgentToolWithoutApprovalFellBack` carries the run whose failed, stale or uncertain outcome tipped the fallback, with
  the object of its thread.
- The asker's decision (`ApprovalApproved`, `ApprovalRejected`) and expiry (`ApprovalExpired`) of a consultation's
  proposal in their own chat now name the consulted agent's object, as a decision of that object's approvers does.
- Content-free as before: identifiers only.

## @newheap/platform-ai-chat: a rights check when a switch goes live (AO-19)

- The error code `assistant-without-approval-not-approver` with an English and Dutch message that explains the
  refusal; the switch's change form on the agent's Rollout and next to the numbers says, for a step to shadow or live,
  that only a person who may approve the tool themselves can take it.
- The mock API refuses the tools a scenario names in `admin.withoutApproval.notApproverOf` as the server does: `403`
  for shadow, live and a new maximum while live; switching off and lowering stay open.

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

## NewHeap.Platform.AI.Chat and NewHeap.Platform.AI.Chat.AspNet: a proposal's status without a person, and the end of a deferred proposal in the audit (AO-20)

- `INhAssistantProposalStatus.GetAsync(approvalId, tenantId)` reads a proposal's status by its id for the application's
  own code, without a person, such as a background flow that waits for a proposal: `NhAssistantProposalStatusInfo` with
  the status, whether people may still decide it (`CanBeDecided`), `IsClosed`, the tool, agent, subject, thread, run,
  policy and mode, when it was created, expires, escalated, decided and executed, who decided it,
  `ApprovedWithoutApproval` and the execution's code. Content-free: never the arguments, presentation, reason or
  result. With a tenant it reads that tenant's proposals (and the whole application's when the tenant takes part);
  an unknown id or another tenant's is `assistant-approval-not-found`, never an exception.
- New content-free audit kinds for a deferred proposal nobody decided, with the platform as actor and the run and the
  object as `ApprovalApproved` carries them: `AgentProposalExpired` (260) when its lifetime ends and the policy does not
  escalate it, `AgentProposalEscalated` (261) with the escalation policy as result code when it does, and
  `AgentProposalWithdrawnAfterEscalation` (262) when the escalation ends without a decision. The expiry kinds name what
  the policy did, `withdraw` or `fail-run` (`NhAssistantProposalExpiryActions`). Until now the maintenance recorded an
  expiry only for a consultation's proposal (`ApprovalExpired`, which stays).

## NewHeap.Platform.AI.Chat and NewHeap.Platform.AI.Chat.AspNet: withdraw a step of the application's flow (AO-22)

- `INhAssistantAgentTriggers.WithdrawStepAsync(agentId, idempotencyKey)` withdraws a step that
  `StartAsync(NhAssistantAgentStart)` started with that key, for a flow that is cancelled or timed out, and answers
  `NhAssistantStepWithdrawal` with `NhAssistantStepWithdrawalOutcomes`: `withdrawn` (nothing of the step had run: its
  waiting input is dropped and a queued run of it ends unstarted as `cancelled`), `cancelled` (its run had started and
  ends at its next safe point, as a person's cancel), `already-ended` or `not-found`, never an exception for these.
- A run that ends as `cancelled` signals its end to `INhAssistantAgentRunEndedHandler` as every cancelled run does; a
  step withdrawn before it had a run signals nothing. The key stays used: a later start with it answers `deduplicated`.
- `withdrawn` and `cancelled` are audited as the new kind `AgentStepWithdrawn` (263), by the application, never with the
  key.

| Breaking change | Required action |
| --- | --- |
| `INhAssistantAgentTriggers` has the new member `WithdrawStepAsync(string, string, CancellationToken)`. | Implement it in a hand-written test double of the interface; a substitute needs no change. |

## NewHeap.Platform.AI.Chat and NewHeap.Platform.AI.Chat.AspNet: the executing agent and proposal are known while the application executes (AO-23)

- `NhAssistantExecutionContext.Current` names the agent, its actor, the approved proposal, its tool, run, object and
  tenant, the attempt and whether a live switch approved it, while the platform calls the application's
  `INhAssistantProposalExecutor`, after a person's approval and a switch's alike; it is `null` outside. It is ambient and
  flows into code the executor awaits and into a task it starts inside, not into work stored to run later.
- An event published with `INhAssistantAgentTriggers.PublishAsync` inside that execution, or inside the agent's own tool
  call or rule in a run, carries the agent as `NhAssistantTriggerFilterContext.Cause` (`NhAssistantTriggerCause` with
  `NhAssistantTriggerCauseSources`) into the named filters of trigger events; `NhAssistantTriggerFilterContext.IsOwnChange`
  says whether it is the trigger's own agent on the trigger's subject. Filters that do not read it behave as before.
- An application that built its own cause scope around its executor, or stamps the agent on events it publishes
  in-process, can read `NhAssistantExecutionContext.Current` and let its `not-own-change` filter read
  `ctx.IsOwnChange` instead. Events published elsewhere, such as by a consumer of a message bus, still need the cause
  stamped on them.

## NewHeap.Platform.AI.Chat and NewHeap.Platform.AI.Chat.AspNet: the hashes of a package agent and the code of a result are public (AO-29)

- `NhAssistantAgentPackageFormat.HashesOf(NhAssistantPackageAgent)` returns the SHA-256 of every part an agent of a
  package carries, by part key and ordered by part key: what an export writes as `Hashes`, what an import checks a
  given hash against and what a part's link records. A tool that writes a package fills its hashes with it, and
  operations code compares a package without hashes with `INhAssistantAgentPackages.ReadAsync` through it; it
  follows every part kind the platform adds, so copies of the hashing are no longer needed.
- `NhAssistantResults` is public: `CodeOf(TaskResult)` gives the code of a failed result of the assistant's services
  (the first result item that is no field error, `null` when it names none), `CodeOf(TaskResult, fallback)` a
  fallback instead of `null`, and `FieldErrorsOf(TaskResult)` its field errors by field. An application that answers
  the assistant's refusals in its own channel reads them here instead of walking the result items.

## NewHeap.Platform.AI.Chat and NewHeap.Platform.AI.Chat.AspNet: host-own metadata stays out of an agent package (AO-28)

- `AddAgentMetadata<T>(name, entry => entry.HostOwn())` keeps an entry's values on the host, for data that names
  something of one installation only, such as its own queue, mailbox or account. An agent package export (JSON and the
  folder of files of `export-files`) and `INhAssistantAgentPackages.ReadAsync` leave such values out, so their hashes
  compare the same, and the export names every value it left out in its warnings (`X-NewHeap-Package-Warnings`) with
  the new code `NhAssistantAgentPackageWarnings.HostOwnMetadata` (`host-own-metadata`), the part `metadata:{name}` and
  the exported agent itself as `ReferencedAgentId`.
- An import never writes, links or removes the importing host's value of such an entry. A package from a host that
  does not register the entry so carries it: the preview and the import report the part as `kept-local` with the new
  `NhAssistantAgentPackagePartDto.HostOwn` (`hostOwn`, written only when `true`), also when `Relink` names it, and a
  new agent the import creates gets no value for it. A link an earlier import gave such a part ends with the next
  import of the package, without a `left-behind` report or audit, so the part is never reported as changed or removed.
- `NhAssistantAgentMetadataEntryDto.HostOwn` (the run catalog's `agentMetadata`) and `NhAssistantAgentMetadataDto.HostOwn`
  (`GET admin/agents/{id}/metadata`) say so per entry. Off by default: an entry without `HostOwn()` travels as before.
  No migration, no new error code and no audit kind.

## @newheap/platform-ai-chat: host-own metadata stays out of an agent package (AO-28)

- `AgentMetadataEntry.hostOwn`, `AgentMetadata.hostOwn` and `AgentPackagePart.hostOwn`, and the warning code
  `host-own-metadata` of `AgentPackageWarningCode`.
- The export dialog offers no lock for a value that stays on this host and names such values under "Stays on this
  host"; the import dialog shows such a part as "This host's own", kept as the host has it, without the choice to take
  the package's version, in English and Dutch.
- The mock API's `NhAssistantMockAgentMetadataEntry.hostOwn` plays the server's rules in export, read and import.

## NewHeap.Platform.AI.Chat and NewHeap.Platform.AI.Chat.AspNet: an existing agent joins a package explicitly (AO-27)

- `NhAssistantAgentPackageImportOptions.Join` (`join` in the import and preview options) names agents of the package
  that the host created in the administration and that belong to no package: they join the package with the import.
  Every part of such an agent takes the package's version with the import's validators, locks and rights checks and
  is linked to the package's version, as for an agent of the package; the import is audited as before, each part as
  its save and then `AdminAgentPackageImported`.
- The preview and the import mark the part `agent` of such an agent with the new
  `NhAssistantAgentPackagePartDto.JoinsPackage` (`joinsPackage`, written only when `true`), and also an agent in code
  that the package overlays for the first time, which joined implicitly before as well.
- Without `Join` such an agent still refuses the package with `assistant-agent-exists`, and a `Relink` of the whole
  agent still takes it over, as before; `Join` is the explicit way, `Relink` stays for parts an administrator
  unlinked. An agent of another package must be unlinked first, a host's subject set that differs from the package's
  stays `assistant-subject-set-conflict` unless `Relink` names it, and an id outside the package is the field error
  `join: invalid`. No migration and no audit kind.

## @newheap/platform-ai-chat: an existing agent joins a package explicitly (AO-27)

- `AgentPackageImportOptions.join` and `AgentPackagePart.joinsPackage`.
- The import dialog offers "Let the existing agent join the package" for an agent the host made here outside every
  package and sends it as `join` instead of a `relink` of the whole agent, and shows "Joins the package" for every
  agent the check marks so, in English and Dutch. The options it sends now always carry `join` (`null` without one).
- The mock API plays `join` with the server's rules (`join: invalid`, `joinsPackage`).

| Breaking change | Required action |
| --- | --- |
| The import dialog sends `join` instead of a `relink` of the whole agent to let an existing agent join a package. | Update the server with the library; a host on an older server ignores `join` and still refuses such an agent with `assistant-agent-exists`. |

## NewHeap.Platform.AI.Chat and NewHeap.Platform.AI.Chat.AspNet: a per-call source that lowers running without approval (AO-24)

- `INhAssistantWithoutApprovalModeSource`, registered with `AddWithoutApprovalModeSource<TSource>()` (scoped, several
  allowed), feeds the application's own data into the setting of running without approval for the whole application:
  read for every call, every change of a switch and every view of the administration, it answers the highest
  `NhAssistantWithoutApprovalSetting` the data allows now, or `null`. It only lowers the mode: the mode in effect is
  the strictest of code (`ConfigureWithoutApproval`), configuration (`NewHeap:AI:Assistant:WithoutApproval`) and every
  source. An undefined value counts as `Off`; a source that throws counts as `Off` for that call and is logged as an
  error. The daily maximum keeps its data layer in each switch, and the fallback stays with code and configuration.
- Where the setting is reported, the platform names the layer that lowered it: `NhAssistantWithoutApprovalSettingDto.LoweredBy`
  (`setting.loweredBy` of `GET admin/agents/{id}/without-approval` and `GET admin/without-approval/report`: `code`,
  `configuration` (`NhAssistantWithoutApprovalLayers`) or the source's `Name`), the field error `loweredBy` of
  `409 assistant-without-approval-setting`, and one information line in the host's log per change of the setting in
  effect.
- A source's `Name` is dash-case, at most 64 characters, unique and neither `code` nor `configuration`; the host does
  not start otherwise.
- **An application that feeds its own data into `NhAssistantOptions.WithoutApproval` with a post-configure, a change
  token or a poller should move to a source**: it is read per call without a reload, the administration names it as
  the layer that lowered the setting, and code and configuration stay a ceiling it cannot raise. Without a source
  nothing changes.

## @newheap/platform-ai-chat: the layer that lowered running without approval (AO-24)

- `WithoutApprovalSetting.loweredBy` (`WithoutApprovalSettingLayer`: `code`, `configuration` or the name of the
  application's source). An agent's Rollout and "Ran on its own" say next to the setting what lowered it ("Lowered by
  the application's code", "… this installation's configuration", "… the application's own setting {name}"), in
  English and Dutch.
- The mock API takes `withoutApproval.setting.loweredBy` (`configuration` by default below `allowed`) and answers the
  refusal `assistant-without-approval-setting` with `errors.loweredBy`, as the server does.

## NewHeap.Platform.AI.Chat and NewHeap.Platform.AI.Chat.AspNet: the history of the switches in "Ran on its own" (AO-30)

- `INhAssistantWithoutApprovalReport` and `GET admin/without-approval/report` add `Changes` (`changes`): every version a
  switch for running without approval got within the period, newest first, at most 500
  (`NhAssistantWithoutApprovalReportQuery.MaxChanges`, `ChangesTruncated` when there were more), as
  `NhAssistantWithoutApprovalSwitchChangeDto` with its `Kind` (`NhAssistantWithoutApprovalChangeKinds`: `went-live`,
  `raised-to-shadow`, `lowered`, `fell-back` with the platform's `ReasonCode`, or `changed` when the mode stayed),
  `FromMode` and `ToMode`, `ChangedBy` (`assistant-system` for the platform), `ChangedAt`, the `Reason` and the daily
  maximum next to the previous one. The report's filters narrow it to an agent, a tool and the period.
- It is read from the switches' append-only versions in one query on SQL Server and PostgreSQL: no migration. An
  application that kept its own outbox of switch changes for reporting can read it here instead.

## @newheap/platform-ai-chat: the history of the switches in "Ran on its own" (AO-30)

- "Ran on its own" shows "Changes of the switches": per version what it did ("Went live", "Raised to shadow",
  "Lowered", "Fell back to shadow", "Changed"), from which mode to which, the version, by whom and when, a new daily
  maximum, the platform's reason and the reason given, each opening its switch on the agent's Rollout, in English and
  Dutch.
- `WithoutApprovalReport.changes` and `changesTruncated` with `WithoutApprovalSwitchChange`,
  `WithoutApprovalChangeKind` and `NH_ASSISTANT_WITHOUT_APPROVAL_REPORT_MAX_CHANGES`; the mock API's example carries a
  history of both switches, narrowed by the filters as on the server, or the scenario's
  `withoutApproval.report.changes`.

## NewHeap.Platform.AI.Chat and NewHeap.Platform.AI.Chat.AspNet: a public base address for webhook triggers (AO-25)

- `NewHeap:AI:Assistant:PublicBaseUrl` (`NhAssistantOptions.PublicBaseUrl`) names the public address of the assistant's
  endpoints, route prefix included, such as `https://api.example.com/api/assistant`. The platform then reports the full
  address of every webhook trigger, `{PublicBaseUrl}/triggers/{triggerId}`, next to the path: `Address` of
  `NhAssistantDataTriggerWebhookDto` (the run configuration) and `NhAssistantWebhookSecretDto` (a fetched or rotated
  secret), `WebhookAddress` of `NhAssistantScheduleTriggerDto` (the view "Schedule", webhooks in code included) and of
  `NhAssistantAgentPackagePartDto` (a webhook trigger part of a package preview or import).
- The value is checked when the host starts: an absolute https URL without a query, a fragment or user information,
  or http on a loopback host outside Production; anything else stops the host. Without the key nothing changes.
- **An application whose API lives at another address than its administration, or behind a proxy that rewrites the
  path, should set it**, so administrators hand calling systems the right address.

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
