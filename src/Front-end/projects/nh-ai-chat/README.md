# @newheap/platform-ai-chat

Angular assistant panel for NewHeap AI chat endpoints with streaming, tool-call and approval cards.

The package talks to the assistant HTTP API of `NewHeap.Platform.AI.Chat.AspNet`
(`MapNewHeapAssistant("/api/assistant")`): it lists agents and conversations,
streams turns as server-sent events, shows tool calls, and pauses mutations on an
approval card until the user approves or rejects them. It has no dependency on
ng-bootstrap or on a specific authentication library; the host supplies the token
and the access decision.

## Installation

The package is public on npmjs.org and installs without a registry token. An optional project `.npmrc` can make the public source explicit:

```text
registry=https://registry.npmjs.org/
@newheap:registry=https://registry.npmjs.org/
```

Install the package with its peer dependencies:

```bash
npm install @newheap/platform-ai-chat @angular/cdk @angular/router marked dompurify html2canvas
```

View available versions on [npmjs.org](https://www.npmjs.com/package/@newheap/platform-ai-chat). For NuGet, npm and AI-plugin installation, see [Consume public packages](../../../../docs/how-to/consume-public-packages.md).

Peer dependencies: Angular `^20.3.28 || ^21.0.0 || ^22.0.0` (`@angular/core`, `@angular/common`, `@angular/router`),
`@angular/cdk` `^20.2.14 || ^21.0.0 || ^22.0.0`, `@ngx-translate/core` `^17.0.0 || ^18.0.0`, `marked` `^18.0.0`,
`dompurify` `^3.4.0`, `html2canvas` `^1.4.1` and `rxjs` `~7.8.0`.

Set `screenshots: true` in the assistant config to offer **Share page** for agents accepting
PNG uploads. The AI can also call `request_page_screenshot` to open the same consent dialog
with a reason. This is offered only for the sending browser's current message turn; history,
other participants, queued messages and resumed turns never reopen a request. The renderer
loads only after explicit capture consent. Preparing and capturing
states lead to a local preview; **Share with AI** uploads through the normal attachment flow,
and the next message sends it. Cancel discards the image. The current viewport is captured,
with a 1920-pixel maximum edge, excluding the chat, password fields and elements marked
`data-nh-assistant-screenshot-exclude`. DOM rendering may omit embedded content or visual
effects, so the user always reviews the image. Navigation, changing chat or losing access
clears it. The host must enable image-capable uploads/models and retain the normal file policies.

The panel is a CDK overlay. Load the CDK overlay styles once, for example in
`angular.json`:

```json
"styles": [
  "node_modules/@angular/cdk/overlay-prebuilt.css",
  "src/styles.scss"
]
```

## Providers

Register the assistant once in the root providers:

```typescript
import { ApplicationConfig, Injectable, inject } from '@angular/core';
import { NhAssistantAccessPolicy, provideNhAssistant } from '@newheap/platform-ai-chat';
import { map } from 'rxjs';

@Injectable()
export class AssistantAccessPolicy implements NhAssistantAccessPolicy {
  private readonly auth = inject(AppAuthService);

  canUse() {
    return this.auth.authSubject.pipe(map(() => this.auth.isOnePermissionGranted(['app.assistant.access'])));
  }
}

export const appConfig: ApplicationConfig = {
  providers: [
    provideNhAssistant({
      apiBaseUrl: environment.api.baseUrl + '/assistant',
      getAccessToken: () => inject(AppAuthService).getAuthorization()?.token ?? null,
      accessPolicy: AssistantAccessPolicy,
      defaultAgentId: 'order-assistant',
      adminRoute: '/admin/assistant'
    })
  ]
};
```

| Option | Default | Meaning |
| --- | --- | --- |
| `apiBaseUrl` | required | Base URL of the assistant endpoints. |
| `getAccessToken` | required | Returns the bearer token or `null`. Runs in the assistant's injection context before every request, so it may use `inject(...)`. |
| `getRequestHeaders` | none | Returns extra headers for every request and the live connection, for example `{ 'X-NH-ActiveDivisionId': divisionId }`. The library keeps `Authorization`, `Accept`, `Accept-Language` and `Content-Type`. Browsers do not send these headers with WebSockets; see `getHubQueryParameters`. |
| `getHubQueryParameters` | none | Returns query parameters for the live-update hub URL, for values the hub needs that WebSockets and server-sent events cannot carry as headers, for example `{ divisionId }`, which the NewHeap JWT handler copies to `X-NH-ActiveDivisionId` on `/hub` paths. Runs in the assistant's injection context when the connection starts; `access_token`, `id` and `negotiateVersion` are reserved. Never return a secret. |
| `accessPolicy` | always allowed | Injectable class whose `canUse()` returns a boolean or an observable. |
| `defaultAgentId` | first agent | Agent selected for new conversations. |
| `translations` | `'bundled'` | `'bundled'` merges the library's `en` and `nl` texts into `TranslateService`; `'host'` leaves all texts to the host. |
| `getPageContext` | none | Returns what the user has open (`{ route, title?, entities? }`). Runs in the assistant's injection context when the panel opens and before every message; see [Page context](#page-context). |
| `adminRoute` | none | Router link of the host's administration page. The panel links to it only when the server reports `canAdminister`. |
| `markdown` | `{ enabled: true }` | Renders assistant text as sanitized Markdown; `false` shows plain text. |

Requests use `fetch` instead of the host's `HttpClient`, because `EventSource`
cannot send an `Authorization` header and streamed responses must bypass response
interceptors. Every request carries `Authorization: Bearer <token>` when a token
exists and `Accept-Language` from `TranslateService`.

## Host integration

Place the launcher in the header and one panel in the layout:

```html
<header>
  <nh-assistant-launcher />
</header>
<router-outlet />
<nh-assistant-panel />
```

The launcher renders nothing while `GET status` reports `enabled: false`, the
endpoint is unavailable, or the access policy denies the user. It shows a badge
when a conversation waits for approval. Projected content replaces its default
icon. Other components open the panel through `NhAssistantPanelService`:

```typescript
inject(NhAssistantPanelService).open(conversationId);
```

The drawer is 420 px wide on the right and fills the screen below 600 px. Escape
closes it and focus returns to the element that opened it.

For long sessions, a page of the application can show the same chat in place; keep the
one drawer panel in the layout:

```html
<nh-assistant-panel
  mode="page"
  conversationList="panel"
  [(conversationsOpen)]="conversationsOpen"
  [beforeSubmit]="beforeSubmit">
  <app-topic-bar nhAssistantAboveThread />
  <app-choice-bar nhAssistantAboveComposer />
  <app-chat-start nhAssistantEmptyState />
</nh-assistant-panel>
```

While a page panel shows, `NhAssistantPanelService.open(conversationId)`, `{ agentId }` and
`{ draft }` act on it and the drawer stays closed (`pagePanelShown()`); an open drawer closes
when the page shows. Each panel tells the store whether it shows the open thread
(`NhAssistantStore.registerThreadSurface`, `threadInView()`), so the conversation is marked as
read while any of them shows it. `conversationsOpen` opens the conversation list from the
host, two-way; `conversationList="none"` leaves the list and its button out for a host that
lists the conversations itself. Content with `nhAssistantAboveThread` or
`nhAssistantAboveComposer` shows above the thread or the composer, in a page and in the
drawer, and content with `nhAssistantEmptyState` takes the place of the panel's own empty
state while the conversation has no messages. `beforeSubmit` receives each message (`NhAssistantOutgoingMessage`) before it goes:
`true` sends it, `false` keeps it in the composer for the host, which then sends or changes it
through the store. The list beside the thread has the class `nh-assistant-sidebar`.

The panel's composer stays editable while a turn runs or waits for approval. Enter
adds follow-ups to a visible FIFO queue; they send after the current turn finishes.
Queued messages can be edited or removed without replacing the current draft.
**Steer now** prioritizes one message, cancels the current turn and waits for confirmed
idle state before sending the correction in the same conversation. It does not modify
a running model request or approve tools. Stop pauses the queue; **Resume queue** is
explicit after Stop or failure. Failed sends stay queued for retry. Queues retain the
original conversation and page context, continue when the drawer closes or another
conversation opens, and live only in this tab's memory. They clear on account changes,
loss of access, deletion or leaving a conversation. Standalone composers preserve their
default behavior; opt into the extra send button with `[queueWhileBusy]="true"` and
connect it to `NhAssistantStore.submit` using `canSubmit`.
A failed turn leaves the conversation open, as on the server: the error bar keeps the
translated failure and the next message starts a new turn in the same conversation or agent
thread. While nothing is queued, that message is sent directly even with the error bar shown.
A reopened conversation whose last turn failed says that the last answer could not be
completed. Only an archived conversation is closed for new messages.
Explicit send returns focus to the
editor. Automatic focus restoration happens only when a disappearing composer control
owned focus, never after the user chose another control, and is skipped for coarse
pointer devices to avoid opening a mobile keyboard unexpectedly.

Approval cards use optional trusted server `presentation` for the friendly tool name,
summary and named fields. Without it—including stored events from an older server—they
show a localized generic explanation. Tool ids, scope targets and bounded, redacted
argument previews stay inside collapsed technical details and never become the
authorization basis.

In a chat only the person whose turn waits decides its approval. In an agent thread
(`conversation.kind === 'thread'`) the subject's approvers decide, and several proposals
can wait at once: the server reports in `conversation.thread.decisions` whether the
caller may decide each one. `NhAssistantStore.approvalRights` turns that into a right per
approval card, `decide(decision, reason, approvalId)` decides a run's proposal with its
proposal hash through `POST approvals/{id}/decisions` and reloads the thread, and cards
the caller may not decide say who does (`waitingFor`: an approver, or another approver
under four-eyes). Messages a trigger wrote (`authorKind: 'trigger'`) read as an event, and
messages the application posted (`role: 'application'`) as the application's, with their sender,
title, Markdown text and a link within the application or to an `https` address.
Custom layouts pass `[approvalRights]` to `nh-assistant-thread` and handle
`(approvalChoice)`, which carries the approval id.

A question an agent asked with `ask_question` (`run.AllowQuestions()` on the server) shows as
`nh-assistant-question-card`: the person it is addressed to gets a button per choice, everyone else
reads it with whom it waits for. The turn waits for the answer as for an approval
(`conversation.pendingQuestion`); the thread emits `(questionAnswer)` for the addressee and the panel
calls `NhAssistantStore.answerQuestion`, which streams the resumed turn. An agent message of a chat
with `run.SkillsInChat()` names the skill it worked in (`message.skillId`).

The plan an agent keeps with `update_plan` (`run.KeepPlan()` on the server) shows in its message as
`nh-assistant-plan`: a checklist with the current step marked and completed steps struck through,
every step as plain text. `plan.updated` replaces it with each snapshot, also from live updates, and
`nh-assistant-run-result` shows a run's last plan (`AgentRunResult.plan`).

A tool call whose agent proposal closed without running no longer waits: it ends as
`rejected`, as `not-executed` when the proposal expired, was withdrawn or became stale, or as
`failed` when its execution failed before it started, with the result code
`assistant-proposal-<status>`, for example `assistant-proposal-expired`. The tool-call card and
group show `not-executed` as a finished call that did not run, never as waiting.

`NhAssistantStore` exposes the state as signals (`enabled`, `agents`,
`conversations`, `activeConversation`, `streaming`, `pendingApproval`, `approvalRights`,
`error` and more) and the actions `send`, `submit`, `pauseQueue`, `resumeQueue`,
`updateQueuedMessage`, `removeQueuedMessage`, `steerQueuedMessage`, `decide`, `cancel`, `openConversation`,
`startNewConversation` and `selectAgent`. The building blocks
`nh-assistant-thread`, `nh-assistant-composer`, `nh-assistant-conversation-list`,
`nh-assistant-tool-call-card`, `nh-assistant-approval-card` and
`nh-assistant-agent-picker` are exported for custom layouts. All components are
standalone and use `OnPush`.

Approval cards show a field of an update with what it holds now and what it gets
(`currentValue`, `change`), each labelled and with the change in words, through
`nh-assistant-presentation-fields`. A call the server presented
(`ToolCallPart.resultPresentation`) keeps a result card visible under its tool group:
`nh-assistant-tool-result-card` by default, or the application's own standalone
component for the tool:

```ts
provideNhAssistantToolResultRenderers({ toolId: 'projects.search', component: ProjectSearchResultComponent })
```

The component injects `NhAssistantToolResult` and reads its `presentation` signal: the
trusted card the server's presenter wrote, never the call's raw result or arguments.
Links in such a component use `--nh-assistant-link` (see [Theme](#theme)).

Cards that are rarely on screen load on first use, in chunks of their own, so they stay
out of the application's initial bundle: `nh-assistant-plan`,
`nh-assistant-elicitation-card`, `nh-assistant-tool-result-card` and
`nh-assistant-presentation-fields`. Until a card has arrived, and on the server, an empty
box of about its height holds its place; the thread loads them while the browser is idle
once it shows. A spec that reads such a card renders its defer block first:

```ts
fixture.detectChanges();
for (const block of await fixture.getDeferBlocks()) {
  await block.render(DeferBlockState.Complete);
}
```

The panel selects the assistant in the prompt bar below the message field, alongside
the send/stop action. The picker is hidden when only one assistant is available;
that assistant stays automatically selected. Custom composer layouts can project controls marked with
`nhAssistantComposerControls`; use `[compact]="true"` on `nh-assistant-agent-picker`
for the same appearance. Capability information stays available in its tooltip and
accessible description. Changing the agent keeps the draft and selects the agent for
the next new conversation.

Assistant text is rendered as Markdown with `marked` and sanitized with DOMPurify
against a small allow-list. Inline HTML in model text is shown as text, images
render as their alt text, `javascript:` and `data:` links lose their target, and
links open in a new tab with `rel="noopener noreferrer"`.

## Page context

With `getPageContext` every message carries what the user has open, so the model can
answer "this project" without asking:

```typescript
getPageContext: () => inject(CurrentPage).value() ?? { route: inject(Router).url, title: inject(Title).getTitle() }
```

```typescript
// On a project page
this.currentPage.set({
  route: `/projects/${project.key}`,
  title: project.name,
  entities: [{ type: 'project', id: project.key, label: `Project ${project.key}` }]
});
```

The library validates and truncates the result: route at most 200 characters, title
and labels at most 120, at most five entities with a dash-case `type` and an `id` of
at most 64 characters. Entities with an invalid type or id are dropped rather than
truncated. An invalid shape, an exception or a rejected promise leaves the context out
of that message; sending continues. The page icon beside the composer actions describes
the included context in its tooltip; clicking it leaves context out of the next message, which sends
`clientContext: null`. Page context is untrusted data: the server treats entity ids as
search hints and still authorizes every tool call.

## Client tools

A client tool runs in the person's browser, in your own interface, when the agent calls it: it opens a
page or your own create form prefilled, and the person saves the change through your normal API. The
server declares every client tool with `AddClientTool<TInput>(...)`; the browser only registers a
handler per tool id, in the same providers as `provideNhAssistant`:

```typescript
import { provideNhAssistantClientTools } from '@newheap/platform-ai-chat';
import { nhAssistantModalTool, nhAssistantNavigateTool } from '@newheap/platform-ai-chat/client-tools';

provideNhAssistantClientTools(
  nhAssistantNavigateTool<{ projectId?: unknown }>({
    toolId: 'app.open-project',
    // Your allow-list: a route from checked values, or null to refuse.
    route: args => isProjectId(args.projectId) ? ['/projects', args.projectId] : null
  }),
  nhAssistantModalTool<{ projectId?: unknown; title?: unknown }, TaskViewModel>({
    toolId: 'app.create-task',
    loadComponent: () => import('./task-create-modal.component').then(module => module.TaskCreateModalComponent),
    accepts: args => isProjectId(args.projectId),
    options: () => ({ title: 'Create task', modalClasses: 'large' }),
    inputs: args => ({ prefill: { projectId: args.projectId, title: typeof args.title === 'string' ? args.title : '' } }),
    resultId: task => task.id
  })
);
```

The assistant names these ids with every message, runs a handler only for the `client-tool.requested`
event of the person's own turn once its stream ended, and reports what happened, which continues the
turn: `navigated`, or `saved` (with the id `resultId` returns), `cancelled` or `closed` for the modal. A
handler of your own implements `NhAssistantClientToolHandler`; it starts in the assistant's injection
context and returns `completed`, `declined`, `unavailable` or `failed` with a dash-case `outcome`. The
arguments are bound to the tool's input on the server, but treat them as untrusted values all the same.

## Preferences

The panel header opens `nh-assistant-preferences`. Users choose a style (standard,
straight to the point, personal or detailed), a language level (plain, professional or
technical, each shown with a description and an example answer, and none selected until
the person chooses), the form of address, the answer length
and optional own instructions of at most 1,000 characters. The component loads and
saves through `NhAssistantApiService.getPreferences()` and `updatePreferences()`.
Preferences steer the style only; the server keeps them below the application
context and the agent instructions and never lets them change approvals or tool
access. Until a person saves preferences of their own, the form shows the
application's defaults and marks them; `getPreferences()` reports `chosen: false`
until then, so a host can offer a first choice.

### Technical details

A finished answer of the assistant that ends with a section headed "Technical details" or
"Technische details" shows that section as a closed disclosure the reader can open. It is the
heading the plain language level asks for. A Markdown heading of any level counts, and that text
alone on the first line of a paragraph, plain or in bold, in any case and with at most one colon;
other words, a section that another section or a horizontal rule follows, and a text that is only
the section stay as they are. The
answer a turn still writes reads as ordinary Markdown and its section closes once, when the turn
ends; a section the reader opened stays open. The renderer writes the `<details>` element itself
around separately sanitized parts, so inline HTML in model text, a disclosure included, still
shows as text. `[collapseTechnicalDetails]="false"` turns it off.

### Adjusting the last answer

`<nh-assistant-panel [answerAdjustments]="true" />` shows four quiet buttons under the latest
finished answer of a chat: Simpler, Shorter, More detail and More technical. It is off by
default. A click sends a fixed message in the person's language as their next message
(`NhAssistantStore.adjustAnswer`), so it is an ordinary turn. After the second use of the same
adjustment the panel asks once "Always answer like this?"; Yes saves the matching preference
(language level or answer length, one step) through the preferences endpoint and confirms it,
and nothing is asked when no step is left.

The header bell turns desktop notifications on or off when the server, host and browser
support Web Push. Its tooltip explains the current browser state; an off bell has a slash
and a blocked permission uses the warning color. Updates disable the control while pending
and report failures in the panel's localized error bar. The preferences retain the detailed setting.

Separate link and people icons above the composer open the invitation-link and participant
views. They become usable after a conversation has been created. The owner can invite
colleagues when the server offers a directory; otherwise the participant view offers the
invitation link. Participants can view members and leave. Custom hosts using
`nh-assistant-share` can select `section="link"` or `section="members"`; the default shows both.

## Administration

The administration page is a separate entry point, so it stays out of the initial
bundle, and its `nh-assistant.admin.` texts come with it: every component of
`@newheap/platform-ai-chat/admin` merges them when it is created, unless the assistant
uses `translations: 'host'`. Route to it lazily behind the host's admin permission and pass the route as
`adminRoute`:

```typescript
{
  path: 'admin/assistant',
  canActivate: [IsAssistantAdministratorGuard],
  loadComponent: () => import('@newheap/platform-ai-chat/admin').then(module => module.NhAssistantAdminComponent)
}
```

`nh-assistant-admin` shows a no-access state unless the server reports
`canAdminister`, and has three tabs:

- **Context**: the application context with its version and hash, the version
  history and a conflict message instead of overwriting a newer version. Below it,
  `nh-assistant-admin-default-preferences` edits the application's default preferences:
  the language level, style, form of address and answer length of people who saved no
  preferences of their own, saved with the version that was read.
- **Agents**: code agents (override, disable, reset) and agents created by
  administrators (edit, disable, delete). The editor chooses tool selectors from the
  tool catalog or as patterns and assigns MCP servers.
- **MCP servers**: server editor, connection test, tool sync and the tool table.
  The secret is write-only: the page shows only whether one is set and offers to
  replace or clear it. Synced tools start disabled and are treated as changes until
  an administrator enables them and chooses the effect; remote annotations such as
  `readOnlyHint` appear as hints only, and a changed remote input schema disables the
  tool and shows a warning.

An application that sets `UseAgentRightsPolicy` on the server lets a person build and operate agents without
changing their rights: the run catalog then says `mayChangeAgentRights: false`, and the administration shows
whose rights an agent uses, who reaches it, who decides its proposals and what runs without approval as disabled
controls with their values and one hint. Going to shadow or off, removing an MCP server or disabling a tool stay
open. The import of an agent package names the parts that change an agent's rights, and needs the permission when
there are any. A server refusal (`assistant-agent-rights-forbidden`) shows at its field. A server without the flag
changes nothing.

Each agent card also opens the agent's feedback report (see [Proposal feedback](#proposal-feedback)).

`NhAssistantAdminApiService` (main entry) is the typed client of the `admin/*`
endpoints. A `409` becomes the code `assistant-version-conflict`.

## Agent runs

`@newheap/platform-ai-chat/agent-runs` shows the work of agents that run on their own.
Load it on the routes that need it; it uses `NhAssistantAgentRunApiService` from the
`provideNhAssistant` scope.

```html
<nh-assistant-agent-inbox agentId="intake-reviewer" subjectType="project" />
<nh-assistant-agent-thread-view
  agentId="intake-reviewer"
  subjectType="project"
  [subjectId]="projectId"
  (openConversation)="panel.open($event)" />
```

The inbox lists the proposals waiting for the signed-in person. The thread view shows
one agent's thread on one subject: the caller's role, a start action for participants,
and tabs with proposals, runs, working memory and files. Proposals show the
application's presentation and keep the tool input under technical details; approve,
reject and resolve appear only for people who may decide, and each decision takes one
action. The proposals, run timeline, memory and files are also separate components for
custom layouts. Opened in the panel, the thread offers its proposals to the same people.
**Decided by** shows the name from the subject's member snapshot (`decidedByDisplayName`)
and falls back to the actor id.

The inbox also gives an overview. `divisionId` and `runId` filter it like `agentId` and
`subjectType`; `[grouped]="true"` groups the proposals by the parent the server recorded for each
proposal's subject (such as a project for its tasks) and by subject, `[groupByRun]="true"` also by
run. A group says how many of its proposals the page shows and whether it continues on another page,
and "Select group" selects only the shown proposals the person may decide. Proposals made since the
person's last visit of the inbox are marked new, and showing the inbox records the visit (`markNew`
and `recordVisit`, both on by default; turn `recordVisit` off for an inbox that shows only part of
it). `nh-assistant-run-result` lets its reader decide the run's proposals together.

```html
<nh-assistant-agent-inbox [grouped]="true" [groupByRun]="true" [divisionId]="activeDivisionId" />
```

Subjects show the name of their type (`subjectTypeName`, such as "Project") and link to where
the application shows them (`subjectLink`, from the server's `AddSubjectType(...).OpenAt(...)`).
A link within the application navigates through the router; an `https` link leaves it. Replace
the server's link per subject type when the host's routes differ:

```ts
provideNhAssistant({
  apiBaseUrl: environment.api.baseUrl + '/assistant',
  getAccessToken: () => inject(AuthService).token(),
  // Router commands or a URL; null shows no link, undefined keeps the server's link.
  subjectLinks: { project: subject => ['/projects', subject.id] }
});
```

`NhAssistantAgentRunApiService.searchSubjects(type, query, limit?)` finds the subjects of a type
that the caller may read by name; the run catalog's `subjectTypes` say which types can be searched.

The administration's agent editor asks what an agent created there works on: all objects or chosen
kinds of objects by name, the whole application, per division when the run catalog reports
`divisions`, and the run and view policy from the catalog's `agentPolicies`. Agent cards show what
every agent works on; an agent in code shows its code setting.

The trigger form and the guided setup let a schedule of an agent that works on the whole application
run for the whole application instead of a set of objects (sent as `subjectSet: null`; once per
division for an agent that works per division); the trigger list names it, and subject links name the
whole application (`nh-system`, `isSystem` in the run catalog) once.

An agent's run configuration lists its consultations: those in code read only, and those defined as
data, which administrators add, change and remove within the agent's `consultationCeiling`
(`saveDataConsultation`, `removeDataConsultation`), with only the routes, requests and limits that
ceiling and the agent allow. Each consultation names the agents that ask it, with a link to their
editors, and its problems; the route switches turn a route off for all consultations of the agent, and
the flow's "When it runs" step names them. The mock API plays them with the scenario's
`consultationsAsData`, an agent's `consultableAsData` and its `dataConsultations`.

With live updates the inbox, the thread view and its tabs reload by themselves when the hub
reports `AgentWorkChanged` for work they show, debounced, and after every reconnect. The
update names the thread, its subject (`subjectType`, `subjectId`) and whether a run, a
proposal or feedback changed, and carries no content;
`NhAssistantLiveService.agentWork$` exposes it as `LiveAgentWorkChanged`. These
reloads show no loading state, keep what is shown when they fail, wait for a decision of the
same list that is still in flight and never drop an open feedback question. The panel reloads
an open agent thread too, so its approval cards show decisions made in the inbox or by a
colleague. Without a connected hub nothing changes: the Refresh buttons stay.

## Agent work on your own pages

Show agent work where people already look, on the application's own subjects, instead of
only in the inbox. A list shows a badge per subject; a detail page or dialog shows the
subject's suggestions and opens the conversation with an agent about it.

```html
<!-- A list (main entry, small): every badge on the page shares one request. -->
@for (project of projects(); track project.id) {
  <h3>{{ project.name }}</h3>
  <nh-assistant-subject-badge subjectType="project" [subjectId]="project.id" />
}

<!-- A detail page or dialog: load the agent-runs entry point lazily. -->
@defer (on viewport) {
  <nh-assistant-subject-suggestions
    agentId="intake-reviewer"
    subjectType="project"
    [subjectId]="project.id"
    (conversationOpened)="closeDialog()" />
} @placeholder {
  <div class="suggestions-placeholder"></div>
}
```

`nh-assistant-subject-badge` shows nothing while the subject has no agent work, the assistant
is disabled or the access policy denies the user. Otherwise it shows the number of proposals
the viewer may decide in the accent color or, when they may decide none, a neutral count of
the open proposals, plus a small indicator while an agent works on the subject. Its tooltip
and accessible name say both counts, for example "Proposals to decide: 2 of 3 open."
`NhAssistantSubjectSummaryService` (main entry, provided by `provideNhAssistant`) does the
work: every `summary(subjectType, subjectId)` asked for in the same tick becomes one
`POST subjects/{type}/summary` per subject type, in chunks of
`NH_ASSISTANT_MAX_SUBJECT_SUMMARY` (200). Results are cached per subject and shared by everyone
who shows it. A live `AgentWorkChanged` refetches only the subjects it names that are shown,
batched after a short pause, and a reconnect refetches every shown subject. Call
`refresh(subjectType, subjectIds?)` after the application changed subjects itself.

`nh-assistant-subject-suggestions` (`@newheap/platform-ai-chat/agent-runs`) loads
`GET subjects/{type}/{id}/work` and shows the open proposals of every agent on the subject in
`nh-assistant-agent-proposals`, each with the viewer's own live decision right. A proposal the
viewer may not decide says who does: an approver, or another approver when four-eyes keeps out
the person who started the work. Rejecting asks the optional feedback question, also after the
proposal left the list. Each agent with a thread on the subject, and `agentId` also before it
worked on the subject, gets **Open conversation** and, for participants who may start it,
**Start the agent**. Readers open only an existing conversation. The component has loading,
empty, unavailable (no role on the subject), error and disabled states, and reloads by itself,
debounced, when live agent work names its subject and after every reconnect.

Custom layouts pass per-proposal rights to the proposals list themselves. A right overrides
`canDecide` for its proposal:

```typescript
const work = await firstValueFrom(agentRuns.getSubjectWork('project', projectId, 'intake-reviewer'));
const rights = new Map(work.openProposals.map(item => [item.proposal.approvalId, item]));
```

```html
<nh-assistant-agent-proposals [proposals]="proposals" [decisionRights]="rights" (changed)="reload()" />
```

Open the conversation about a subject from your own code with
`NhAssistantPanelService.openSubject(agentId, { type, id })`. It calls `POST threads/open`,
which returns the agent's thread about the subject and creates it without starting a run, so
nothing costs model time until someone types. Creating needs the participant role. The promise
resolves with the `AgentThreadLookup` once the panel opens the conversation, and rejects with
`NhAssistantApiError` (for example `assistant-subject-access-denied`) without opening the panel,
so show its `messageKey` where the person asked:

```typescript
try {
  await this.panel.openSubject('intake-reviewer', { type: 'project', id: projectId });
} catch (error) {
  this.error.set(error instanceof NhAssistantApiError ? error.messageKey : 'nh-assistant.errors.generic');
}
```

The panel is a CDK overlay drawer. A host dialog on a higher layer closes when the conversation
opens, as the suggestions' `conversationOpened` output allows, or raises the overlay container.
`NhAssistantAgentRunApiService` offers the endpoints as `getSubjectWork`, `summarizeSubjects` and
`openThread`. The SampleProjectManagement management portal shows badges in its project
directory and the suggestions in its project dialog (sample case SPM-280).

## Proposal feedback

People who reject an agent proposal may say what was wrong. The question is optional,
comes after the rejection and never blocks it:

- After a reject, single or bulk, `nh-assistant-agent-proposals` shows
  `nh-assistant-proposal-feedback` above the list, also when the inbox drops the rejected
  proposals. Skip removes it; a saved answer thanks the person and emits `changed`.
- Closed proposals with `canGiveFeedback` keep a low-key **Give feedback** action
  (**Change feedback** once `feedback` holds the caller's own answer), and the card shows
  that answer.
- In the panel, the approval card of a proposal the user rejected in this session offers
  **What was wrong?** (`NhAssistantApprovalRight.canGiveFeedback`). Chat approvals never ask.

The answer is a category from `NH_ASSISTANT_FEEDBACK_CATEGORIES` (`incorrect`,
`wrong-value`, `not-needed`, `not-now`, `already-done`, `not-allowed`, `other`) plus an
optional text of at most 1,000 characters. `not-now` and `already-done` mean "right, but
not now" and never count as the agent being wrong. One proposal is sent with
`NhAssistantAgentRunApiService.giveFeedback` (`PUT approvals/{id}/feedback`), proposals
rejected together once with `giveFeedbackMany` (`POST approvals/feedback`), stored per
proposal as bulk feedback. Custom layouts use the component directly:

```html
<nh-assistant-proposal-feedback [approvalIds]="[approvalId]" [initial]="proposal.feedback" (saved)="reload()" (dismissed)="close()" />
```

Administrators read the answers per agent in `nh-assistant-agent-feedback-report` from
`@newheap/platform-ai-chat/admin`, also on its own:

```html
<nh-assistant-agent-feedback-report agentId="intake-reviewer" />
```

It shows, per tool and agent version, the approved, rejected and expired proposals, the
rejection rate, the rejections with feedback, the number of different people and the most
frequent categories, followed by the feedback itself with its author's name
(`authorDisplayName`, falling back to the actor id), filtered by period, tool and category,
and an export as JSON Lines. Comparing agent versions shows whether a change to the prompt,
tools or policy helped. `NhAssistantAdminApiService.getAgentFeedbackSummary`,
`getAgentFeedback` and `exportAgentFeedback` are the typed client; the server requires the
admin policy, reports only the caller's scopes and audits the export, which holds subject data.

## Message feedback

On a server with `NewHeap:AI:Assistant:MessageFeedback` on, people say whether an answer of the
assistant helped. `GET status` reports it as `messageFeedback`, and the panel then shows
`nh-assistant-message-feedback` under every finished answer with text in a chat:

- A thumb up and a thumb down, each stored with one click
  (`NhAssistantApiService.giveMessageFeedback`, `PUT conversations/{id}/messages/{messageId}/feedback`).
- After a thumb down, an optional reason from `NH_ASSISTANT_MESSAGE_FEEDBACK_CATEGORIES`
  (`incorrect`, `incomplete`, `not-what-i-asked`, `wrong-action`, `other`) and an optional text of
  at most 1,000 characters. Skip closes the question and keeps the rating.
- Selecting the chosen thumb again takes the rating back (`withdrawMessageFeedback`).

Each person keeps one rating per answer and sees only their own (`Message.feedback`). The answer
that still streams, messages that ask for an approval or an answer, and agent threads show no
thumbs. A custom layout passes `[messageFeedback]="store.messageFeedback()"` to
`nh-assistant-thread`, or uses the component directly:

```html
<nh-assistant-message-feedback [conversationId]="conversationId" [messageId]="message.id" [initial]="message.feedback ?? null" (changed)="onRated($event)" />
```

Older servers and servers with the setting off report no `messageFeedback`, and nothing changes.

## Theme

The components define light and dark defaults and follow `prefers-color-scheme`.
They bring these defaults themselves: the first assistant component adds one small
stylesheet to the document, so the application adds nothing to `angular.json` for
them. Set the properties on `:root`, on an ancestor or on a component element; the
closest value wins, also for a component in a CDK overlay.
Map them onto the host's design tokens with custom properties:

```scss
:root {
  --nh-assistant-font: var(--font-sans);
  --nh-assistant-background: var(--surface);
  --nh-assistant-surface: var(--surface-subtle);
  --nh-assistant-text: var(--ink);
  --nh-assistant-text-muted: var(--muted);
  --nh-assistant-border: var(--line);
  --nh-assistant-accent: var(--primary);
  --nh-assistant-link: var(--info);
  --nh-assistant-highlight: var(--brand);
  --nh-assistant-focus: var(--accent);
}
```

`--nh-assistant-accent` fills buttons, borders and markers. `--nh-assistant-link`
colors links and other accent-colored text on the assistant's surfaces: message and
card links, subject links on hover, inline link buttons, and the header and status of
a pending question or request for input. It defaults to the accent in the light
scheme and to `#7eb5ff` in the dark scheme, because a brand accent that is dark
enough to fill a button is often unreadable as text on a dark surface. Set it when
the host sets the accent, to a color with at least 4.5:1 contrast on
`--nh-assistant-background`, `-surface` and `-surface-strong` in both schemes. A host
that switches schemes with a class rather than `prefers-color-scheme` sets it for
each scheme.

Further properties: `--nh-assistant-surface-strong`, `-accent-contrast`,
`-user-bubble`, `-user-text`, `-success`, `-success-soft`, `-warning`,
`-warning-soft`, `-danger`, `-danger-soft`, `-shadow`, `-radius`,
`-radius-control`, `-font-mono`, and `--nh-assistant-launcher-size`, `-color`,
`-background`, `-border` and `-badge-ring` for the launcher.

Use the host's icon library through `NH_ASSISTANT_ICONS`; icons without a class
use small built-in outline glyphs:

```typescript
{ provide: NH_ASSISTANT_ICONS, useValue: { assistant: 'ph ph-sparkle', close: 'ph ph-x', send: 'ph ph-paper-plane-right' } }
```

## Translations

All keys live under `nh-assistant.`. With `translations: 'bundled'` the library
merges its `en` and `nl` texts whenever the host loads a language. A regional
language such as `nl-NL`, `nl-BE` or `en-GB` receives the texts of its base
language, so a host with regional languages needs no merge of its own; other
languages receive English. Keys the host defines under `nh-assistant.` win, so a
host adds only what the server decides:

```json
{
  "nh-assistant": {
    "agents": {
      "order-assistant": { "name": "Order assistant", "description": "Answers questions about orders." }
    },
    "errors": { "assistant-budget-exceeded": "The daily assistant budget is used up." }
  }
}
```

Error events are shown through their `messageKey`, then `nh-assistant.errors.<code>`,
then a generic text. Tool result codes use `nh-assistant.result-codes.<code>` and
fall back to the code. With `translations: 'host'`, copy the bundles from
`NH_ASSISTANT_TRANSLATIONS` or from `@newheap/platform-ai-chat/i18n/en.json` and
`nl.json`, and the administration's `nh-assistant.admin.` texts from
`NH_ASSISTANT_ADMIN_TRANSLATIONS` (`@newheap/platform-ai-chat/admin`) or from
`@newheap/platform-ai-chat/admin/i18n/en.json` and `nl.json`.

The root entry point bundles the texts of the panel and its other components, which load
with the application. The administration ships its texts in its own entry point, so they
load with its lazy route; a host page that shows
`nh-assistant.admin.` keys without an administration component starts
`NhAssistantAdminTranslationMerger` itself.

## Mock API

`@newheap/platform-ai-chat/testing` plays a scripted assistant without a back-end,
for tests, demos and front-end work before the API exists:

```typescript
import { provideNhAssistantMockApi } from '@newheap/platform-ai-chat/testing';

providers: [
  provideNhAssistant({ apiBaseUrl: '/api/assistant', getAccessToken: () => null }),
  provideNhAssistantMockApi({
    agents: [{ id: 'demo', version: 1, displayNameKey: 'nh-assistant.agents.demo.name', descriptionKey: 'nh-assistant.agents.demo.description', canMutate: true }],
    turns: [
      {
        match: /hold/i,
        steps: [{
          approval: {
            toolId: 'orders.update-status', displayName: 'Update status', summary: 'Put order 42 on hold',
            argumentsPreview: '{"id":42}', targets: ['Order 42'],
            approved: [{ text: 'Order 42 is on hold.' }], rejected: [{ text: 'Nothing changed.' }]
          }
        }]
      },
      { steps: [{ tool: { toolId: 'orders.list', displayName: 'List orders' } }, { text: 'There are **3** open orders.' }] }
    ]
  })
]
```

Steps are `text`, `tool`, `approval`, `error` and `fail`. The optional `preferences`
and `admin` parts of the scenario seed the preference and administration endpoints:
context, tool catalog, agents, MCP servers with simulated remote tools, known
policies and hosts that may receive the user's token. `admin.limits` sets the limits
of agent work in effect (AO-6), today's values (`NH_ASSISTANT_DEFAULT_LIMITS`) for what it
leaves out: the run catalog and every rule script return them as `limits`, the rule
script section, its editor and dry run and the trigger form show them, and the mock
refuses a longer script or more dry run subjects as the server does. Agents of the mock never run
on their own, so their feedback report is empty. The mock answers every
endpoint in memory and sends each turn as contract events over a chunked
`text/event-stream` response, so the real client, parser and store run unchanged.
Inject `NhAssistantMockBackend` to switch the simulated feature flag with
`setEnabled(false)`, the admin permission with `setCanAdminister(false)`, to change
the remote tools of a server with `setRemoteTools(...)` or to assert the received
`requests`.

The SampleProjectManagement management portal shows the complete integration
(sample cases SPM-248 and SPM-253).
