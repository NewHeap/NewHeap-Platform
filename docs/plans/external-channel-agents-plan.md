# Agents in External Channels Plan

Applications want people to reach their agents from the chat tools they already use. A first consumer, Companist,
wants it for Microsoft Teams: a person's own chat with the assistant, and agents in a Teams channel or group chat
that many people read. The transport (Teams, WhatsApp, Slack) stays in the application: it owns the provider's
registration, payloads, identities of senders and delivery. What every application needs on top of a transport
belongs here.

A person's own chat already works from another channel: `INhAssistantConversationTurns` runs a person's turn from
the application's own channel, and the sample shows it with a messaging channel. A channel that many people read
does not work yet:

- **A shared conversation cannot be reached from a channel.** An agent thread is the conversation that fits: one
  per agent and subject, owned by nobody, and the subject's access resolver decides who reads it, who types in it
  and who decides its proposals. `INhAssistantConversationTurns` serves chats only; a thread answers
  `assistant-conversation-not-found`. A shared chat does not fit: at most 20 participants who joined by link,
  invitation or subject, and every person runs their own turns with their own rights.
- **What an answer shows is decided by the sender, not by the audience.** In a shared chat a person's turn uses
  that person's rights, so a manager's question shows the whole channel what only the manager may see. In an agent
  thread the agent's run settings decide, which fits the audience, but a tool with an effect then runs on the agent's
  rights for anyone the resolver lets type.
- **Every author must be a person the application knows.** `SendAsync` takes an `NhAssistantDecidingPerson`
  (principal and actor id). A Teams channel has members who have no account in the application, and they read
  and write there all the same.
- **A thread only takes messages that start a turn.** An agent that joins in without being addressed needs the
  channel's other messages as context, and its own rules to decide whether to answer.
- **The channel a message came from is only in the audit** (`NhAssistantAuditEvent.Channel`), not on the
  conversation or its messages, so the web app cannot show that a message came from Teams.
- **An application learns of an answer only by asking.** `WaitAsync` waits within a request; a consumer that
  delivers answers which outlive the request polls. There is no signal when a chat or thread it serves gets an
  assistant message, a question or a decision request.

This plan closes these gaps in the libraries, so every application with a transport gets them by configuration.
It is a plan, not usage documentation. Once it is built, the guidance rules, the release notes and the sample cases
are authoritative.

## Status

Proposed on 2026-12-17. Lars chose for Companist on 2026-12-17 that anyone in a channel may address the agent,
also people the application does not know, and that the agent works on its own rights for now. That settles EC-2 as
(b) for now and adds EC-6. Lars also chose an agent that joins in without being addressed, set per channel and
off by default; that adds EC-7. Decided by Lars on 2026-12-17: EC-1, EC-3, EC-4 and EC-5 as advised; to be built in
trains A and B. The Companist part is in Dutch in `Companist/plans/teams-agents-plan.md`
(outside git); its step 1 (a person's own Teams chat) needs nothing from this plan, its step 2 (agents in
channels) needs train A, its step 3 (agents that post on their own) uses train B.

Names of new methods, options, configuration keys and codes are suggestions for the lanes.

## Proposed decisions

| # | Decision | Train |
| --- | --- | --- |
| EC-1 | A channel conversation is an agent thread on a subject the application defines; the server API serves threads | A |
| EC-2 | In a turn that came through a channel, the agent's run settings decide; checking the sender as well can come later (chosen for now: (b)) | none now |
| EC-3 | The channel is kept on each message and shown | A |
| EC-4 | A delivery signal for conversations an application serves through a channel | B |
| EC-5 | Agent output to a channel uses the existing run-ended and notification seams; no audience target | none |
| EC-6 | A sender the application does not know writes as an external author; the turn runs on the agent | A |
| EC-7 | Messages that reach a channel thread without addressing the agent are kept as context; the agent's rules decide whether it joins in | A |

## What exists and is reused

| Need | Exists |
| --- | --- |
| A person's turn from the application's own channel | `INhAssistantConversationTurns`: `SendAsync`, `DecideAsync`, `AnswerAsync`, `WaitAsync`, with `NhAssistantConversationTurnOptions(Channel)`, `ClientMessageId` against repeated deliveries and `KeepTurnAfterCallerLeaves` |
| A conversation many people share, without an owner | Agent threads (consumer guide, "Agent threads"): one per agent and subject; the subject's access resolver decides read, type and decide; live updates follow the same rule |
| The agent's own rights | `Accountability`, `Grant`, `ActWithAccountableRights`; grant sources `Agent`, `Delegated`, `DelegatedRead`, `Accountable`; `DelegateFromInitiator` only while the initiator is the only author of the turn |
| A decision from outside the browser | `INhAssistantProposalDecisionService.GetDecisionFactsAsync` and `DecideAsync(person, approvalId, expectedProposalHash, decision, channel, idempotencyKey)` for deferred proposals of agent runs |
| Run results | `AddRunEndedHandler<T>(filter)` with `NhAssistantAgentRunFacts` (`Summary`, `Result`, `ResultJson`) |
| Pending decisions to people | `INhAssistantAgentNotificationChannel` with `INhAssistantAgentNotificationPolicy` |
| Sample | `SampleAssistantMessagingChannel.cs` (SPM-332, 341, 358, 380, 381, 383) and `SampleApprovalReplyChannel.cs` (SPM-268, 271, 357) |

Not in the Platform, and not proposed: a provider SDK (Teams, Slack, Bot Framework, Microsoft 365 Agents SDK),
identities of external senders, cards in a provider's format, and the binding of a provider's channel to an agent.
The application owns those; `GetDecisionFactsAsync` gives it what a card needs.

## What an application chooses at setup

Code sets the ceiling, configuration chooses within it per installation, and the administration chooses within both.
A layer never widens the one above it.

| Setting | Code | Configuration | Administration |
| --- | --- | --- | --- |
| Threads reachable from channels | `UseChannelThreads(t => ...)`: which agents (`ForAgent(id)`), which subject types, which channel names | per installation off | the application's own binding of a provider channel to an agent |
| External authors | `AllowExternalAuthors(limits)` per agent of `UseChannelThreads`: turns per audience per day, message size | per installation off | the application's binding decides per channel whether unknown senders, and guests, may write |
| Joining in | `AllowContextMessages(limits)` per agent of `UseChannelThreads`: context messages per audience per day, message size | per installation off | the application's binding decides per channel; the agent's rules decide per message |
| Delivery signal | `AddConversationDeliveryHandler<T>(filter)` | none | none |

Without `UseChannelThreads` nothing changes: `INhAssistantConversationTurns` refuses threads as it does today.

## Choices

### A. Channel conversations

#### EC-1. A channel conversation is an agent thread

- **(a) An agent thread on a subject the application defines, served by the server API (advice).**
  - The application registers a subject type for a conversation in its channel, for example one subject per Teams
    reply chain, with an access resolver as for any subject. The resolver decides who in the web app reads the
    thread, who may type in it and who decides its proposals. A provider channel's members are never participants.
  - `INhAssistantConversationTurns` serves threads of the agents and subject types `UseChannelThreads` names. New:
    `OpenThreadAsync(person, agentId, subject)` finds or opens the thread and checks the person's role, so the
    application never needs a conversation id before the first message.
  - A thread turn sent this way follows the thread rules: the sender is the initiator, approvals are inline, and a
    message while a run is active waits for the next run (the result says so, as `202 Accepted` does).
    `KeepTurnAfterCallerLeaves` applies as in a chat, because the channel's request ends long before the turn.
  - `DecideAsync` and `AnswerAsync` serve the same threads, so a card in the channel decides an inline proposal
    of a thread turn; who may decide stays the resolver's answer.
  - An agent's thread gets one history for the whole reply chain, with authors as `[name] text`.
- **(b) A new conversation kind `channel`** with an audience key and a resolver of its own. Duplicates what threads
  and subject resolvers already do, including live updates and read rules.
- **(c) A shared chat with participants the server adds per sender.** Capped at 20, every turn on the sender's
  rights (see EC-2), and participants imply that a person chose to share.

#### EC-2. Rights in a turn that came through a channel

The answer goes to everyone in the channel, also to people the application does not know. What the agent may show
must therefore follow the agent, not the person who asked.

**Chosen for Companist on 2026-12-17: (b) for now.** With external authors (EC-6) there is often no sender whose
rights could be checked. Companist's changes are proposals that a person with the right decides, and they run as
that person. (a) stays the option for later, for senders the application knows.

- **(a) Shows what the agent may see; changes only what the sender may change too (the advice; later).**
  - Reads and answers use the agent's run settings (its grants or accountable rights), as thread turns do now.
    `DelegateFromInitiator` never applies in a channel turn, also when the sender is the only author.
  - A tool with an effect runs, or becomes a proposal that can be approved, only when the sender may use it as
    well: the application's `INhAiPrincipalFactory` rebuilds the sender and the tool's policy is checked for both.
    When the sender may not, the tool answers the model with a refusal code
    (`assistant-channel-sender-not-allowed`), so the agent can say so.
  - Whoever approves an inline proposal from a channel turn must also pass the tool's policy, as today.
  - An agent that `UseChannelThreads` names keeps threads, so it is configured with `ConfigureAgent` and is not
    `ChatOnly`; a start-up check refuses a `ChatOnly` agent and one with `DelegateFromInitiator`.
- **(b) Thread rules as they are (chosen for now).** Reads and changes use the agent's run settings. A change that
  needs approval is decided by a person to whom the resolver gives that role. The start-up checks of (a) apply all
  the same: no `ChatOnly` agent, and none with `DelegateFromInitiator`, because a channel turn must never lend the
  rights of whoever happened to write. Simple, but each application must make sure that its agent's changes without
  approval suit anyone in the channel.
- **(c) The sender's rights, as in a shared chat.** Leaks what the sender may see to the whole channel.

#### EC-3. The channel on each message

- **(a) A nullable `Channel` (at most 40 characters) on `AssistantMessage`, set from the turn options (advice).**
  The conversation and thread DTOs and `@newheap/platform-ai-chat` show a small "via Teams" label per message,
  with the channel's display name from the application. A migration in each provider project.
- **(b) The audit only, as today.** The web app cannot show where a message came from.

#### EC-6. A sender the application does not know

- **(a) An external author; the turn runs on the agent (advice).**
  - `SendAsync` and the thread variants of EC-1 accept an `NhAssistantExternalAuthor(Channel, ExternalId,
    DisplayName)` instead of a person, for agents that `AllowExternalAuthors` names. The application vouches that
    its channel delivered the message; it is never a sign-in.
  - The message keeps that author: no actor id, but the channel, external id and display name. The model sees it as
    `[name] text`, like any other author.
  - The turn has no person, so nothing is delegated and no person's budget applies; the agent's budget and the
    limit per audience do. The audit records the external author.
  - An external author can neither decide nor answer a question meant for a person, because `DecideAsync` needs a
    person. A proposal from such a turn waits for a person to whom the resolver gives the deciding role, in the
    channel or in the web app.
  - When the same external id is later linked to a person, the earlier messages keep their external author. No
    history is rewritten.
- **(b) The application maps every unknown sender to one actor of its own**, such as a technical account per
  channel. No Platform change, but history and audit then show that account instead of the person, and the model
  cannot tell writers apart unless the application puts the names into the text.
- **(c) Only senders the application knows.** That was the advice to Companist; Lars chose otherwise.

#### EC-7. Joining in without being addressed

- **(a) Context messages in the thread; the agent's own trigger decides (advice).**
  - New: `PostContextAsync(author, threadId, message)` on the server API keeps a message in a channel thread without
    starting a turn. The author is a person or an external author (EC-6); `ClientMessageId` holds repeats off.
  - The application raises its own event for the message, as for any event trigger (`AddTrigger<TEvent>`), with the
    thread's subject. The agent's rules (a code rule or a rule script) decide cheaply whether to join in, and only
    then hand over to the model (`HandOver`). The run answers in its own thread, so the answer reaches the channel
    through the run-ended handler or EC-4.
  - The model sees context messages as history, as `[name] text`, within the thread's history limits.
  - A context message never decides or answers anything; it is text.
- **(b) The application keeps unaddressed messages itself.** When its own rule decides to join in, it sends one turn
  that quotes the recent messages. No Platform change, but the thread loses the conversation around the answer, and
  the web app shows only the quoted part.

### B. Delivery

#### EC-4. A delivery signal

- **(a) `AddConversationDeliveryHandler<T>(filter)` (advice).** After commit, the Platform calls the handler for a
  chat or thread that a turn reached through `INhAssistantConversationTurns`, when it gets an assistant message, a
  question or a decision request, and when the turn ends. The call carries the conversation, the channel of the
  turn, a sequence number per conversation and the content as the turn's own reader may see it. Delivery is at
  least once from an outbox; a failing handler never fails the turn; the sequence lets the application deliver in
  order and drop repeats. `WaitAsync` and polling stay.
- **(b) Polling only.** Works, as Companist's WhatsApp channel shows (a 50-second wait, then a poll every
  30 seconds), but a reply in a Teams thread then comes up to half a minute late.

#### EC-5. Agent output to a channel

- **(a) No change (advice).** An agent that posts in a channel on its own does so through the application: a
  run-ended handler sends the result, and a notification channel sends the pending decisions, both to the channel
  the application bound to that agent. The application fetches what a card needs with `GetDecisionFactsAsync`.
- **(b) Audience targets in the notification policy.** Recipients would be a channel instead of actor ids. Only
  worth it when a second application needs it.

## Rules for all of it

- Off unless code turns it on; an application that does nothing sees no change.
- No provider names in the libraries' types; `teams` and `whatsapp` are only channel strings the application passes.
- Expected outcomes return `TaskResult` with stable codes; exceptions are for bugs and infrastructure.
- Schema changes go into the SQL Server and PostgreSQL provider projects, each with its own evidence.
- Every public change lands with a sample case, guidance rules, a regression test and a release-notes row.

## Trains and lanes

### Train A: channel threads (EC-1, EC-3, EC-6, EC-7)

| Lane | Content | Merges |
| --- | --- | --- |
| CT | `UseChannelThreads`, `OpenThreadAsync`, threads in `SendAsync`, `DecideAsync`, `AnswerAsync` and `WaitAsync`, `KeepTurnAfterCallerLeaves` for thread turns | first |
| CX | EC-6: external authors on messages and turns, `AllowExternalAuthors` with its limits; the start-up checks of EC-2 | after CT |
| CM | EC-3: `AssistantMessage.Channel`, migrations in both providers, DTOs, the label in `@newheap/platform-ai-chat` | parallel to CX; one migration with CX's author columns |
| CL | EC-7: `PostContextAsync`, context messages in the thread's history, `AllowContextMessages` and its limit | after CT |
| CS | Sample: a team channel next to the messaging channel; cases, guidance rules, public API snapshot | last |

### Train B: delivery (EC-4)

| Lane | Content | Merges |
| --- | --- | --- |
| DS | The delivery handler with its outbox, sequence and filter; sample and cases | alone |

## What the sample proves

- Two people write in one team channel thread of the sample's project agent; both see one history with authors.
- In the web app, a person whom the project's resolver gives no role cannot type; in the channel, the sample's
  binding decides whether unknown senders write.
- The answer shows what the agent may read, also when the sender may read more or less.
- A sender the sample does not know writes as an external author; the model sees the name; the turn runs on the
  agent's budget, and the limit per audience refuses the turn after the last one allowed.
- A change asked in the channel becomes a proposal that only a person with the role decides, also from outside the
  browser; the external author cannot decide.
- A message while a run is active waits for the next run.
- In a channel where joining in is on, a message without a mention is kept as context. The sample's rule joins in on a
  question about a project and stays out of small talk; the answer shows in the thread.
- Messages carry the channel; the web app shows it.
- Train B: the handler receives every assistant message once per sequence, in order, also after a retry.
- On SQL Server and PostgreSQL.

## To settle in the lanes

- How a thread that only a channel uses is found in the web app (the subject's own page, or a list of an agent's
  threads per subject type).
- How much of a long reply chain the model sees; a channel thread can run for months.
- Whether a known sender's budget also counts in a channel turn; an external author's turn uses the agent's (EC-6).
- The language of an answer in a channel with people of several languages.

## Read for this plan

`NhAssistantConversationTurns.cs` (only chats served), `NhAssistantConversations.cs`, `AssistantEntities.cs`
(conversation, message, approval), `AssistantCollaborationEntities.cs`, `NhAssistantConstants.cs` (kinds,
participant sources), `NhAssistantLimits.cs` (`MaxParticipantsPerConversation`), `NhAssistantAgentRuns.cs`
(`ChatOnly`, `Accountability`, `Grant`, `DelegateFromInitiator`, `ActWithAccountableRights`),
`NhAssistantTurnRunner.cs` (when rights are delegated), `NhAssistantAgentTriggers.cs`,
`NhAssistantProposalDecisionService.cs`, `NhAssistantAgentNotifications.cs`, `NhAssistantRunEndedSignals.cs`,
`docs/consumer-guide/ai-assistant.md` ("Agent threads", the shared-chat rules and the live-update read rule), and the
sample's `SampleAssistantMessagingChannel.cs` and `SampleApprovalReplyChannel.cs`.

## Lane choices

Train A (lanes CT, CX, CM, CL and CS, built in one lane on `feat/channel-threads`, 2026-12-17).

| # | Choice | Status |
| --- | --- | --- |
| CT1 | The "audience" of the limits is the channel thread (agent and subject) per UTC day: `NhAssistantChannelLimits(PerThreadPerDay, MaxMessageChars)`. The count of external turns includes their messages that still wait for a run. The count takes no lock, so deliveries at the same moment may pass it by a few. | for Lars to review |
| CT2 | `AssistantMessage.Channel` (and `AssistantQueuedInput.Channel`) holds 50 characters, the existing maximum of a channel code (`NhAssistantDecisionChannels.MaxLength`, now also `NhAssistantChannels.MaxLength`), not 40, so every channel the turn options accept fits. | for Lars to review |
| CT3 | The name people see comes from `UseChannelThreads(...).Channel(code, name)`, one plain string (a product name). The DTOs carry `channelName` only for a named channel, and the Angular label shows only then, so the existing `messaging-chat` channel of a chat stores its channel but shows no label until the application names it. | for Lars to review |
| CT4 | `Channel(...)` also limits which channels reach threads: a turn through another channel finds the thread unknown (`assistant-conversation-not-found`, as without `UseChannelThreads`); `OpenThreadAsync` answers the new `assistant-channel-thread-unavailable` (404). `WaitAsync` reads a channel thread through any named channel. Shadow threads are never reached. | for Lars to review |
| CT5 | `OpenThreadAsync` for a person follows `POST threads/open`: a reader finds an existing thread, opening a new one needs the start rule (K9). For an external author it opens without a person's start rule, but refuses an agent in shadow and one that does not work on the subject; `NhAssistantExternalAuthor.TenantId` names the tenant of the application's binding. | for Lars to review |
| CT6 | Every channel turn runs with the agent's own rights only (`AgentRightsOnly`), so no delegation happens even when an administrator changes the run settings at runtime, next to the start-up check of `DelegateFromInitiator`. | for Lars to review |
| CT7 | The result of a channel turn leaves out what a call returned with the agent's own rights, the accountable account's or a delegated read (shown as restricted), because everyone in the channel reads it; the thread in the web app keeps its existing per-reader shielding. | for Lars to review |
| CT8 | `INhAssistantConversations` (`GetAsync`, `ListAsync`, `UploadAsync`) still serves chats only. A channel reads a thread through the turn results and `WaitAsync`; the web app finds a channel thread on the subject's own page (`threads/open`, subject work), as any agent thread. | for Lars to review |
| CX1 | A message of an external author to a busy thread waits for the next run without the start rule's clearance: the `queued-message` fire carries the external author and no initiator; `FireAsync` refuses an external author next to an initiator or on another trigger. | for Lars to review |
| CX2 | An approver's decision of an external author's inline proposal continues the turn for the agent (no initiator), through the channel and through the web endpoint alike; for a person's turn nothing changes. | for Lars to review |
| CX3 | An external author attaches no files (`assistant-files-not-accepted`); a page (`ClientContext`) is accepted as for a person. The model reads the normalized name, made distinct from people's names with a suffix, and "Guest" without one. The audit records the external id only, never the name. | for Lars to review |
| CX4 | A known sender's turn in a channel thread keeps the person's budget, as a person's thread turn does today; only an external author's turn uses the agent's (to settle item of the plan). | for Lars to review |
| CL1 | A context message needs the participant role of a person (as typing), is text only (no files, no page), and of an external author also needs `AllowExternalAuthors`. It is stored without a turn (`TurnId` null, `IsContext`), shows in the history within the existing history limits, and a repeated `ClientMessageId` is refused against messages and waiting inputs. | for Lars to review |
| CL2 | A long reply chain uses the existing history limits (`MaxHistoryMessages` and the profile's input budget); nothing new is added for months-long threads, and the answer's language is the turn's `Language`, as for every turn (to settle items of the plan). | for Lars to review |
| CL3 | No configuration switch per installation is built in train A: an installation that should not reach threads leaves out its binding, or the application leaves out `UseChannelThreads`. | for Lars to review |
| CS1 | The sample uses one subject per project (the project), not one per reply chain, a binding token instead of a stored binding (project, division, thread, guests, joining in), fake sender ids `user:{id}` for people of the application, and lets only the project's approver bind. Its channel agent has no grant on the division search, so a channel turn shows only what the agent may read. | for Lars to review |
| CS2 | The sample cases are SPM-421 and SPM-422; a sibling lane may number its cases the same, which the merge renumbers. | for Lars to review |
