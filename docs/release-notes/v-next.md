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
