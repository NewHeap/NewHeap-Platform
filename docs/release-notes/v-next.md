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
