---
id: nh-ai-assistant-ui
title: "Host the NewHeap assistant panel in an Angular application"
area: frontend
reference: ai-assistant-ui
summary: "Register the assistant once with the host's token and access policy, place the launcher and one panel in the layout, let users run several conversations at once, share them and get desktop notifications, route to the lazily loaded administration page behind the admin permission, and test against the scripted mock API instead of a live model."
sample-cases: ["SPM-248","SPM-253","SPM-264","SPM-265","SPM-276","SPM-277","SPM-278","SPM-279","SPM-280","SPM-284","SPM-295","SPM-296","SPM-297","SPM-298","SPM-299","SPM-300","SPM-301","SPM-302","SPM-303","SPM-304","SPM-305","SPM-307","SPM-310","SPM-311","SPM-312","SPM-313","SPM-316","SPM-317","SPM-318","SPM-319","SPM-328","SPM-330","SPM-333","SPM-334","SPM-336","SPM-341","SPM-343","SPM-344","SPM-345","SPM-346","SPM-350","SPM-352","SPM-353","SPM-363","SPM-365","SPM-369","SPM-371","SPM-376","SPM-377","SPM-391","SPM-400","SPM-403","SPM-404","SPM-405","SPM-406","SPM-407","SPM-408","SPM-413","SPM-417","SPM-419","SPM-420","SPM-421","SPM-422"]
public-symbols: ["McpCustomAuthMode","McpBuiltInAuthMode","McpReader","McpReaderInput","getMcpAuthModes","assignMcpServer","unassignMcpServer","provideNhAssistant","NhAssistantConfig","NhAssistantDictationRequest","NhAssistantToolCallGroupComponent","NhAssistantAccessPolicy","NhAssistantApiService","NhAssistantAdminApiService","NhAssistantStore","NhAssistantPanelService","NhAssistantLauncherComponent","NhAssistantPanelComponent","NhAssistantPreferencesComponent","NhAssistantAdminComponent","NhAssistantClientContext","normalizeNhAssistantClientContext","NH_ASSISTANT_ICONS","NH_ASSISTANT_TRANSLATIONS","provideNhAssistantMockApi","NhAssistantMockBackend","NhAssistantLiveService","NhAssistantPushService","NhAssistantPushConfig","NhAssistantActivityComponent","NhAssistantShareComponent","nhAssistantIsUnread","nhAssistantShareLink","NH_ASSISTANT_JOIN_FRAGMENT","NH_ASSISTANT_CONVERSATION_FRAGMENT","NhAssistantMockLiveService","getRequestHeaders","NhAssistantAgentRunApiService","NhAssistantAgentInboxComponent","NhAssistantAgentThreadViewComponent","NhAssistantAgentProposalsComponent","NhAssistantProposalDensity","NhAssistantRunTimelineComponent","NhAssistantAgentMemoryComponent","NhAssistantAgentArtifactsComponent","NhAssistantAgentConsultationsComponent","getHubQueryParameters","NhAssistantApprovalRight","NhAssistantApprovalChoice","ConversationThread","NhAssistantProposalFeedbackComponent","NhAssistantProposalFeedbackSaved","NhAssistantAgentFeedbackReportComponent","NhAssistantFeedbackPeriod","NhAssistantAdminProposalKindsComponent","NhAssistantWithoutApprovalActionComponent","AgentWithoutApproval","WithoutApprovalSwitch","WithoutApprovalRequest","WithoutApprovalVersion","WithoutApprovalMode","getAgentWithoutApproval","setAgentWithoutApproval","getAgentWithoutApprovalVersions","NhAssistantProposalKindsPeriod","NhAssistantRoutineCandidateRowComponent","NhAssistantRoutineCandidateActionContext","getProposalKinds","ProposalKinds","ProposalKindsFilter","ProposalKind","ProposalKindNumbers","RoutineCandidate","RoutineCandidateReason","RoutineCandidateThresholds","AgentDecisionTime","AgentProposalFeedback","AgentProposalFeedbackCategory","AgentProposalFeedbackGroup","AgentFeedbackOutcome","AgentFeedbackSummary","AgentFeedbackSummaryRow","AgentFeedbackItem","AgentFeedbackList","AgentFeedbackFilter","NH_ASSISTANT_FEEDBACK_CATEGORIES","NH_ASSISTANT_FEEDBACK_GROUPS","NH_ASSISTANT_MAX_FEEDBACK_TEXT","NH_ASSISTANT_MAX_BULK_FEEDBACK","LiveAgentWorkChanged","LiveAgentWorkReason","NhAssistantSubjectBadgeComponent","NhAssistantSubjectSummaryService","NhAssistantSubjectSuggestionsComponent","AgentSubjectWork","AgentSubjectSummary","AgentProposalDecisionRight","NH_ASSISTANT_MAX_SUBJECT_SUMMARY","NhAssistantAgentRunConfigurationComponent","RunCatalog","AgentRunConfiguration","CodeRunSettings","CodeTrigger","ToolCatalogEntry","DataSkill","AssistantConfigurationWarning","DataTrigger","DataTriggerVersion","TriggerCandidateRequest","TriggerComparison","AgentRunSettings","NhAssistantError","toNhAssistantError","NH_ASSISTANT_SERVER_ERROR_CODES","NH_ASSISTANT_ERROR_CODES","AssistantAccount","ApprovalPolicySummary","ApproverSummary","AgentSubjectType","AgentSubjectSearch","AgentSubjectSearchResult","NH_ASSISTANT_SUBJECT_SEARCH","NhAssistantSubjectLinkBuilder","NhAssistantSubjectRef","NhAssistantMockSubjectType","NhAssistantMockSubject","NhAssistantMcpConnectionsComponent","McpConnection","NH_ASSISTANT_MCP_AUTHORIZATION_WINDOW","NhAssistantMcpAuthorizationWindow","NhAssistantMcpPopupAuthorizationWindow","nhAssistantConnectMcp","nhAssistantMcpAuthorizationFromFragment","NhAssistantMockAuthorizationWindow","McpDiscovery","McpOrganizationConnection","NhAssistantConnectionRequiredComponent","NhAssistantMcpConnectService","ConnectionRequiredPart","ConnectionRequiredEvent","NhAssistantObjectAgentsComponent","AgentObjectAgents","AgentObjectAgent","AgentLatestRun","NH_ASSISTANT_SYSTEM_SUBJECT_TYPE","NH_ASSISTANT_SYSTEM_GLOBAL_ID","NH_ASSISTANT_RESULT_PREVIEW_LENGTH","NhAssistantMockDivision","NhAssistantMockRunNow","AgentProposalOrigin","NhAssistantMockProposal","NhAssistantRunResultComponent","NhAssistantAgentRunHistoryComponent","AgentRunFilter","AgentRunHistory","AgentRunHistoryItem","AgentRunResult","NH_ASSISTANT_RUN_RESULT_MAX_LENGTH","NH_ASSISTANT_RUN_HISTORY_MAX_PAGE","NhAssistantMockRun","NhAssistantAgentBoardComponent","NhAssistantBoardPanel","NhAssistantBoardInboxRequest","AgentBoard","AgentBoardAgent","AgentBoardList","AgentBoardSummary","AgentBoardWorksOn","AgentBoardSubjectType","AgentBoardVisit","AgentInbox","AgentInboxFilter","AgentInboxGroup","AgentInboxSubjectGroup","AgentInboxVisit","AgentProposalParent","AgentGroup","AdminAgentGroups","NhAssistantMockAgentGroup","NhAssistantMockRunConfigurationPreset","NhAssistantMockDataSkill","NhAssistantMockDataTrigger","LiveAgentWorkWatch","NhAssistantComposerComponent","NhAssistantAttachment","AgentUploads","AgentUploadExtension","FileReference","FilePart","NhAssistantUploadEvent","NH_ASSISTANT_UPLOAD","NhAssistantUpload","NhAssistantUploadRequest","nhAssistantXhrUpload","NH_ASSISTANT_UPLOAD_HEADER","NhAssistantMockUpload","FileLimits","LowerFileLimits","NhAssistantMessageEvent","MessageQueuedEvent","NH_ASSISTANT_MESSAGE_QUEUED_NOTICE_CODE","ApplicationMessageDetails","ApplicationMessageLink","MessageAuthorKind","DataConsultation","DataConsultationRequest","DataConsultationState","DataConsultationStateRequest","CodeConsultation","ConsultationCeiling","ConsultationSubjectRole","ConsultationExposure","NhAssistantMockConsultationCeiling","NhAssistantMockDataConsultation","NhAssistantAgentMetadataComponent","provideNhAssistantAgentMetadataEditors","NhAssistantAgentMetadataEditor","NH_ASSISTANT_AGENT_METADATA_EDITORS","NhAssistantAgentMetadataSlot","AgentMetadata","AgentMetadataEntry","AgentMetadataRequest","AgentMetadataSource","getAgentMetadata","saveAgentMetadata","removeAgentMetadata","NhAssistantMockAgentMetadataEntry","AgentHandOffs","CodeHandOff","DataHandOff","DataHandOffRequest","HandOffCeiling","HandOffAllowance","AgentShadowVariants","ShadowVariant","getAgentHandOffs","saveDataHandOff","removeDataHandOff","getShadowVariants","promoteShadowVariant","ShadowVariantPromotion","ShadowVariantPromotionRequest","exportAgentPackage","exportAgentPackageFiles","readAgentPackageFiles","AgentPackageFilesExport","AgentPackageFilesRead","AgentPackageEditedPart","AgentPackageEditedPartChange","NH_ASSISTANT_AGENT_PACKAGE_FILES_LAYOUT","NH_ASSISTANT_AGENT_PACKAGE_MAX_ZIP_BYTES","previewAgentPackageImport","importAgentPackage","unlinkAgentPackage","AgentPackage","AgentPackageExport","AgentPackageExportOptions","AgentPackageImportOptions","AgentPackagePreview","AgentPackageImport","AgentPackagePart","AgentPackageWarning","PackagePartLink","AgentPackageLink","NH_ASSISTANT_PACKAGE_LOCK_FIELDS","NhAssistantMockAgentPackage","ApprovalResolution","ResolveApprovalRequest","NhAssistantApprovalResolutionChoice","resolveApproval","NhAssistantDocumentComponent","NhAssistantDiagramRenderer","NhAssistantDocumentHeading","NhAssistantDocumentLinkEvent","NhAssistantDocumentLinkKind","NhAssistantQuestionCardComponent","QuestionPart","QuestionStatus","AnswerQuestionRequest","NhAssistantQuestionAnswer","answerQuestion","applyNhAssistantQuestionAnswer","NhAssistantMockQuestionStep","NhAssistantAdminLocation","NhAssistantAdminTab","NhAssistantAgentTab","NH_ASSISTANT_AGENT_TABS","nhAssistantAgentTab","NhAssistantAgentsLocation","NhAssistantNewAgentView","NH_ASSISTANT_NEW_AGENT_VIEWS","nhAssistantNewAgentView","NhAssistantAdminAgentsComponent","NhAssistantAdminAgentEditorComponent","NhAssistantAgentEditorSection","NhAssistantRunConfigurationSection","NhAssistantPanelMode","NhAssistantPanelOpenOptions","NhAssistantComposerDraft","NhAssistantDraftOptions","NhAssistantUnsentMessage","readAgentPackageParts","getInstalledAgentPackage","AgentPackageReadRequest","AgentPackageParts","InstalledAgentPackage","PackageAgentLinks","ShadowVariantUncarriedParts","getAgentCompositionStatus","AgentCompositionStatus","AgentCompositionFeatureStatus","AgentCompositionChannelStatus","AgentCompositionFeature","AgentCompositionChannel","AgentCompositionReason","CompositionCeiling","NhAssistantMockCompositions","setChatSubject","NhAssistantChatSubject","chatAgents","chatSubject","newChatSubject","ConversationSubject","ConversationSubjectRef","NhAssistantPanelConversationList","NhAssistantOutgoingMessage","NhAssistantBeforeSubmit","NhAssistantThreadSurface","registerThreadSurface","threadInView","registerPagePanel","pagePanelShown","conversationsOpen","nhAssistantAboveThread","nhAssistantAboveComposer","AgentInboxSummary","AgentInboxSummaryFilter","AgentInboxSort","AgentInboxAgentCount","AgentInboxToolCount","AgentInboxSubjectTypeCount","NH_ASSISTANT_MAX_INBOX_TOOL_FILTERS","AgentBulkDecisionFilter","AgentBulkDecisionOverview","AgentBulkDecisionKind","AgentBulkDecisionOutcome","AgentBulkDecisionItem","AgentBulkDecisionResult","NH_ASSISTANT_MAX_BULK_DECISION","provideNhAssistantToolResultRenderers","NH_ASSISTANT_TOOL_RESULT_RENDERERS","NhAssistantToolResultRenderer","NhAssistantToolResult","NhAssistantToolResultComponent","NhAssistantToolResultCardComponent","NhAssistantPresentationFieldsComponent","ToolResultPresentation","PresentationLink","PresentationFieldChange","provideNhAssistantClientTools","NhAssistantClientToolHandler","NhAssistantClientToolInvocation","NhAssistantClientToolResult","NhAssistantClientTools","NH_ASSISTANT_CLIENT_TOOLS","ClientToolRequest","ClientToolResultRequest","reportClientTool","nhAssistantNavigateTool","nhAssistantModalTool","NhAssistantPlanComponent","PlanPart","AgentPlan","PlanStep","PlanStepStatus","PlanUpdatedEvent","NhAssistantMockPlanStep","NhAssistantArtifactsComponent","getArtifacts","downloadArtifact","NhAssistantMessageFeedbackComponent","MessageFeedback","MessageFeedbackRating","MessageFeedbackCategory","NH_ASSISTANT_MESSAGE_FEEDBACK_CATEGORIES","NH_ASSISTANT_MAX_MESSAGE_FEEDBACK_TEXT","giveMessageFeedback","withdrawMessageFeedback","AssistantLanguageLevel","NH_ASSISTANT_LANGUAGE_LEVELS","NhAssistantAdminDefaultPreferencesComponent","AssistantPreferenceDefaults","ApplicationDefaultPreferences","UpdateApplicationDefaultPreferencesRequest","NhAssistantAnswerAdjustmentsComponent","NhAssistantAnswerAdjustment","NH_ASSISTANT_ANSWER_ADJUSTMENTS","NhAssistantAnswerAdjustmentRequest","NhAssistantAnswerAdjustmentOffer","nhAssistantAdjustedPreferences","AssistantLimitsInEffect","NH_ASSISTANT_DEFAULT_LIMITS","NhAssistantAdminWithoutApprovalReportComponent","NhAssistantWithoutApprovalSwitchTarget","WithoutApprovalReport","NhAssistantAdminScheduleComponent","NhAssistantScheduleTriggerTarget","ScheduleReport","NhAssistantAdminSubjectSetsComponent","SubjectSets","SubjectSource","SubjectSourceField","SubjectSet","SubjectSetFilter","SubjectSetDirection","SubjectSetOrder","SubjectSetUse","SubjectSetVersion","SubjectSetRequest","SubjectSetPreview","SubjectSetPreviewSubject","NH_ASSISTANT_SUBJECT_SET_LIMITS","getSubjectSets","getSubjectSetVersions","saveSubjectSet","removeSubjectSet","previewSubjectSet","NhAssistantMockSubjectSetSetup","PackageSubjectSet","PackageSubjectSetFilter","PackageSubjectSetOrder"]
skills: ["newheap-frontend-development"]
providers: ["frontend"]
risk: high
---
## Preferred approach

The context editor treats only `assistant-context-not-found` as an unconfigured application.
It offers an empty editor, saves the first nonblank text with `expectedVersion: 0`, and
shows version metadata only after saving. Other load failures remain errors. Reloading
a conflict preserves the draft, including when another administrator created version one.
The mock API follows the same contract when the scenario omits `admin.context`.

### Source attribution on Markdown links

To identify traffic from an assistant, pass `markdown: { enabled: true, utmSource: 'sample-portal' }`
to `provideNhAssistant` (SPM-248). Choose a public application name. Each assistant scope sets a
single `utm_source` on sanitized HTTP(S) and root-relative Markdown links, preserving other parameters
and fragments. Mail links, local anchors and stored text stay intact. Omit the option or leave it
blank to keep the original URLs.

### Host-owned dictation and page tabs

Set `NhAssistantConfig.dictation.transcribe` only when the host offers authenticated
transcription. Use optional `dictation.isAvailable(signal)` to check current access before
requesting microphone permission. The transcription callback receives `NhAssistantDictationRequest`: an audio Blob,
a stable request ID, the conversation ID, the page-context snapshot and an abort
signal. Keep application/provider credentials on the server, pin user/tenant/resource
attribution when creating the operation and make retries idempotent. Honor cancellation
and recheck access before returning text. The optional microphone control records at
most two minutes and 4 MiB, releases its tracks and appends the returned text to the
current draft for review; it never sends a chat message. A changed account, conversation
or agent must not receive a late result. With no callback, no microphone control appears.
The assistant lab uses explicit fixture text, with no audio upload or provider call.

`ClientContext.tab` identifies the current model tab, bounded to 120 characters. It is
shown in the context chip and stored with the message as untrusted data. Clear host
context on navigation and account changes; never derive authorization from it.
When status reports `collaboration.sharingEnabled: false`, the panel removes both the
invitation-link and participant buttons and closes an open sharing view in drawer and
page modes. Do not infer sharing availability from the presence of `collaboration`:
the API still supplies it for live updates. Page-context controls remain available;
older servers that omit `sharingEnabled` retain their sharing controls.


The assistant package supports Angular and CDK 20, 21 and 22, with
`@ngx-translate/core` 17 or 18. Keep Angular packages on the same major and use
TypeScript 6.0 for Angular 22. The packed-package compatibility sample covers the
launcher, panel, `/admin` entry point, access policy, fetch override and live service.

Install `@newheap/platform-ai-chat` with its peers (`@angular/cdk`,
`@angular/router`, `@ngx-translate/core`, `marked`, `dompurify`, `html2canvas`) and load
`@angular/cdk/overlay-prebuilt.css` once in the application styles. Call
`provideNhAssistant(...)` once in the root providers with the assistant base URL,
`getAccessToken` and an `accessPolicy` class. `getAccessToken` runs in the
assistant's injection context before every request, so it can read the token from
the host's existing auth service through `inject(...)`. Base the access policy on
the same permission the API enforces (for example `app.assistant.access`) and
return an observable when the signed-in user can change, so the launcher follows
sign-in and sign-out. Emit on account changes even when both accounts have the
same access boolean, so the store discards the previous user's in-memory state.
Pass `getRequestHeaders` when the API's access policy or tools need more than the
token, for example the NewHeap active division
(`{ 'X-NH-ActiveDivisionId': authorization.activeDivision.id }`). It runs like
`getAccessToken` before every request; the library keeps `Authorization`, `Accept`,
`Accept-Language` and `Content-Type` under its own control and drops empty values.
Browsers send no custom headers with the WebSocket and server-sent event transports
of the live connection, so pass what the hub needs with `getHubQueryParameters` as
well (see live updates below).

Pass `getPageContext` when pages can say what the user has open. It runs in the
assistant's injection context when the panel opens and before every message and
returns `{ route, title?, entities? }`, for example the project a detail page shows.
Keep a small root service that entity pages set while they are active and clear on
destroy, and fall back to the route and title. The library validates and truncates
the result to the contract limits, and a failing getter only leaves the context out.
The page icon beside the composer actions describes the included context in its
tooltip; the user can leave it out of the next message, which sends `null`. Page context is untrusted data for the
model: entity ids are search hints and never replace authorization.

Set `screenshots: true` in `NhAssistantConfig` to offer **Share page** when the selected
agent accepts PNG uploads (SPM-305). It is off by default. The user consents before
`import('html2canvas')` loads the renderer, sees preparing/capturing progress and reviews
a local preview before **Share with AI** uploads it through the existing attachment flow.
The image goes to the model with the next message. Enabling screenshots also advertises
`pageScreenshotAvailable` on messages sent from this browser. The backend offers
`request_page_screenshot` for that message turn when the agent accepts PNG uploads. Its
`page-screenshot.requested` event opens the same consent dialog with the AI's reason, at
most once per turn; it never captures or uploads. History, other participants, queued
messages and resumed turns do not replay this browser capability. The user may decline.
For an AI-requested image, **Send to assistant** confirms the preview, uploads the PNG and
automatically submits a separate follow-up containing only that image. No typed message or
second send action is needed. The existing queue waits for a running turn and preserves
unsent composer text and unrelated attachments; `NhAssistantStore.submit(text, files, true)`
uses this draft-preserving path. Failed uploads never submit a message, and navigation,
conversation/account changes or access loss before upload completion cancel automatic submission.
Manually opened screenshots remain attachments for the next message.
No screen picker is involved. The sample lab's replies are scripted, not vision.

The capture covers the current viewport, capped at 1920 pixels on the longest edge, and
excludes assistant panels and password/payment-code fields. Mark any other sensitive
subtree with `data-nh-assistant-screenshot-exclude`. This is a DOM rendering, not an exact
browser screenshot: embedded or cross-origin content and unsupported effects can be absent.
Always retain the review step. Cancellation, navigation, changing the conversation or agent,
and losing access discard the preview and late capture results. The approved upload follows
the conversation's existing access, classification, scanning, model-media and retention rules;
PNG acceptance alone does not promise that a text-only model can analyze pixels. Do not log
image data or put it into route context or browser storage. Check `report:bundle` to keep
html2canvas outside initial JavaScript and run `nh-assistant-screenshot.spec.ts` for the consent,
cancellation, preview, renderer and attachment behavior.

Pass `getStateScope` with a stable, non-secret user-and-tenant identifier when
the assistant should restore its selected agent, active conversation and open
drawer after a browser restart. Return `null` on sign-out; do not use a bearer
token or an identifier shared by multiple accounts. Without a scope, UI state
stays in memory. The library stores only these UI pointers in browser storage,
re-fetches the conversation through the current user's API session and discards
an inaccessible conversation. It never stores messages, drafts, credentials or
page context. Each new message reads `getPageContext` afresh, so a restored
conversation does not replay a stale screen hint. Pending approvals are read
from the authoritative server conversation, not browser storage.

Place `<nh-assistant-launcher />` in the header and exactly one
`<nh-assistant-panel />` in the application layout. Other components open the
panel through `NhAssistantPanelService.open(conversationId?)`. The launcher stays
hidden while the server reports the assistant disabled or the policy denies the
user; do not add a second feature flag in the host.

A host that prepares a message for the person, such as a status brief about the page they have
open, opens the drawer with it: `NhAssistantPanelService.open({ agentId, draft, replaceDraft })`
(`NhAssistantPanelOpenOptions`, next to `conversationId`; the string form stays). `agentId` starts a
new conversation with that agent, as choosing it for a new chat does, `conversationId` opens one, and
the composer shows `draft` for the person to review, change and send. Nothing sends it. The draft is
trimmed and capped at the server's `maxMessageChars` without splitting a character, keeps what the
person already typed unless `replaceDraft` is set, gives way when the person did not change an
earlier draft, and never takes the place of a message the server refused. A conversation that does
not open, an agent the person may not use (check `store.agents()` to explain why) and a drawer
closed before the assistant was ready leave the composer as it is. While a panel in a page
(`mode="page"`) shows, the same `open` puts the draft in that page's composer and the drawer stays
closed (SPM-376). Without the panel service, call `NhAssistantStore.setDraft(text, { replace })`
(`NhAssistantDraftOptions`) after `initialize()`, with `startNewConversation` and then `selectAgent`
for another agent; it returns `false` while the assistant is not available and when the person's own
unsent text keeps its place. The drawer and the page share the store's draft, `pendingDraft()` (`NhAssistantComposerDraft`):
a custom layout binds it to the composer's `restore` input and calls `consumeRestoredDraft` on its
`restored` output, while `restoredDraft()` keeps naming only a refused message. SampleProjectManagement's assistant lab drafts a status brief
about its open project page this way (SPM-350).

What the person typed and did not send stays with its conversation. The store keeps it per
conversation in the tab's memory only, never in browser storage: `NhAssistantStore.unsentMessage()`
(`NhAssistantUnsentMessage`: the text as typed and whether it is a `prepared` draft the person did not
change) for the open conversation, or for the new chat while none is open. Closing the drawer, leaving a
page with the chat, opening the preferences or another conversation keep it, the drawer and
`mode="page"` show the same text, and the composer shows it again when the conversation opens. A new
chat's text moves into the conversation created for it, and choosing another agent in the composer takes
it along to the new chat, unless that chat has text of its own. Sending forgets it; a message the server
refuses comes back as the person's own text of its conversation, also when another conversation is open
meanwhile; a deleted or left conversation, signing out and another person signing in forget it. A
prepared draft treats it as typed text: it stays unless `replace`, an unchanged draft still gives way to
the next one, and `open({ agentId, draft })` puts the draft in the new chat's empty composer while the
old conversation keeps its own text. A host's own `NhAssistantStore.send(text)` leaves it alone. A custom
layout binds the composer's `unsent` input to `unsentMessage()` and passes its `unsentChange` output to
`keepUnsentMessage`, as the panel does; a composer without `unsent` keeps its text itself, which ends
with the composer. The assistant lab shows the kept message in its "Unsent message" card (SPM-369).

A page about one object starts a chat about it: `await store.setChatSubject({ subjectType, subjectId,
subjectDisplayName })` (`NhAssistantChatSubject`) loads the agents of a chat about the subject
(`NhAssistantApiService.agents(subject)`, `GET agents?subjectType=&subjectId=`), keeps the chosen agent
when it works on the subject or chooses the default or first one, and leaves the open conversation; then
`NhAssistantPanelService.open({ agentId })` opens the new chat. The next message creates the chat with
the subject (`subjectType` and `subjectId` of `CreateConversationRequest`), and the server checks the
person's role on the subject then and on every later turn and read. The subject is for that one chat:
`newChatSubject()` is `null` again once it exists. It resolves `false` and shows the server's refusal,
such as `assistant-subject-access-denied`, when the person may not use a chat about it. The agent picker
binds `store.pickerAgents()`: `store.chatAgents()`, the agents of the next new chat, plus the agent of the
open chat when a next chat does not offer it, so that the picker names the agent the chat is with.
`chatAgents()` holds those of the subject, including agents offered only for chats about a subject
(`RequireChatSubject()` on the server) and chat-only agents that chat about its type (`ChatsAbout()` on the
server), otherwise those of the status; `store.agents()` also knows those agents for lookups. The store keeps the chosen agent among
those agents whenever it reads the status, which it does before every message, so a first message goes
to an agent the status leaves out. The agent of the open chat stays chosen as long as the store knows it,
`startNewConversation()` chooses again among the agents of a new chat when that agent is not one of them,
a status that arrives while a subject's agents load chooses nothing, and for a subject without agents the
server refuses the chosen agent with `assistant-agent-does-not-work-on` instead of the message being
dropped. `requireChatSubject` and `chatsAbout` of a mock agent (`NhAssistantMockAdminAgent`) make the mock
API treat an agent the same way as `RequireChatSubject()` and `ChatsAbout()` do on the server. `chatSubject()` names the subject of the
open chat (`Conversation.subject`, `ConversationSubject` with its type name and link) or of the next new
chat, and the panel shows it above the composer ("About {subject}", in English and Dutch). Call
`setChatSubject(null)` when the person leaves the page before sending. SampleProjectManagement's project
dialog starts the project chat this way (SPM-363), and the chat helper, a chat-only agent that chats about
projects (SPM-343).

Select the assistant in the prompt bar below the message field. The panel shows the
picker only when more than one assistant is available; a single assistant remains
automatically selected without showing a disabled selector. In custom layouts,
project controls marked with `nhAssistantComposerControls` into `nh-assistant-composer`
and use `[compact]="true"` on `nh-assistant-agent-picker`. The compact picker keeps
capability information in its tooltip and accessible description. Selection preserves
the draft, also when it starts a new chat from an open conversation, and uses the chosen agent for the
next new conversation.

Personal preferences need no host code: the panel header opens
`nh-assistant-preferences`, which stores style, language level, form of address, answer length and
the user's own instructions through the preferences endpoints. Preferences only
steer style; the server keeps them below the application context and the agent
instructions. The language level (`AssistantLanguageLevel`: `plain`, `professional` or `technical`,
listed in `NH_ASSISTANT_LANGUAGE_LEVELS`, SPM-404) is optional. The component shows each level with
a one-line description and an example answer to the same question, so people choose by example
instead of by label, and selects none until there is a level. `AssistantPreferences.languageLevel`
is optional in both directions: the server leaves it out while there is none, and
`updatePreferences` without it stores none, so a host that builds the request itself keeps
compiling and keeps its behaviour.

An application can set default preferences, in code or in the administration (SPM-405).
`getPreferences()` returns the values that apply to the caller and says whose they are:
`chosen` is `false` until the caller saved preferences of their own, `languageLevelChosen` says
whether the level is their own, and `applicationDefaults` (`AssistantPreferenceDefaults`) holds
the application's defaults and is left out while it has none. `nh-assistant-preferences` shows the
defaults until the person chooses, marks every choice that is the application's default in words,
and keeps a level the person did not pick as the application's when they save another preference.
A host that wants a first-use choice opens the preferences, or its own chooser, while `chosen` is
`false`. Administrators edit the defaults in `nh-assistant-admin-default-preferences`
(`NhAssistantAdminDefaultPreferencesComponent`), which `nh-assistant-admin` shows below the
application context: the language level, with "No default level", the style, the form of address
and the answer length, saved with `NhAssistantAdminApiService.updateDefaultPreferences` and the
version that was read (`ApplicationDefaultPreferences.version`, 0 while none are stored). A stale
version shows a conflict, keeps the administrator's choices and offers the latest version. The
mock API takes `admin.defaultPreferences` in its scenario and answers both endpoints.

When an administrator allows an MCP server that forwards the user's token
in background runs (`headlessUse: 'personal'`), the preferences also show
`nh-assistant-mcp-connections`: one switch per server of an agent the user may use,
which allows or withdraws background use with the user's own account at once
(`GET` and `PUT mcp-connections`). It renders nothing without such servers; a host
may place it on its own profile page instead.

MCP servers protected with OAuth are added in the administration's server editor: it
reads the server's authorization (`discoverMcpServer`), shows the authorization server,
resource and offered scopes, and saves with `oauth.confirmAuthorization` only after the
administrator ticked the confirmation; an organization connection also needs the
connected account's label, client credentials a client id and secret. The server list
shows the organization connection and connects it in a window: `nhAssistantConnectMcp`
starts the authorization, shows it through `NH_ASSISTANT_MCP_AUTHORIZATION_WINDOW`
(a popup opened in the click handler, which accepts only the message of that popup for
the started flow) and completes it with the administrator's own session. The host
configures `NewHeap:AI:Assistant:Mcp:OAuth:RedirectUri` and lists its page origins in
`ReturnOrigins`; the mock API provides `NhAssistantMockAuthorizationWindow`, which plays
the callback as `mcpAuthorization` of the scenario says.

The agent editor creates a new agent with its MCP servers, but saves an existing agent without
`mcpServerIds`, so a server assigned since the editor opened stays; it then calls `unassignMcpServer`
and `assignMcpServer` for the servers the administrator changed only, removals first. When one of them
fails, the definition stays saved, the editor shows that not every change went through and its next
save continues on the saved version with the changes that are left (SPM-345). A host that saves agents
with its own form does the same: omit `mcpServerIds` on `updateAgent` to keep the assignments and send
`[]` only to remove them all. The tools list of a server shows a tool whose settings were reviewed before
any sync saw it (`McpTool.awaitingSync`) as not seen yet; its settings can change there, and the first
sync that finds it makes it available with them (SPM-346).

When each person connects their own account (`connectionScope: 'user'`), the thread shows
`nh-assistant-connection-required` for an answer that went on without the person's connection
(`connection.required` and the `connection-required` part): it connects the viewer's own account
and offers to ask again, which the panel sends. `nh-assistant-mcp-connections` lists those servers
with their status, Connect, Connect again and Disconnect, and the consent switch only where the
administrator offers background use. `NhAssistantMcpConnectService` runs every connection: in a
popup by default, or with `mcpConnectMode: 'redirect'` by leaving the page and completing on return
(`mcpConnectReturnUrl`, an origin in `ReturnOrigins`). The mock's `connectionRequired` step and
`personalConnected` play it without a server.

The server editor of an existing server lists its readers of documents ("Reading documents"):
per reader the tool chosen from the server's synced tools, the media types it turns into text, the
highest classification that may be sent to it and its priority, a higher one asked first. The
administrator adds a reader (up to 16, once the tools are synced) and removes one; the focus moves to
the new reader's tool, and after a removal to the add button. Saved as `readers` (`McpReaderInput[]`,
returned by priority as `McpReader[]` on `McpServer`); every save of an existing server sends the
readers as shown, so none removes them all. The editor states that a file sent to the server leaves
the application, refuses a second reader of the same tool before it saves, and shows each server field
error of a reader at that reader (`readers[0].toolName`, `readers[0].priority`, ...); the transport keeps
field names with an index in `NhAssistantApiError.fieldErrors`. The mock API validates and stores the
readers as the server does; a scenario server with `readers` starts with its tools synced. A personal
OAuth reader the person has not connected shows the same connection card in the chat as the server's
tools; after connecting, "Ask again" reads an attachment it refused, because the message kept it.

The server editor also sets how long the server's requests for input wait for the person of a chat
turn ("Wait for a person", SPM-251): whole minutes from 1 to 10, 5 for a new server, saved as
`elicitationWaitMinutes` on `McpServerInput` and returned on `McpServer` (missing on older servers).
The editor refuses an empty or out-of-range wait at the field before it saves and shows the server's
`elicitationWaitMinutes` error there. The hint tells the administrator that the tool's own timeout
and the turn's time limit stand still while the person answers, up to ten minutes per chat turn in
all; the `nh-assistant-elicitation-card` shows the end of the wait as the request's expiry. The mock API stores and
bounds the wait as the server does.

Route to `NhAssistantAdminComponent` from `@newheap/platform-ai-chat/admin` with a
lazy route guarded by the host's admin permission (for example
`app.assistant.admin`), and pass that route as `adminRoute` to
`provideNhAssistant`. The panel links to it only when the server reports
`canAdminister`, and the page shows a no-access state otherwise, so the host guard,
the server status and the admin policy on the endpoints agree. The separate entry
point keeps the administration out of the initial bundle. Load the pages that show the
administration, boards and inboxes with `loadComponent`, and never import one of the
application's own barrels lazily: a dynamic import keeps all exports of the module, so a barrel
the shell imports statically brings every page it exports into the initial bundle. The root entry
point, with the launcher, panel, store and its bundled texts, loads with the application; it is one
module, so whatever a lazy page imports from it loads with the application as well. `marked` and
`dompurify` are not part of it: the assistant loads them on the first Markdown it renders and shows
that text escaped until they arrive. AI Chat supports Common 6.1 and 7 as peers. Measure what loads up front with the sample's
`npm run report:bundle`. The
administration's `nh-assistant.admin.` texts ship with `@newheap/platform-ai-chat/admin`
(`NH_ASSISTANT_ADMIN_TRANSLATIONS`), and each of its components merges them when it is created.

The administration opens on its Agents section (`initialTab`, now `agents` by default), next to
"Tools & connections" (the MCP servers) and the application context. Its agent list shows every
agent once with one status (stopped, paused, off, off in code, shadow or live, in that order of
weight), where it works, where it comes from and what needs attention; a search on name and id and
filters narrow it, and each shadow variant follows its agent. A row opens the agent's page, so keep
actions off the list: the page's header holds the status with only the changes it allows now, each
with its explanation and an optional reason, "Test in chat" (the panel opens with the agent in a new
conversation), "Run now" and "More" (export as a package, reset to code, delete, each confirmed and
locked by a package as before). Its tabs follow the agent's life: Overview (the flow and the status in
detail), Build (one page of sections: profile, tools, the guided setup of an agent that only chats,
skills with their status and today's use, triggers, connected agents by consultation and hand-off,
and guardrails, with what an agent in code sets for its runs read only), Rollout (everything not live
yet: the agent's and its skills' shadow mode, triggers in shadow, candidate versions to compare in
Build, the kinds of action it may run without approval, shadow variants and their evaluation) and
Activity (runs and feedback). A chat-only agent has
no Rollout and no runs. A host that keeps the open agent in its URL binds `location`
(`NhAssistantAdminLocation`: `tab`, `agentId`, `agentTab`) and follows `locationChange`,
which reports every navigation of the administrator, as SampleProjectManagement's
`sampleAssistantAdminLocation` does with `?section=…&agent=…&view=…`; `nhAssistantAgentTab`
reads a tab from a URL parameter. The location also names the views "New agent" and "New agent with help"
(AO-31): `newAgent` (`NhAssistantNewAgentView`: `form` or `with-help`, read from a URL parameter with
`nhAssistantNewAgentView`, the sample's `?new=…`) opens them without pressing the administration's own buttons, and
`locationChange` (and `navigated` of `nh-assistant-admin-agents`) names it only while such a view is open, so a host that
does not keep it reports the same locations as before. `with-help` opens the agent builder's chat while the
application has the builder on, and otherwise says it is not. A host with a sticky header of its own sets
`--nh-assistant-scroll-margin-top` to its height, so Build scrolls its sections below it. The agent
editor (`sections`: `profile`, `tools`, `access`) and the run configuration (`sections`:
`flow`, `skills`, `triggers`, `consultations`, `settings`) still show everything without
`sections`, for a host that places them on a page of its own.

To show the chat in a page instead of the drawer, for example on a "Chat" item of the application's
menu for long sessions, place `<nh-assistant-panel mode="page" />` in that page and give it the
height it fills; keep the one drawer panel in the layout. On a page the chat is a region with
nothing to close, and the conversations stay listed beside the thread from 900 px wide and behind the
list button below that. Both share the conversations and the open conversation of the assistant's
scope (SPM-253).

While a page panel shows, it is where the assistant opens: `NhAssistantPanelService.open(conversationId)`,
`open({ agentId })` and `open({ draft })` open the conversation, start the new chat or show the draft
there and keep the drawer closed, `open()` moves the focus to the page's composer, and an open drawer
closes when the page shows (`pagePanelShown()`). Invitation links and clicked notifications, which the
layout's drawer handles, therefore open their conversation in the page; without a page panel nothing
changes. Each panel registers with the store as a surface that shows the open thread
(`NhAssistantStore.registerThreadSurface()`, `NhAssistantThreadSurface`), so the conversation is marked
as read while any of them shows it (`threadInView()`), whichever panel was created or closed last. A
custom layout without the panel registers its own surfaces the same way, or reports its one surface
with `setViewing(viewing)`, which counts as one more surface and never hides what a panel shows.

The panel takes the host's own content and decisions, in a page and in the drawer. An element with
`nhAssistantAboveThread` shows above the thread, for example a bar with the open topic, and one with
`nhAssistantAboveComposer` above the composer. One with `nhAssistantEmptyState` takes the place of the
panel's own empty state ("How can I help?") while the conversation has no messages, for example the
host's own words and opening questions that call `NhAssistantStore.setDraft`; without it the panel's
own empty state shows. `[beforeSubmit]` (`NhAssistantBeforeSubmit`) receives each
message the person sends (`NhAssistantOutgoingMessage`: `text`, `files`, `conversationId` or `null` for
a new conversation, `firstMessage`, `agentId`) before it goes; the composer keeps showing it and cannot
send meanwhile. `true` sends it; `false` holds it in the composer as the person's unsent text, and the
host decides through the store: `keepUnsentMessage(null)` and `submit(text, files)` to send it as it
is, `setDraft(text, { replace: true })` to change it, or `keepUnsentMessage(null)`,
`openConversation(id)` and `submit(text)` to continue an existing conversation with it. A message the
person changed, or whose conversation they left, while the host decided stays unsent, and a failing
function holds the message and reports to Angular's `ErrorHandler`. `[(conversationsOpen)]` opens and
closes the conversation list from the host, two-way, for example from a button of its own on a narrow
screen; `conversationList="none"` (`NhAssistantPanelConversationList`) leaves the list and its button
out, in a page and in the drawer, for a host that lists the conversations itself and opens them with
`open(conversationId)`. The list beside the thread has the class `nh-assistant-sidebar`, so style it
under that name and not as `.sidebar`. SampleProjectManagement's Chat page opens conversations from
elsewhere in place (SPM-376) and shows a topic bar and a choice for the first message of a new
conversation and its own empty state (SPM-377).

Keep the bundled `en` and `nl` texts (`translations: 'bundled'`); a host language with
a region, such as `nl-NL`, receives the texts of its base language, so do not merge the
bundles into regional languages yourself. Add only host-specific keys under `nh-assistant.`: agent names and descriptions from the
server's `displayNameKey`/`descriptionKey`, and message keys of host-specific
error codes. Agents created by an administrator carry literal text in those fields,
which the panel shows as is. The administration also reads
`nh-assistant.agents.<agentId>.skills.<skillId>.name` and `.description` for skills (otherwise
a readable form of the skill id and the description from code) and `nh-assistant.policies.<policy>`
for the policy an agent requires (otherwise the policy as it is named in code).
A matching selector alone does not grant chat access. In Build, Tools marks changes as unavailable
in direct chat below Execute, including wildcard matches. Observe and Explain disable new write
checkboxes. Propose and Simulate can still select changes for rules. Save or cancel the current
edit before changing autonomy under Guardrails, Access. The server still checks permissions.
The agent editor
shows the translations of an agent in code and sends the keys back unless the administrator
changes the text. Every place that names an agent, the editor's title, the agent list, the run
configuration and the package dialogs included, shows an agent in code by its translated
`displayNameKey` in the reader's language, with the key's text as fallback, and an agent created in
the administration by what was typed; a package agent the host does not have yet reads as the
package names it. Translate the server's `assistant-model-region-denied` and the field error
`region-not-permitted` as well when the host provides its own texts. A host that provides every text itself (`translations: 'host'`) covers
`nh-assistant.errors.<code>` for each code in `NH_ASSISTANT_ERROR_CODES` (the server's
`NH_ASSISTANT_SERVER_ERROR_CODES` plus the client-side codes), and takes the administration's
texts from `NH_ASSISTANT_ADMIN_TRANSLATIONS` or `@newheap/platform-ai-chat/admin/i18n/en.json` and
`nl.json` next to `NH_ASSISTANT_TRANSLATIONS` or `@newheap/platform-ai-chat/i18n/*.json`. Theme the panel through the `--nh-assistant-*` custom
properties mapped onto the host's tokens, and pass the host icon library through
`NH_ASSISTANT_ICONS`. `--nh-assistant-accent` fills buttons, borders and markers;
`--nh-assistant-link` colors links and other accent-colored text (message and card links, subject
links on hover, inline link buttons, the header of a pending question or request for input). It
defaults to the accent in the light scheme and to a light blue in the dark scheme. A host that maps
the accent onto a dark brand color also maps the link color onto a color with at least 4.5:1 contrast
on the assistant's background and surfaces in both schemes, as SampleProjectManagement's management
portal maps it onto its informational blue (SPM-248); a host that switches schemes with a class sets
it per scheme. A host's own result renderer uses `--nh-assistant-link` for its links as well. The
components bring their light and dark defaults themselves: the first assistant component adds one
stylesheet with them to the document, so the host adds no stylesheet for the assistant's theme, and
the closest `--nh-assistant-*` value wins, whether the host sets it on `:root`, on an ancestor or on
a component element, also for a component in a CDK overlay. The
plan, the request for input of an MCP server, the default result card and the presentation fields
load on first use, in chunks of their own, so an application's initial bundle stays without them;
until a card has arrived, and on the server, an empty box of about its height holds its place.
Tests that read such a card render its defer block first (`fixture.getDeferBlocks()`, then
`render(DeferBlockState.Complete)`), or wait with `fixture.whenStable()` when nothing else keeps the
fixture busy. A host that maps every `NhAssistantIconName`, as SampleProjectManagement's
management portal does, maps a new name when the library adds one, such as `attach` and `file` for
attachments (SPM-305).

Use `NhAssistantStore.submit` for the panel's composer: it sends while idle and queues
follow-ups while `running` or `waiting-for-approval`. A chat whose waiting question or approval
already reads as expired by the browser's clock (its `expiresAt` passed, `NhAssistantStore.waitExpired`)
takes the message at once, also one that waited in the queue, because the server closes the expired
wait and starts the message's turn (SPM-341); the composer then no longer says that the chat waits,
and the store reads the conversation again after that turn. The server stays the judge: a
`409 assistant-conversation-busy` by its own clock is handled as any refused message. A still valid
wait keeps queueing, and an agent's thread keeps its own rules. The queue is FIFO per conversation,
keeps the page context captured when each message was queued and continues when the
user opens another conversation or closes the drawer. It lives only in this tab's
memory and clears on account changes, loss of access, deletion or leaving the conversation.
Render `queuedMessages` with edit/remove controls. Pausing the queue while editing
prevents dispatching unfinished edits; changing a queued message must keep the current
composer draft. Stop pauses dispatch; `resumeQueue` is an explicit action after Stop or
a failure. A refused message stays in the queue without overwriting a newer draft.
`steerQueuedMessage` prioritizes the selected correction, cancels the active turn through
the normal authorized API and waits for confirmed idle state before sending it in the
same conversation. It does not inject instructions into a running model request or
automatically approve tools. Only the owner or the active turn's author may steer.
Keep the composer editable and use `[queueWhileBusy]="true"` with `canSubmit` for a
custom layout. Standalone composers retain their default send-blocking behavior.
Return focus after
an explicit send and restore it after a disappearing composer-owned control only when
the user has not moved focus elsewhere; skip automatic restoration on coarse pointers.
Use a compact localized approval status; do not show the old sending-unavailable notice.

People attach files to a message when the server offers uploads for the agent
(`AgentSummary.uploads`, read as `NhAssistantStore.uploads()`): the panel's composer then shows a
labelled attach button that opens the file picker for the accepted types and their extensions. `NhAssistantStore.attach`
checks every chosen file before it uploads it (the agent's `maxFiles`, the accepted media types,
content and `maxFileBytes`; a file the browser gives no type, the generic
`application/octet-stream` or a type its system names after a program, such as
`application/vnd.ms-excel` for `.csv` or `text/xml` for `.xml`, takes the type its extension names when the agent accepts
that type, as on the server, while a specific type that is not accepted stays refused), creates the conversation first in a new chat, because an upload belongs to one,
and uploads with progress (`NhAssistantApiService.uploadFile`, `multipart/form-data` with the
`X-NH-Assistant-Upload` header). `attachments()` lists them as `uploading` with `progress`,
`uploaded` with the stored `FileReference`, or `failed` with the code; the composer shows each at the
control, with its remove button, and keeps sending disabled while a file uploads. Send with
`submit(text, attachedFiles())`: the message carries the references in `files`, a queued message
keeps them and the panel's queue names them, and once the message is accepted its attachments, and the failed ones, leave the
composer. `removeAttachment` stops an upload in progress. In a custom layout, bind the composer's
`uploads` and `attachments` inputs and its `attach` and `removeAttachment` outputs to the store. The
thread shows a person's files by name, type and size (`FilePart`), never their content. The
extensions the application maps on the server (`NhAssistantUploadOptions.MapExtension`) reach the
client as `AgentUploads.mappedExtensions` (`AgentUploadExtension`, only those of accepted types): the
store derives a file's type with them before the platform's table and the picker offers them, as the
sample's `.jfif` mapping shows (SPM-305). Uploads
use `NH_ASSISTANT_UPLOAD`, `XMLHttpRequest` by default because `fetch` reports no upload progress;
the mock API replaces it, answers with the server's checks and codes, including the refusal of text
whose content starts as a binary format such as an `.xls` workbook renamed to `.csv`, and refuses an upload with
`refuseUpload` of the scenario. Give an agent of the scenario `uploads`, with `mappedExtensions` when the server maps any, to offer attachments. A file the
application's upload scanner refuses fails at the control with `assistant-file-scan-refused`, one it
could not scan with `assistant-file-upload-failed`; the scenario's `scanUpload` simulates the scanner.
A message to an agent's thread whose run works waits on the server for the next run, with its files:
the server answers `202` with the trigger receipt, `NhAssistantApiService.sendMessage` emits it as
`message.queued` (`NhAssistantMessageEvent`, `MessageQueuedEvent`), and the store keeps the message out
of the thread and shows the notice `assistant-message-queued` (`NH_ASSISTANT_MESSAGE_QUEUED_NOTICE_CODE`)
until the run adds it with its files. A receipt that refused the message becomes an error with its code.
SampleProjectManagement's panel needs no code for it (SPM-305): against the API it shows the attach
button for the project assistant and the document reader, whose summaries list `uploads`, and none
for the agents that never opted in; the management playground gives its project assistant
`uploads` in the mock scenario.

The run settings form of an agent created in the administration and the skill form show "Lower file
limits" once "Accepts files" is on: the largest file in MB, the most pages of one file, and the most
files and file tokens of one turn (`LowerFileLimits` on `AgentRunSettings(Request)` and
`DataSkill(Request)`). Each field names the application's limit from `RunCatalog.fileLimits`
(`FileLimits`) and is checked against it before sending; an empty field keeps the application's
limit, for a skill the agent's, and the server's field errors appear at the field. The mock API
validates and stores them as the server does.

A turn that fails leaves the conversation open, as the server does: the error bar keeps the
translated failure, the composer stays available and the next message starts a new turn in
the same conversation or agent thread. An explicit send goes out directly while nothing is
queued, even with the error bar shown; queued messages still wait for `resumeQueue`. When a
conversation whose last turn failed is reopened, the panel says that the last answer could
not be completed. Only an archived conversation is closed for new messages. Custom layouts
gate sending with `canSend`/`canSubmit` instead of blocking on the `failed` status.

Let the thread render tool calls. Consecutive calls collapse into one
`nh-assistant-tool-call-group` line that names the tool that runs now and counts
finished calls, and afterwards summarizes how many tools were used and how many
failed; expanding it shows every call card with its result code and technical
details. Text and approvals break a group, so an approval card is never hidden in a
collapsed group. Between tool calls, while the model decides what to do next, the
working indicator shows the elapsed seconds, so a long turn never looks stalled.
Custom layouts that render parts themselves should reuse the group component rather
than listing every call card.

A call that the server presented (`ToolCallPart.resultPresentation`, from the API's
`INhAssistantToolResultPresenter`) keeps its card visible under the collapsed group as
`nh-assistant-tool-result`: the default `nh-assistant-tool-result-card` shows the title, summary,
fields and the link within the application, never the raw result. Give a tool a card of your own with
`provideNhAssistantToolResultRenderers({ toolId, component })` next to `provideNhAssistant`; the
standalone component injects `NhAssistantToolResult` and reads only its `presentation` signal, so it
never sees the call's arguments or raw result, and follows live updates. Approval cards and the agent
proposals list show a field of a change with `nh-assistant-presentation-fields`: what it holds now
and what it gets, each labelled, with a badge that says in words whether it changes, gets a new
value, is cleared or stays unchanged; reuse the component in your own renderers (SPM-248).

A question the agent asked with `ask_question` (`QuestionPart`, server option `AllowQuestions`,
SPM-334) renders as `nh-assistant-question-card`: the person it is addressed to gets one button per
choice and a countdown to the end of its wait, everyone else sees the choices read-only with whom it
waits for, and an answered question marks the chosen answer. The thread emits `questionAnswer`
(`NhAssistantQuestionAnswer`) for the addressee only, and the panel calls
`NhAssistantStore.answerQuestion`, which checks `canAnswer`, posts
`NhAssistantApiService.answerQuestion` (`AnswerQuestionRequest`) and streams the resumed turn like a
decision. The reducer follows `question.asked` and `question.answered` and keeps the waiting question
in `Conversation.pendingQuestion`; the composer then says the conversation waits for an answer
(`waiting-for-answer`), naming the addressee when it is someone else. A refused answer, such as an
expired question, shows its localized error and reads the conversation again. The mock API plays a
`question` step and answers as the server does, and a message after an expired question or approval
closes it there too. An agent message of a chat with `SkillsInChat` names
the skill it worked in (`Message.skillId`, SPM-333) for applications that show or count it.

The plan an agent keeps of its work (`PlanPart`, server option `KeepPlan()`, SPM-333) renders in the
thread as `nh-assistant-plan` (`NhAssistantPlanComponent`): a compact checklist under a label that
says it is the agent's plan, with how many steps are done, the step in progress marked as the current
one (`aria-current="step"`), completed steps checked and struck through, every step as plain text and
never as markup or a link, and a pulse only when the person allows motion. The reducer follows
`plan.updated` (`PlanUpdatedEvent`), a snapshot that replaces the plan of its message, also from live
updates, and ignores an older one; the thread shows each turn's newest plan when a turn that waited
continued in a new message. `nh-assistant-run-result` shows a run's plan (`AgentRunResult.plan`,
SPM-304), the administration's run settings switch `keepsPlan` for an agent it defines and show an
agent in code's `keepsPlan` read-only (SPM-298), and the mock API plays a `plan` step
(`NhAssistantMockPlanStep`) and a run's `plan`.

Render `approval.presentation` as the primary explanation. When it is absent, use the
bundled localized fallback instead of `summary` or a tool descriptor. Keep tool ids,
targets and bounded/redacted argument previews in collapsed technical details. A
presentation is explanatory only: always decide with the approval id and exact proposal
hash supplied by the server.

Conversations run in parallel: opening or starting another conversation never stops a
running turn, and the store keeps one session per opened conversation. The public
signals (`activeConversation`, `streaming`, `error`, ...) describe the open one;
`activity`, `runningCount` and `unreadCount` describe the others. The panel shows a
slim chip row below its header only while another conversation works, waits for
approval or has an unread answer, and the launcher shows one badge in that priority.
Use these signals in custom layouts instead of polling the list. The store marks the
open conversation as read only while the drawer shows it in a visible, focused
window; call `setViewing` when a custom layout shows the thread elsewhere.

Sharing needs no host code beyond the backend registration: separate link and people
icons above the composer open the invitation-link and participant views, where the owner creates, copies, renews and stops the invitation link and,
when the server reports a directory, searches and invites colleagues. The default link
is the current page with `#nh-assistant-join=<id>.<token>`; the panel joins when the
page opens with it and removes the fragment. Pass `buildShareLink` when invitations
must open a specific route. In a shared conversation the thread names other people's
messages, the composer says who is working, and an approval of someone else's turn
shows who decides instead of the buttons. A tab that streams a turn takes the turn's events
and its own message from its stream and ignores their live copies, but shows the messages the
application and other people store meanwhile (`message.created`). `applyNhAssistantLiveEvent` puts a
message where its `sequence` puts it, so it sits where the conversation shows it when loaded again:
the server numbers a turn's answer when the turn starts, so a message stored during the turn follows
the answer that is still being written. `NhAssistantStore.writingMessageId` names that answer from
the turn's `turn.started`, for a turn the tab streams and one it follows live, until the turn ends,
fails or is cancelled; the panel passes it to `nh-assistant-thread` as `[writingMessageId]`, which
keeps the working indicator directly under that answer, above the messages that arrived after it,
and shows it exactly when it would without them. A thread without `writingMessageId`, as in a custom
layout that does not pass it, shows the indicator at the end of the thread. A custom view that applies
live events itself does the same.

When the host sets `NewHeap:AI:Assistant:KeepTurnsAfterDisconnect`, closing the page or losing the
connection no longer cancels the turn: the server finishes it and drops what it would still stream.
There is no stream to resume; the client loads the conversation again when the person comes back, and
live updates show a turn that is still running, as for a colleague's turn (SPM-332). A turn the
application started for the person from another channel, such as a messaging app
(`INhAssistantConversationTurns`), appears the same way, through live updates and the next snapshot.

Show the work of agents that run on their own with the components of
`@newheap/platform-ai-chat/agent-runs`, a separate entry point that stays out of the
initial bundle. `nh-assistant-agent-inbox` lists the proposals waiting for the
signed-in person across subjects; `nh-assistant-agent-thread-view` shows one
agent's thread on one subject with its proposals, run timeline, consultations by other
assistants, working memory and files, lets participants start the agent and emits
`openConversation` so the host can open the conversation through
`NhAssistantPanelService.open`. Use the individual components
(`nh-assistant-agent-proposals`, `nh-assistant-run-timeline`,
`nh-assistant-agent-consultations`, `nh-assistant-agent-memory`,
`nh-assistant-agent-artifacts`) in custom layouts. Consultations show who asked through
which assistant and how it ended, never the question or the answer, and a proposal from
a consultation carries a badge. The
components call the server through `NhAssistantAgentRunApiService` and show only what
the server returns for the caller's subject role: decision buttons appear only for
people who may decide. Like the approval card, a proposal shows the application's
`presentation` as its explanation and keeps the tool id, targets and input under
collapsed technical details. In the conversation, the tool-call card marks results the agent
obtained with its own grant with a badge and shows them as restricted, without content,
to people without the tool's policy.

Subjects read by the name of their type and link to where the application shows them. The
inbox, the proposal cards and the thread view's heading show `subjectTypeName`, such as
"Project", next to the subject's name and link the name to `subjectLink`, which the server
builds from the type's `OpenAt` template. A link within the application navigates through the
router, an `https` link leaves it, a modified click keeps the browser's behavior and anything
else shows the name without a link. Prefer the server's link, so every screen and later e-mail
use the same address; a host whose routes differ replaces it per subject type with
`provideNhAssistant({ subjectLinks: { project: subject => ['/projects', subject.id] } })`, where
`null` shows no link and `undefined` keeps the server's. `NhAssistantAgentRunApiService.searchSubjects`
finds the subjects of one type that the caller may read by name (`AgentSubjectSearch`, 2 to 100
characters, at most 50 results); the run catalog lists the types as `subjectTypes`
(`AgentSubjectType`) with `searchable`, and a type without search is chosen by id, with the name
the server gives that subject. The mock scenario's `subjectTypes` (`NhAssistantMockSubjectType`)
serve the catalog, the search with the server's validation and a subject's name by id.

The panel opens an agent thread like any conversation (`kind: 'thread'`), but there the
subject's approvers decide the agent's proposals, not the author of a turn, and several
deferred proposals can wait while the thread is idle. The server returns
`thread.decisions` with each open proposal, whether the caller may decide it now and why
not (`assistant-four-eyes-required` for the person who started the work). The store turns
them into `approvalRights`, so every approval card gets its own right: an approver sees
the buttons, the person who started the work reads that another approver decides, and
everyone else waits for an approver. The panel decides a run's proposal with its proposal
hash through `NhAssistantAgentRunApiService` (`POST approvals/{id}/decisions`) and reloads
the thread; a proposal of a person's own turn in the thread still resumes that turn as a
stream. In a chat, an approval the user approved whose hand-off to the application has an unknown
outcome (`ApprovalPart.canResolve`, SPM-328) shows "Hand to the application again" and "Mark as done"
on its card: the card emits `resolve` (`ApprovalResolution`), the thread `approvalResolution`
(`NhAssistantApprovalResolutionChoice`), and the panel calls `NhAssistantStore.resolveApproval`, which
posts `NhAssistantApiService.resolveApproval` (`ResolveApprovalRequest`) and shows the conversation the
server returns. The mock API resolves it as the server does. When the tool also continues the chat after
the application's report (`ContinueChatAfterReport`, SPM-328), the turn the server starts there needs
nothing of the panel: it arrives live as a turn of another session does, with `turn.started`, the
answer and the proposal it waits for, and the panel reloads the conversation when it ends; it has no
message of the person. A message a trigger wrote (`authorKind: 'trigger'`) reads as an event instead of
a participant. A message that came through a channel the application named on the server
(`UseChannelThreads(...).Channel(code, name)`, SPM-421) carries a small "via <name>" label
(`Message.channel`, `Message.channelName`); a channel without a name shows none. A message of an author
the application does not know (`authorKind: 'external'`, `Message.externalAuthorName`) reads with that
name and a "Guest" tag, never as the current user or a participant, and a message kept as context of a
channel thread (`Message.isContext`, SPM-422) carries the tag "Not addressed to the assistant". A message the application posted (`role: 'application'`, SPM-312) reads as the
application's in chats and threads alike: a card with the application's mark, the sender with an
"Application" tag, the title, the text as Markdown and the link (`Message.application`,
`ApplicationMessageDetails`), which opens a route through the router or an `https` address and
nothing else; it arrives live like a colleague's message, also in a tab that streams a turn of the
conversation, after the answer that is still being written. A message the assistant follows as the
application's instruction (`ApplicationMessageDetails.trusted`) carries the label "Instruction for
the assistant" ("Instructie voor de assistent", `nh-assistant.thread.application-trusted`) next to
its sender, so people see what the assistant was told; a custom layout that renders application
messages itself shows it too. The mock API posts one with
`NhAssistantMockBackend.postApplicationMessage`, with `trusted` for an instruction. A custom layout passes `[approvalRights]="store.approvalRights()"`
and `[writingMessageId]="store.writingMessageId()"` to `nh-assistant-thread` and handles `(approvalChoice)` with
`store.decide(choice.decision, reason, choice.approvalId)`.

On a server with `NewHeap:AI:Assistant:MessageFeedback` on (`AssistantStatus.messageFeedback`),
people rate the assistant's answers in their chats (SPM-403). The panel passes
`[messageFeedback]="store.messageFeedback()"` to `nh-assistant-thread`, which shows
`nh-assistant-message-feedback` under every finished answer with text: a thumb up and a thumb
down as toggle buttons with their own names. One click stores the rating with
`NhAssistantApiService.giveMessageFeedback`; after a thumb down the component asks for a reason
from `NH_ASSISTANT_MESSAGE_FEEDBACK_CATEGORIES` and a text, both optional and skipped with one
action while the rating stays, and selecting the chosen thumb again takes the rating back with
`withdrawMessageFeedback`. `Message.feedback` shows the caller's own rating after a reload and
`Message.canGiveFeedback: false` hides the thumbs. The answer that still streams, a message that
asks for an approval, an answer or input, the summary of an agent's rules and every message of an
agent thread show none. A custom layout passes the same input, or uses the component directly with
`conversationId`, `messageId` and `initial`. Never require a reason, and never show one person's
rating to another.

Set `[answerAdjustments]="true"` on `nh-assistant-panel` to let people adjust the assistant's last
answer with one click (SPM-406); it is off by default, so a host that sets nothing sees no change.
Under the latest finished answer of a chat, `nh-assistant-answer-adjustments` then shows four quiet
buttons: Simpler, Shorter, More detail and More technical. A click sends a fixed message in the
person's language, such as "Explain the last answer more simply.", through
`NhAssistantStore.adjustAnswer`, which uses the store's normal `send`: the adjustment is an
ordinary visible turn with the person's own rights, and there is no server endpoint or setting for
it. The buttons are disabled while `NhAssistantStore.canAdjustAnswer()` is false: a turn runs, an
approval or a question waits, a message is queued or the conversation takes no messages. The
answer that still streams, an answer that waits for a decision and an agent's thread show none.
The store counts each adjustment in this tab's memory for the session. After the second use of
the same one it offers once, in place and dismissible, "Always answer like this?"
(`NhAssistantStore.answerAdjustmentOffer`). Yes saves the matching preference through the
preferences API (`acceptAnswerAdjustmentOffer`, with `nhAssistantAdjustedPreferences`) and
confirms it in one line: Simpler moves `languageLevel` one step towards `plain`, More technical
one step towards `technical`, Shorter and More detail move `responseLength` one step. When no step
is left, such as Shorter with short answers, nothing is offered. A custom layout passes
`answerAdjustments`, `[canAdjustAnswer]="store.canAdjustAnswer()"` and
`[answerAdjustmentOffer]="store.answerAdjustmentOffer()"` to `nh-assistant-thread` and handles
`(answerAdjustment)` with `store.adjustAnswer(request.adjustment, request.text)` and
`(answerAdjustmentOfferAnswer)` with `acceptAnswerAdjustmentOffer` or
`dismissAnswerAdjustmentOffer`. Do not send an adjustment through an endpoint of your own or in
another account's name, and do not save a preference without the person's Yes.

A finished answer of the assistant that ends with a section headed "Technical details" or
"Technische details" shows that section closed, for the reader to open (SPM-407): the heading
the plain language level asks for. A Markdown heading of any level counts, and a line that is
only that text, plain or in bold, at the start of a paragraph, because a model often writes its
headings as plain lines: in any case and with at most one colon after it. Everything else stays
as it is: other or more words, a heading with a link, code, italics, an entity or inline HTML, a
section that a heading of the same or a higher level or a horizontal rule follows (after a line
that is no Markdown heading: any heading), a heading inside a code block, a list or a quotation,
a line further down in a paragraph, and a text that is only the section, which closed would show
no answer at all. Other headings a model writes as plain lines are not recognized, so everything
after the line belongs to the section. The renderer cuts the Markdown at the heading, renders and sanitizes both
parts with the same strict rules and writes the `<details>` element and its `<summary>` itself
with a fixed label: `details` and `summary` are not among the tags model text may render as, so
a model cannot write a disclosure, open one or put markup into it. The answer a turn still
writes renders as ordinary Markdown and its section closes once, when the turn ends: every delta
replaces the answer's HTML, which would close a disclosure the reader just opened, and only the
end of the answer tells that the section is the last one. A finished answer keeps its HTML, so a
section the reader opened stays open while later turns run. In a custom layout, pass
`writingMessageId` to `nh-assistant-thread` as the panel does, so the thread knows which answer
the turn writes when another message arrives after it. People's, the application's and a rule's
messages never collapse. `[collapseTechnicalDetails]="false"` on `nh-assistant-panel` or
`nh-assistant-thread` shows the section as ordinary Markdown. Do not add `details` to a
sanitizer allow-list of your own to get this in a custom layout; render through
`nh-assistant-thread`.

Rejecting an agent proposal stays one click, or the one key `r` in a compact list; only afterwards
may the person say what was wrong. `nh-assistant-proposal-feedback` asks for a category from
`NH_ASSISTANT_FEEDBACK_CATEGORIES` and an optional text, sends one proposal with
`NhAssistantAgentRunApiService.giveFeedback` and proposals rejected together with
`giveFeedbackMany`, and can always be skipped. `nh-assistant-agent-proposals` shows it
above the list after a rejection, also when the inbox drops the rejected proposal, and
offers "Give feedback" or "Change feedback" on closed proposals whose `canGiveFeedback`
the server set; each person sees only their own `feedback`. In the panel, the store
remembers the proposals the user rejected in this session, `approvalRights` gives their
cards `canGiveFeedback`, and the approval card offers the same question behind a
low-key "What was wrong?" button; plain chat approvals never ask. Administrators review
the feedback per agent with `nh-assistant-agent-feedback-report` of
`@newheap/platform-ai-chat/admin`, also reachable from each agent in the administration
page: rejection rates, categories and the time to a decision (median and 90th percentile,
`AgentFeedbackSummaryRow.decisionTime`) per tool and agent version, the texts and a JSON
Lines export through `NhAssistantAdminApiService`. The administration's Kinds of action section
(`NhAssistantAdminTab` `proposal-kinds`, `nh-assistant-admin-proposal-kinds`, over
`getProposalKinds` and `ProposalKinds`) compares each kind of action over all agents: the name the
cards show, the decisions, the rejection rate and the decision times, and per agent a
`RoutineCandidate` (`agentId`, `toolId`, `numbers`, `candidate`, `unmetThresholds`) from the
thresholds the server returns and the section explains. It says that candidates are suggestions
that change nothing about deciding and that only administrators see them. Each agent's row is
`tr[nhAssistantRoutineCandidateRow]` (`NhAssistantRoutineCandidateRowComponent`); pass
`candidateActions` (a template with `NhAssistantRoutineCandidateActionContext`) to give the rows a
last column with an action of the host's own. The administration page passes the switch that lets the
row's agent run the kind without approval (FB82, SPM-391), `NhAssistantWithoutApprovalActionComponent`
(`<nh-assistant-without-approval-action [candidate]="candidate" />` in the template), which a host that
renders the section itself passes the same way; the notice then says that a candidate changes nothing
by itself until an administrator switches a kind. The switch shows only for a tool whose code allows
it (`allowWithoutApproval` on `ToolCatalogEntry`) and changes only for an agent that does work of its
own (`applies`). It offers "Try in shadow" from off, "Run without approval" and "Switch off" from
shadow, and "Try in shadow" or "Switch off" again when live, each explained with an optional note before it
applies; going live from a kind that is no candidate names the thresholds it misses first, and the
administrator decides. The agent's Rollout lists the same switches per tool with who switched it last,
the note and whether the tool's contract changed since (`contractChanged`, which reads as off), over
`getAgentWithoutApproval`, `setAgentWithoutApproval` (`WithoutApprovalRequest` with `expectedVersion`)
and `getAgentWithoutApprovalVersions`; refusals read `assistant-without-approval-shadow-first`,
`assistant-without-approval-not-allowed` and `assistant-version-conflict` in English and Dutch. The mock
API keeps the versions and refuses as the server does. The section Ran on its own (`NhAssistantAdminTab`
`without-approval`, after Kinds of action, `nh-assistant-admin-without-approval-report` over
`getWithoutApprovalReport` and `WithoutApprovalReport`, AO-12, SPM-413) shows what ran without approval over
all agents: the setting in effect, per kind of action and agent the runs with their outcomes and the busiest
day against the daily maximum, the switches that are not off, those that fell back to shadow and the newest
runs with the switch version that let each run; filters on agent, kind of action and period. A run opens in
`nh-assistant-run-result` as in the runs view, its conversation in the panel, and `openSwitch`
(`NhAssistantWithoutApprovalSwitchTarget`) asks the page to open the switch on its agent's Rollout, which it
reports through `locationChange`. A host that switches over `NhAssistantAdminTab` exhaustively, for example to
keep the section in its URL, handles `without-approval`. The section Schedule (`NhAssistantAdminTab`
`schedule`, after Ran on its own, `nh-assistant-admin-schedule` over `getSchedule` and `ScheduleReport`, AO-12,
SPM-419) shows what starts the agents when: schedules by their next tick with cron, time zone and subjects,
event triggers grouped by their event, webhooks with their address and any other source by the name the
server sends, each live or in shadow with why, a candidate marked, what keeps it from firing and its last run;
filters on agent, source and live or shadow within a bound with the count. A last run opens in
`nh-assistant-run-result` as in the runs view, its conversation in the panel, and `openTrigger`
(`NhAssistantScheduleTriggerTarget`) asks the page to open the trigger on its agent's Build, which it reports
through `locationChange`; a host that switches over `NhAssistantAdminTab` exhaustively handles `schedule`. The
section Subject sets (`NhAssistantAdminTab` `subject-sets`, after Alerts, `nh-assistant-admin-subject-sets`
over `getSubjectSets`, `getSubjectSetVersions`, `saveSubjectSet`, `removeSubjectSet` and `previewSubjectSet`,
AO-9, SPM-417) lists the sources the server declares with the fields their gateway resource offers and the sets
composed over them, with the triggers that use each; it composes a set only from a source's filter fields,
operators, enum values and order fields, keeps the maximum per tick within the source's, previews what a
definition selects with the administrator's own rights and the count, shows the versions and removes a set
after an in-page confirmation, refusals showing their field errors and codes in English and Dutch. The trigger
form and the work setup offer a set composed there only to an agent that works on its subject type
(`RunBlock.definedAsData`) and say that a tick reads it with the agent's gateway reads; a host that switches
over `NhAssistantAdminTab` exhaustively handles `subject-sets`. Agent packages carry the sets as data an agent's
triggers name (`PackageAgent.subjectSets`, `PackageSubjectSet`, part kind `subjectSet` of `AgentPackagePartKind`
with its lockable fields in `NH_ASSISTANT_PACKAGE_LOCK_FIELDS`): the export dialog offers them for locks, and the
import preview names a set whose source the host lacks or that differs from the host's set. The
same page pauses, stops, switches off
and resumes an agent and each skill (an agent or skill that is off offers "Switch on", which
replays nothing, and an agent that started off in code says so; a stopped agent says, from
`offBeforeStop` on `AdminAgent` and `AgentState`, whether releasing the kill switch switches it back
off or makes it work again, while "Resume" switches it on), puts them in shadow or live or
lets the code decide again
(`setAgentShadow`, `setSkillShadow`), and replaces the technical account of an agent that
answers to one (`setServiceAccount`), each with an optional reason; a thread view marks a
shadow thread, which only administrators reach. While agent work is off on the host
(`agentWork: false` on `AdminAgent`, `AgentState` and `AssistantStatus`, SPM-365), the agent list
shows a banner above the agents, whose statuses stay as they are, and resuming a paused agent or skill
answers `assistant-agent-work-off`; test it with `agentWork` in the mock scenario or
`NhAssistantMockBackend.setAgentWork`.

Each agent on that page also opens its run configuration
(`NhAssistantAgentRunConfigurationComponent`). Skills and triggers in code are read only;
skills, triggers and, for agents created in the administration, run settings are data,
made only of the names `getRunCatalog` lists: trigger events, subject sets, rule handlers,
approval policies and profiles. Every choice is a searchable picker that shows a name with what it
means, approval policies with a sentence built from `approvalPolicySummaries`, and the technical
account is found by name through `searchAccounts` when the catalog reports `accountSearch`
(otherwise by its id, with the name `getAccounts` knows). The screens of the administration show a
person or account by its name only, with the account ID as the name's tooltip and a button that copies
it; they show the ID itself, labeled as an account ID, only while no name is known. The editor of a new agent asks how it is
used: in the chat, on its own (`offeredInChat: false`, kept out of the agent picker) or both,
whether to switch it on now (unticked sends `startsOff: true`), for an agent that runs on its own
whether it starts in shadow ("Start in shadow", ticked sends `startsInShadow: true`: once it has run
settings its runs work in its shadow threads until it is put live in the agent list; the skill form
offers "Switch on now" for a
new skill, next to its data classification and its "Accepts files" switch, which sends
`acceptsFiles` and is off for a new skill as the run settings' own switch is for a new agent), its
model profile among the run catalog's `profiles`
(the application's chat profile by default), its data classification (`public`, `internal`,
`confidential` or `restricted`, "Internal" by default, sent as `dataClassification` only when it
changes, with the server's `dataClassification` field error at the field; the server's `warnings`,
such as `classification-not-permitted`, show on the agent's card and next to the field, and for a
data skill with the saved message, on the skill and in its form, because a warning never refuses
the save), and what it works on: "All objects" or chosen kinds of objects by the names of the run catalog's
`subjectTypes`, "The whole application", "Per division" only when the catalog reports `divisions`,
and the run and view policy for the whole application from the catalog's `agentPolicies`. It sends
`worksOnSubjectTypes`, `worksOnAllSubjects`, `worksOnApplication`, `perDivision`, `runPolicy` and
`viewPolicy` together, shows the server's field errors (`worksOn`, `worksOnSubjectTypes`,
`perDivision`, `runPolicy`, `viewPolicy`) at their fields and refuses a choice of kinds of objects
without any. An agent in code says what it works on in its code; its card shows it read only, and an
agent that does not say shows "All objects" with the kinds it is known to work on
(`knownSubjectTypes`). The trigger forms offer an event that names its kind of object
(`RunBlock.subjectType`) only to an agent that works on it, and say how large the event's payload may be
when it reaches the agent's rules: the limits in effect of `RunCatalog.limits` (`AssistantLimitsInEffect`,
AO-6), 4,000 characters of JSON on a server without them (`NH_ASSISTANT_DEFAULT_LIMITS`). For a schedule of an agent that works on
the whole application, the trigger form and the guided setup ask what it runs for each time: "The
whole application" (the default, sent as `subjectSet: null`; once per division for an agent that
works per division) or every object in a subject set. The server's `subjectSet` refusal shows at
that choice, a stored schedule for the whole application of an agent that no longer works on it asks
for a set, and the trigger list names "The whole application" or "Every division". The run catalog
lists the platform's own type `nh-system` with `isSystem`; the editor and the agent cards never offer
or list it as a kind of object, and a subject link shows "The whole application" once instead of the
type name next to the same name. An
agent that works on its own continues in its run configuration's guided setup, which asks when it
starts, what it does, on whose behalf, who approves and its limits, and saves run settings, a skill
and a trigger in shadow or puts them live at once. Run settings read as questions with the rarely
changed options under "Advanced". A skill's tool choice lists the agent's tool selectors with the
tool's description or how many tools a pattern matches (pass the catalog with `tools`), and the
reason of every change is a note for other administrators that the agent never reads. Run settings name who the agent answers to (the person
responsible for the subject, a technical account or the agent itself); grants stay in
code, so in runs without a person the agent uses what that account may use, within its
tools, and an agent that answers to itself can only propose. Skills and triggers wait
for run settings on such an agent. A new skill or trigger starts
in shadow. A change of a skill runs in shadow by default as the skill's candidate, next to
the live version, until the administrator compares, promotes or discards it
(`compareSkillCandidate`, `promoteSkillCandidate`, `discardSkillCandidate`); choosing live
replaces the live version at once. The trigger form asks the same for a change of a saved trigger,
"Apply at once" by default as a trigger's change applied before, or "Evaluate in shadow next to the
live version first" (`apply: 'shadow'`): the change becomes the trigger's candidate (`DataTrigger.candidate`),
which fires into the agent's shadow threads next to the live version. The trigger list shows the
candidate with what it changes against the live version, field by field, its problem when it no
longer fits the code (`trigger-candidate`), the comparison of both versions with the events both,
only the live version or only the candidate started a run for (`compareTriggerCandidate`), and
promote and discard after a confirmation (`promoteTriggerCandidate`, `discardTriggerCandidate` with
the candidate's `version`), and every trigger's history (`getDataTriggerVersions`). A run of a
candidate carries `triggerVersion` and `triggerCandidate`. Saves and removals send the version they read and an
optional reason. The forms check required fields and numbers before sending; an
`assistant-validation` refusal carries the refused fields in `fieldErrors` of `NhAssistantError`, by
camelCase field name. Errors appear under their field, a form-level message next to the save button
and the first invalid field receives the focus; a failed action of a skill, trigger or agent shows
its error at that item. Settings that no longer fit the application, such as a removed rule
handler, stay out of effect until they are fixed.

The run configuration opens with the agent's flow: an ordered overview, not an editor, of what it
works on, when it runs (each trigger with what it runs for, from `CodeTrigger.subjectType`, the event's
`RunBlock.subjectType` or the schedule's subject set, and whether and for what it can be run now), how
it works (its rules or the model, its skills, its tools with where a run's proposal of each waits:
at the object a tool's `ToolCatalogEntry.subjectType` names, otherwise in the run's own thread, and
whether its MCP servers serve runs without a person by their `headlessUse` and whom the agent answers
to), whom it answers to (the run settings, or `codeRunSettings` and the technical account of an agent
in code), who approves its proposals (the policy sentence, also of skills with their own policy) and
its results (its groups, who sees them for the whole application and its three latest runs from
`getAgentRuns`). A problem of the server, a tool selector that no longer matches a tool, an MCP server
without background use and an agent without run settings show as a warning at the step they concern,
with the entry point that fixes them. Each step opens the form it summarizes below and returns the
focus to its entry point when the form closes; the agent editor, the technical account of an agent in
code, the runs view and the MCP servers belong to the host, which the component asks for with
`editAgent`, `changeAccount`, `openRuns` and `openMcpServers`. `nh-assistant-admin-agents` handles
them and returns to the run configuration after the editor or the runs; pass the MCP servers with
`servers`, otherwise their use stays unknown. `nh-assistant-admin` switches to its MCP servers tab
for `openMcpServers` of the agents page; a host that places `nh-assistant-admin-agents` itself handles
that output. The flow keeps to its host's width: one step under the other at every width, without a
graph library.

The run configuration lists the agent's consultations (`codeConsultations`, `dataConsultations`) in a
Consultations section. It shows for an agent with consultations and, once the run catalog reports a
`consultationCeiling`, for every agent, saying why an agent cannot get one: an agent in code that is
not consultable as data (`consultationCeiling: null`), an agent created here without run settings, the
ceiling's `maxConsultations`, or every kind of object it works on already has one. Consultations in code
are read only; a consultation defined as data is saved with `saveDataConsultation` and removed with
`removeDataConsultation`, each with the version it read. A new one can start off ("Start off", sent as
`startsOff: true`; when the ceiling reports `startsOff`, every new one does and the form says so): the
list marks a consultation that is off (`DataConsultation.off`), explains that asking agents get none
of its tools, and switches it on or off with `setDataConsultationState`
(`state: 'on' | 'off'`), without a new version. Its form offers the kinds of objects the agent
works on, a description and instructions with counters, who may ask (a role and one of the catalog's
`agentPolicies`), whether it only answers or also proposes, with the routes as explained choices, the
role and approval policy its proposals need, and under Advanced the agent's own tool selectors as check
boxes (`toolSelectors`; none checked offers every tool of the agent), its limits within the ceiling,
requests and MCP when the ceiling allows them, and the classification of its answers. A saved tool the
agent's selectors no longer cover stays checked with the reason until it is cleared, and saving it is
refused at the field, as the server's `toolSelectors: not-allowed` is. A route outside the agent's
`consultationCeiling`, and the route with the agent's account for the whole application, for an agent
that answers to the subject's responsible person or for an agent created here that answers for itself,
stays disabled with the reason; the form warns when four eyes keep the person who asked from deciding,
or when only the initiator would decide a proposal made with the agent's account, and shows the server's
`not-allowed` field error at its field. Each row says who may ask and who decides, names the agents whose
tool selectors select its consult tool (`askingAgents`, the second key; `openAgent` asks the host to open
that agent's editor, which `nh-assistant-admin-agents` does before it returns to the run configuration)
and its tools (`toolSelectors` of a consultation in code, `toolSelectorsInEffect` of one as data: every
tool of the agent, the selection, or none after `tools-not-allowed`), and lists its problems of kind
`consultation`. The route switches (`setConsultationRoutes`) show in the
section for every agent with consultations, in code or as data, and switch a route off for all of them at
once; the flow's "When it runs" step names the consultations with their askers, problems and an entry
point. The mock API plays the same rules with `consultationsAsData`, `consultableAsData`,
`consultationTools` and `dataConsultations`.

Below the run configuration `nh-assistant-admin-agents` shows the agent's hand-offs
(`nh-assistant-agent-hand-offs`) and shadow variants (`nh-assistant-agent-shadow-variants`). The
hand-offs (`getAgentHandOffs`) list those in code read only and those defined as data with their
version, sources, daily limit, generated tool and, out of effect, their problem; the form
(`saveDataHandOff`, `removeDataHandOff`) offers only the kinds of object and sources the `ceiling`
allows, says why an agent cannot accept one (no ceiling, no run settings, the ceiling's `maxHandOffs`,
every kind of object taken) and keeps a saved source the ceiling no longer allows only to clear it. The
shadow variants (`getShadowVariants`) list those in code and as data with whether they have run
settings and receive the agent's events; "New shadow variant" creates an agent from the live agent's
definition with `createAgent` and `shadowOf`, never offered in the chat, and the page continues in the
variant's run configuration to give it run settings. "Promote onto {agent}" on a data variant asks to
confirm first, says what the live agent keeps, offers to move the variant's skills too and calls
`promoteShadowVariant` with the live agent's version and the variant's (`ShadowVariant.version`); the
page then shows the live agent's new version (`ShadowVariantPromotion`) and the variant leaves the list,
and a change in the meantime shows `assistant-version-conflict` in the confirmation. A data variant
linked to an agent package shows its package and version (`ShadowVariant.packageId`,
`packageVersion`), and its confirmation also offers "As the package's next version", which sends
`asPackageVersion: true` instead of moving skills: all its parts replace the live agent's as an import
does, with the package's locks, and the live agent is linked to that package version
(`ShadowVariantPromotion.package` lists every part's outcome; SPM-344). A host that calls
`promoteShadowVariant` itself may send `uncarriedParts: 'relink'` (`ShadowVariantUncarriedParts`) with
`asPackageVersion`: the live agent's linked parts the variant does not carry then stay linked to the
package version with their locks, as parts with the outcome `kept-linked` (SPM-352); without it they
lose their link. The mock API plays the same rules with `handOffsAsData`, `shadowVariantsAsData`,
`codeHandOffs` and its agent packages.

An agent in code that works in people's chats only (`chatOnly` of `AdminAgent`, `ChatOnly()` in code;
SPM-343) shows a "Chat only" badge and a hint instead of what it works on, and its card offers no "Run
now", runs, run state changes or shadow mode; its run configuration stays for its skills as data. A
mock scenario declares one with `chatOnly: true` on a code agent; the mock then refuses its starts and
its shadow mode with `assistant-agent-does-not-work-on`, and `chatsAbout` names the object types people
may chat with it about.

Agent packages move agents with their configuration between hosts. "Export as package" on an agent's
card opens the export dialog with that agent chosen: the agents to take (exactly those), the package id
and version (empty for the server's defaults: the linked package's id and next version, otherwise the
first agent's id and 1), per part whether the package locks it whole or by fields of
`NH_ASSISTANT_PACKAGE_LOCK_FIELDS`, and the references to agents outside the selection with "Add";
choosing reads the administration and exports nothing, and "Download package" calls
`exportAgentPackage` and saves its `json` as `agent-package-{id}.json`. "Import package" checks a file
or pasted JSON with `previewAgentPackageImport` per agent and part, names the technical account of each
agent whose run settings answer to one (accounts never travel), applies changed skills and triggers
`live` or as candidates in `shadow`, relinks kept-local parts on request, offers "Let the existing agent
join the package" (`AgentPackageImportOptions.join`, AO-27) for an agent the host has with the package's id and
no package, shows "Joins the package" for every agent the check marks with `AgentPackagePart.joinsPackage`, and
imports with `importAgentPackage`, all or nothing. Every part a package links carries its `package`
(`PackagePartLink`, and `AgentPackageLink` on the agent): the forms show its locked fields read-only
with the package's lock, the lists offer "Unlink" with a reason (`unlinkAgentPackage`), removing a
locked part and deleting a linked agent are disabled, and `NhAssistantAgentMetadataSlot.readOnly` is
true for a locked value. To compare a shipped package with this host without an export, call
`readAgentPackageParts(agentIds)` (`AgentPackageParts`: the agents as an export builds them, with
`hashes` per part and without locks) and `getInstalledAgentPackage(packageId)` (`InstalledAgentPackage`
with `PackageAgentLinks` per agent, each part's link with `hash` and `changedLocally`); neither audits,
and a package the host never imported fails with `assistant-package-not-found` (SPM-353). The mock API
plays the same rules and starts with the packages of `admin.agentPackages` imported.

Values of an entry of agent metadata the application keeps on its host (`AgentMetadataEntry.hostOwn` and
`AgentMetadata.hostOwn`, `HostOwn()` in code, AO-28) never travel: the export dialog offers no lock for them and
names them under "Stays on this host", the export's `warnings` name each with the code `host-own-metadata`, and the
import dialog shows such a part `kept-local` as "This host's own" (`AgentPackagePart.hostOwn`) without a choice to
take the package's version. The mock API's `NhAssistantMockAgentMetadataEntry.hostOwn` plays the same rules.

For an application that keeps its packages in a repository, the export dialog offers "A folder of files
(ZIP)" next to "One JSON file": `exportAgentPackageFiles` (`AgentPackageFilesExport` with the `zip`, the
`fileName` the server named and the `warnings`) downloads the package as `agent-package-{id}.zip`, with
`package.json` and the instructions as Markdown, the rule scripts as JavaScript and the other parts as JSON
files (`NH_ASSISTANT_AGENT_PACKAGE_FILES_LAYOUT`). The import dialog takes such a ZIP of at most
`NH_ASSISTANT_AGENT_PACKAGE_MAX_ZIP_BYTES` next to a JSON file: `readAgentPackageFiles(zip)`
(`AgentPackageFilesRead`) has the server read it into the package, which the dialog checks and imports
as one written as JSON, and names the parts a person edited by hand (`AgentPackageEditedPart`, a change of
`AgentPackageEditedPartChange`); a ZIP that holds no package folder fails with
`assistant-package-files-invalid` (SPM-420). The transport sends a `Blob` body as it is, with its own type.
The mock API writes and reads the same folder layout and ZIP.

Rule scripts travel as parts `ruleScript` and `ruleScript:{skillId}` (`PackageAgent.ruleScripts`,
`PackageRuleScript`), labelled "Rule script" and "Rule script of skill …". A part the import saves as the
candidate next to its live version (`AgentPackagePart.asCandidate`: a rule script under the server's
`ImportAsCandidate()` or four eyes, AO-18, or a changed skill or trigger under `apply: 'shadow'`) says "Will be
saved as a candidate" in the check, "Saved as a candidate" after the import and "Waits as a candidate" for an
unchanged rule script whose candidate already is the package's version, each with the hint that the live
version keeps running until an administrator sets the candidate live. The rule script section names the
ceiling's `importAsCandidate`. The mock API applies the same rules from `admin.ruleScripts.importAsCandidate`.

The agent-run components refresh themselves: `NhAssistantLiveService.agentWork$` emits the
hub's `AgentWorkChanged` for every run, proposal or feedback change on a subject the user
belongs to, and the inbox, the thread view and the open panel session reload after a short
pause. The whole application lists no members, so the inbox and the boards also watch its agents'
work while they are shown (`NhAssistantLiveService.watchAgentWork()` returns the function that ends
the watch): the service asks the hub, which decides what the person may read, renews the watch when
the server says and after every reconnect, and stops with the last screen. A page of your own that
shows the work of the whole application watches it the same way while it is shown. Tool calls of proposals that closed without running read `not-executed`, and
proposals and the report show names (`decidedByDisplayName`, `authorDisplayName`) with the
id as fallback.

Show agent work on the application's own pages. Put `nh-assistant-subject-badge` on every row
of a list: badges on one page share one `POST subjects/{type}/summary` per tick through
`NhAssistantSubjectSummaryService` and refresh on agent-work updates of their subject. On a
detail page, load `nh-assistant-subject-suggestions` from `@newheap/platform-ai-chat/agent-runs`
lazily (for example in an `@defer` block) with the subject and the agent whose conversation the
page offers: it shows the open proposals of every agent with the viewer's own decision rights,
the feedback question after a rejection, and opens the conversation through
`NhAssistantPanelService.openSubject`, which creates the agent's thread without starting a run. It
names each agent by `AgentSubjectWorkAgent.displayNameKey` from the subject's work, so an agent kept
out of the chat, which the status does not list, shows its name rather than its id.

A proposal can wait at an object although a run for another subject made it, such as a weekly run for
the whole application that proposes to complete a project (`AgentProposal.placedBy`,
`AgentProposalOrigin`). The proposal cards of the inbox, the thread view and the subject suggestions
then say "Proposed by a run for the whole application" (with the division's name in a division) or
"Proposed by a run for another object" with its kind, never the other object's name, and offer that
run's conversation: `nh-assistant-agent-proposals`, `nh-assistant-agent-inbox` and
`nh-assistant-agent-thread-view` emit `openConversation` for `NhAssistantPanelService.open`, and
`nh-assistant-subject-suggestions` opens it in the panel itself and emits `runConversationOpened`, so
a host in a dialog makes room for the panel as after `conversationOpened`. The server checks the
reader's access to that conversation; the card never assumes it. The tool-call card of the run reads
`assistant-proposal-placed`, or `assistant-proposal-not-placed` when the object refused the proposal.
A call that a proposal guard found not needed reads `assistant-proposal-not-needed`: nothing was
proposed because the work is already done or no longer applies.

Let people run an agent now where they work. On an object's page, load `nh-assistant-object-agents`
(`NhAssistantObjectAgentsComponent`, `subjectType`, `subjectId`) from
`@newheap/platform-ai-chat/agent-runs` lazily, like the suggestions: it lists the agents that work on
the object and that the person may use (`NhAssistantAgentRunApiService.getObjectAgents`,
`AgentObjectAgents`), each with its latest run (`AgentLatestRun`: status, time and the first
`NH_ASSISTANT_RESULT_PREVIEW_LENGTH` characters of its result, shown as plain text), its open
proposals, "Run now" for people who may run it and, on demand, its work on the object in
`nh-assistant-agent-thread-view`; it emits `openConversation` for `NhAssistantPanelService.open`
and reloads on agent-work updates of the object. With `NH_ASSISTANT_SYSTEM_SUBJECT_TYPE` and
`NH_ASSISTANT_SYSTEM_GLOBAL_ID` it shows the agents of the whole application. "Run now" opens a modal
dialog with an optional instruction that sends `startAgent` and ends with a receipt that opens the
agent's conversation in the panel, also for an agent kept out of the chat, whose thread opens without
becoming the chat's agent. In the administration, "Run now" on an agent card asks what the agent works on
this time: "The whole application" when it works on it, a division found by name for an agent that
works per division, or an object of one of its kinds through the object picker. The server decides
who may run it (participants of an object; for the whole application the agent's run policy, by
default the administration policy) and its refusal shows in the dialog. The receipt
(`AgentTriggerReceipt.outcome`, `AgentTriggerOutcome`) is `started`, `queued`, `coalesced`,
`superseded`, `ignored`, `deduplicated`, `waiting` (a paused agent or skill, shown as a warning with
its `reasonCode`) or `deferred`; a refused start, such as `assistant-trigger-rate-limited` or
`assistant-agent-stopped`, arrives as an `NhAssistantApiError` with its registered code.

Show what a run did with `nh-assistant-run-result` (`NhAssistantRunResultComponent`, `runId`) from
`@newheap/platform-ai-chat/agent-runs`: what the run worked on, its status, trigger, start, duration and
usage, its whole answer (`NhAssistantAgentRunApiService.getRunResult`, `AgentRunResult`, at most
`NH_ASSISTANT_RUN_RESULT_MAX_LENGTH` characters, with a note when it was cut), the proposals it made,
those it placed at objects the person reads included, how many wait at objects the person may not see,
and its files, which download with `downloadRunArtifact`. It reads the person's live right to decide
the run's pending proposals with one `lookupProposals` and lets them decide those one by one or select
them all and decide them together, with the inbox's question after a rejection and its closed cards; a
person who may decide none of them sees no selection, and a pending proposal they may not decide says
who does. It names the personal MCP servers the run
left out with their reason (`AgentRunHistoryItem.mcpConnectionSkips`); the administration's runs view
and the flow view count them. The answer is model output: the component
renders it with the assistant's safe Markdown rendering, which keeps a strict set of tags and links and
shows inline HTML as text; never bind a result to `innerHTML` yourself. The client sends the active
language as `Accept-Language`, so a result whose rules wrote it per culture reads in the person's
language here, in the run histories, the object agents and on the boards; a model's answer reads as the
model wrote it. The server decides who sees a
run (readers of its object; for the whole application the agent's view policy, by default its required
policy; administrators every run) and a run the person may not see reads as not available. It emits
`openConversation` for `NhAssistantPanelService.open` and offers the run's conversation only where the
person may open it (`conversationLink` turns it off where that conversation is already shown). The
run timeline of the thread view opens it with "Show the result", and `nh-assistant-object-agents` shows
the latest run's whole result on demand. `getRunHistory` (`AgentRunFilter`, `AgentRunHistory`,
`AgentRunHistoryItem`) lists the runs a person may see with the server's filters and paging, up to
`NH_ASSISTANT_RUN_HISTORY_MAX_PAGE` per page. In the administration, "Runs" on an agent card opens
`nh-assistant-agent-run-history` (`NhAssistantAgentRunHistoryComponent`, `agentId`, `subjectTypes`) of
`@newheap/platform-ai-chat/admin`: every run of the agent (`NhAssistantAdminApiService.getAgentRuns`),
shadow runs marked, with its trigger, object, the beginning of its result, proposals, usage and
duration, filtered by kind of object, one object by id, the whole application, status and a period
whose last day counts in full; "Show the result" opens the run in `nh-assistant-run-result`.

Give approvers an overview in `nh-assistant-agent-inbox` (SPM-310). Its inputs `agentId`,
`subjectType`, `divisionId` and `runId` filter it, and changing one, or `grouped`, reloads it from the
first page. With `grouped` it asks the server for groups (`AgentInboxFilter.grouped`,
`AgentInbox.groups`) and shows a header per parent, such as a division or a project, and per subject,
with `groupByRun` also per run, and its description says so: grouped by object, the group with the
proposal that expires first on top, instead of the flat list's soonest expiry first; each group says how many of its proposals it shows of its total and
whether it continues on another page, and "Select group" selects only the shown pending proposals of the
group that the person may decide, never those on another page. The selection of
`nh-assistant-agent-proposals` follows the list: it keeps only the shown pending proposals the person may
decide, so a refresh of the same page keeps it while another page, filter or a decision elsewhere drops
what the list no longer shows, and "Approve selected" and "Reject selected" send only the shown
proposals, with the proposal hash the person saw, through `decideMany`. `markNew` (on by default) marks the
proposals made since the person's last visit of the inbox in its scope, the whole application or the
division of `divisionId`, keeps them marked while the inbox is shown and marks those that arrive live;
`recordVisit` (on by default) records the visit once after the first read (`visitInbox`,
`AgentInboxVisit`). Turn `recordVisit` off for an inbox that shows only part of the scope, as the
board's per-agent proposals do, so the next visit of the whole inbox still marks what the person did not
see. `nh-assistant-agent-proposals` takes the same `groups`, `groupByRun` and `newIds` for custom
layouts, and every proposal carries its `parent` (`AgentProposalParent`).

Filter the inbox by kind of action with its inputs `toolId` (one id or several,
`AgentInboxFilter.toolId`, at most `NH_ASSISTANT_MAX_INBOX_TOOL_FILTERS`), `expiresBefore` (an ISO
time; only proposals whose decision deadline is earlier) and `sort` (`AgentInboxSort`: `expiresAt` or
`createdAt`, earliest first); changing one reloads it from the first page. Build the host's own filter
on `NhAssistantAgentRunApiService.getInboxSummary` (`AgentInboxSummaryFilter`, `AgentInboxSummary`
with `AgentInboxAgentCount`, `AgentInboxToolCount` and `AgentInboxSubjectTypeCount`), which counts what
the inbox lists with the same filter: per agent, per kind of action with the name its cards show, per
subject type with its subjects, and how many expire before `expiringBefore`, 24 hours ahead. Label those
counts "listed": deciding still checks each proposal, so a person may be refused some of them. The
intake reviews page of the management portal offers the kinds and the expiry this way (SPM-310).

Let approvers decide the inbox's whole filter with its "Decide all N" (`decideAll`, on by default; turn
it off where people should decide one proposal at a time). It first shows what it decides: the overview
of `NhAssistantAgentRunApiService.getBulkDecisionOverview` (`AgentBulkDecisionFilter`,
`AgentBulkDecisionOverview` with `AgentBulkDecisionKind`) as "212 times Add office task, on 38 objects
(Project)" per kind of action and object type, the proposals of kinds that are decided one by one, which
stay in the list, and how many remain beyond one set of `NH_ASSISTANT_MAX_BULK_DECISION`, with an
optional reason. Approving or rejecting there decides exactly that set with `decideBulk`
(`AgentBulkDecisionResult`, `AgentBulkDecisionItem`, `AgentBulkDecisionOutcome`), and the inbox shows how
many succeeded, were refused and were no longer as shown, then reloads; a refused overview, such as an
expired one, shows its localized error. Changing the inbox's filter closes an open overview. Pass the
shown proposals, not their ids, to `decideMany`, so each decision is bound to the proposal hash the person
saw; a proposal of a tool that is decided one by one is refused there with
`assistant-individual-decision-required`.

For an inbox of many proposals pass `density: 'compact'` (`NhAssistantProposalDensity`) to
`nh-assistant-agent-inbox`, which passes it to `nh-assistant-agent-proposals` (SPM-277). Each proposal is
then one row: its object, kind of action, summary on one line, agent and expiry, with the markers that
must not disappear: its status once it no longer waits (such as stale or replaced), new, waiting for
someone else, from a consultation and the source of its rights. A row expands in place to the proposal's
card. The rows share one tab stop: the arrow keys, Home and End move between them, Enter expands a row
and Space selects it. While the focus is in a row, and never in a field or the feedback form, `j` and `k`
move, `x` selects, `a` approves and `r` rejects the proposal of the focused row, never the selection, and
`?` lists the keys; a held key decides nothing more. Rejecting stays one key with the optional question
afterwards, and when a decision takes the focused row away, the row that takes its place gets the focus.
The comfortable cards stay the default.

Show a group of agents on a page of the application with `nh-assistant-agent-board`
(`NhAssistantAgentBoardComponent`, `group`, optional `divisionId`) from
`@newheap/platform-ai-chat/agent-runs`, for example a "Project management" page for the group the server
registers with `AddAgentGroup`. Each agent the person may see gets a tile: what it works on, its latest
result for the whole application rendered with the assistant's safe Markdown rendering, "New" for what
arrived since the person's last visit of the board, "Run now" when the server says `canStart` (the
run-now dialog runs it for the whole application without asking), its open proposals, shown on demand
in `nh-assistant-agent-inbox` filtered by the agent and, on a division's board, by that division, and
its history with every result on demand. An
agent that works only on objects, or per division on the board of the whole application, shows what it
works on without a result. Showing the board records the visit (`visitBoard`) once, after it was read,
so the next visit marks what is new after this one; with live updates the board reloads by itself. It
emits `openConversation` for `NhAssistantPanelService.open`. `NhAssistantAgentRunApiService.getBoards`
(`AgentBoardList`), `getBoard` (`AgentBoard`, `AgentBoardAgent`) and `visitBoard` (`AgentBoardVisit`)
are the calls behind it; an unknown board, or one of which the person sees no agent, reads as not
available. Guard the page's route and its navigation link with the permissions the agents' view
policies need. In the administration the agent editor lists the run catalog's `agentGroups`
(`AgentGroup`) for agents in code and agents created there, marks the groups of the agent's code and
saves the choice with `NhAssistantAdminApiService.setAgentGroups` (`AdminAgentGroups`); the agent cards
name the agent's groups.

For a board of busy agents pass `compact` (SPM-304): what an agent is about, its description and what
it works on, folds behind "About this agent", the latest result shows two lines with "More", which opens
the whole result where "Show the result" did, and the count of open proposals becomes the way to them.
The library reads no route parameters, so listen to `openInbox` (`NhAssistantBoardInboxRequest`, the
agent and the board's division, `null` for the whole application) and route to the application's inbox
filtered on them, with `recordVisit` off there because it shows only part of the inbox. While a host
listens, the count is that button in either density and the tile has no inline inbox; without a
listener the count of a compact tile opens the tile's own inbox, and a comfortable tile keeps "Show the
proposals". A compact tile's own inbox lists the proposals in compact rows without "Decide all", which
belongs in the full inbox; a comfortable tile's own inbox keeps both. The disclosures carry
`aria-expanded` and `aria-controls`.

Live updates connect to the hub path the server reports in `status.collaboration`,
using `@microsoft/signalr`, loaded on first use, and the same `getAccessToken`. When
a proxy serves the API below a prefix, set `hubBaseUrl` to that prefix (for example
`'/api'`), as for the NewHeap background operation hub. Set `liveUpdates: false` to
reload snapshots instead. When the hub's access policy needs the active division, return
it from `getHubQueryParameters` (`() => ({ divisionId })`): the NewHeap JWT handler copies
`divisionId` to `X-NH-ActiveDivisionId` on `/hub` paths, so WebSockets pass the policy
instead of falling back to long polling after refused attempts. The getter runs in the
assistant's injection context each time the connection starts; `access_token`, `id` and
`negotiateVersion` stay under the control of the library and SignalR.

For desktop notifications, copy `node_modules/@newheap/platform-ai-chat/push/nh-assistant-push-worker.js`
into the application's assets (for example to `/nh-assistant/`) and pass
`push: { serviceWorkerUrl: '/nh-assistant/nh-assistant-push-worker.js', openUrl }`.
The worker registers with its own scope, never controls pages and therefore coexists
with an application service worker. Notifications are on by default: the browser
asks for permission on the next message sent. The header bell turns them off or on,
is hidden when unavailable, and shows off or blocked states in its icon and tooltip.
The preferences view also explains a blocked permission. The worker shows a notification only while no
window of the application is focused, and a click opens the conversation in an open
window or through `#nh-assistant-conversation=<id>`. A notification about the proposals of a run
(one per person and run) also carries the run: subscribe to `NhAssistantPushService.openRun$` in the
application shell and open the application's inbox of that run, `nh-assistant-agent-inbox` with
`[runId]`, which lists every proposal of the run the person may decide (SPM-310: the management
portal's shell opens its intake reviews page with `?run=`). While the application subscribes, such a
click emits the run instead of opening the conversation, also from a new window through
`#nh-assistant-run=<runId>.<conversationId>`; without a subscriber it opens the conversation as before.
Copy the worker again after an upgrade, since the run arrives through it.

Test hosts and demos with `provideNhAssistantMockApi(script)` from
`@newheap/platform-ai-chat/testing`, registered after `provideNhAssistant` in the
same injector. The mock plays scripted turns as contract events over a real
event stream, including approvals, cancellation and the disabled flag, and serves
the preference and administration endpoints with the same rules as the server, so
the panel and the administration page are exercised without a model or assistant
back-end. Give the administration scenario a `runCatalog` with the building blocks the
application registers, `codeTriggers` for its triggers in code (with the `subjectType` they name up
front), `codeRunSettings` on agents in code, the `subjectType` of tools that declare their object and
`accounts` for the account search, so the run configuration and its flow show what the server shows; the mock refuses other names
with field errors, accepts only those accounts when there are some and treats an account id
starting with `unknown` as one that may not sign in. Give an agent created in the administration the
`runConfiguration` the application saves for it (`NhAssistantMockRunConfigurationPreset`: run
settings, skills and triggers as data, `shadow: false` for live ones): the mock saves it through its
own endpoints, fails the scenario at once for a part it refuses, and the administration shows the
agent's flow instead of the guided setup. `divisions`, `callerPolicies` and `runNow`
(`NhAssistantMockDivision`, `NhAssistantMockRunNow`) let the mock find divisions by name, decide who
may run an agent as the server does and record runs by hand that end at once with a result and open
proposals; `POST threads/start`, `GET threads`, a thread's runs and `GET subjects/{type}/{id}/agents`
answer with them. The mock also offers sharing, read state and in-memory live updates through
`NhAssistantMockLiveService`; `NhAssistantMockBackend.simulateParticipantTurn` lets a
colleague continue a conversation in a demo or test. A route may host its own assistant scope with route-level providers; put
the administration route under the same parent to share that scope.

Give each entry of agent metadata the application registers (`AddAgentMetadata`) an editor of the
application in the agent editor: register a standalone component per entry name with
`provideNhAssistantAgentMetadataEditors({ name, component, label })` in the providers of the
administration route, so it loads with the administration. The editor renders below the agent editor's
form in the entry's slot (`nh-assistant-agent-metadata`), injects `NhAssistantAgentMetadataSlot` for
the value, where it comes from and whether it is read-only, and saves with `slot.save(value)` or
`slot.remove()`, which go through `NhAssistantAdminApiService` with the entry's version; show
`slot.fieldErrors(field)` at the fields and use buttons of type `button`. The frame names the entry,
shows its source, the read-only notice and what a save did; a change of an agent created in the
administration is its next version, which the agent editor's next save continues on. There is no
generic form: an entry without an editor says that the application shows none. In the mock API give
`admin.agentMetadata` the entries with their checks and the agents' `metadata` their values.

Show untrusted Markdown documents, such as the files of a skill, a knowledge bundle or an upload, with
`nh-assistant-document` (`NhAssistantDocumentComponent`) instead of `innerHTML` or a Markdown pipe of the
application's own. It keeps the assistant's safety defaults: inline HTML shows as text, images as their
alt text, and a link keeps its address only for a heading of the document, an `https:`, `http:` or
`mailto:` address, which opens in a new tab, or another document of the bundle; `javascript:`,
`data:`, every other scheme and a path outside the bundle show as text. Pass the document's `path` and
the bundle's `siblingPaths`: a relative link resolves from the document's folder, or from the bundle's
root when it starts with `/`, and `linkClick` reports it as kind `document` with the sibling's `path`
and `fragment` without navigating, so the application opens that document. An `anchor` link scrolls to
the document's own heading, and an `external` link opens unless the handler calls
`event.preventDefault()`. `headingsChange` reports the headings, with ids unique per component, once they
are in the page, for a table of contents that calls `scrollToHeading(fragment)`.

Diagrams are optional and need no package in the library. Implement `NhAssistantDiagramRenderer` with
the fenced code languages it draws and a `render(source, language)` that loads the drawing library
lazily, for example `await import('mermaid')` configured without HTML labels, and returns SVG, or
rejects with a short reason. The document calls it only for top-level blocks of those languages,
sanitizes the SVG (no scripts, event handlers, links, images, `use`, foreign content, external
references or CSS that could load anything) and shows it in a shadow root, so its styles stay inside the
diagram. A block it cannot draw shows its source with `nh-assistant.document.diagram-failed` and the
renderer's reason; without a renderer the blocks stay code. The texts come with `provideNhAssistant`;
an application that shows documents without it starts `NhAssistantTranslationMerger` or translates the
`nh-assistant.document.*` keys itself.

The overview of an agent's page in the administration shows whether the assistant uses compositions and
the script tool for the agent now, per feature and channel, and why: on, not installed, not allowed by
the agent's code or for agents created in the administration, off for the agent, or off by the
application (`nh-ai-assistant`). An agent created in the administration switches them on in its tools,
within the run catalog's `compositionCeiling`; a feature outside it shows disabled with its reason.
An application that offers the features as a setting of its own shows the same effective state next to
its checkbox with `NhAssistantAdminApiService.getAgentCompositionStatus(agentId)`
(`AgentCompositionStatus`, reasons `AgentCompositionReason`), which needs the administration policy,
and reads it again after a save. The mock API answers it from the scenario's `admin.compositions`
(`installed` and the channels `on` per feature, `NhAssistantMockCompositions`) and
`admin.compositionsAsData`, and refuses a setting outside that ceiling with `compositions: not-allowed`
or `scripts: not-allowed`, as the server does. The sample's assistant settings page does it with its
own table (SPM-371).

Client tools (SPM-400) run in the person's own browser when the server declares them with
`AddClientTool` (`nh-ai-assistant`). Register one handler per declared tool id with
`provideNhAssistantClientTools(...)` next to `provideNhAssistant` in the same providers; the store names
those ids with each request that carries a turn, runs a handler only for a `client-tool.requested`
event of the person's own stream once that stream ended, never for a live update or a reloaded page,
and reports the result with `NhAssistantApiService.reportClientTool`, which streams the resumed turn.
A handler (`NhAssistantClientToolHandler`) starts in the assistant's injection context and returns a
`completed`, `declined`, `unavailable` or `failed` result with a dash-case `outcome`; a tool without a
handler reports `unavailable`, a handler that throws `failed`, and an outcome or id out of bounds is
left out. Treat the arguments as untrusted values: check them before they build a route or a form.
Prefer the built-ins of `@newheap/platform-ai-chat/client-tools`: `nhAssistantNavigateTool` navigates
to the route its `route` builds from checked arguments, or reports `route-not-allowed` for `null`, so
the model never names a URL; `nhAssistantModalTool` opens the application's own
`NhModalMutateBaseComponent` content (`component`, or `loadComponent` to keep it out of the initial
bundle) prefilled through `inputs`, refuses what `accepts` does not, and reports `saved` with the id
`resultId` chooses to return, `cancelled` when the person used the form's own close and `closed`
otherwise. The person saves through the application's normal API with their own rights, so the hand-off
needs no proposal. The tool call shows `awaiting-client` (`Running in the app`) while it waits.

### Files returned by tools (SPM-276)

The panel supplies its conversation id to `nh-assistant-thread`, which shows the files
tools saved with `INhAiArtifacts.SaveAsync` inside the assistant message that produced
them, using `AgentArtifact.messageId`. One listing request supplies all message cards.
Files stay with their original answer during later turns, reopening and virtual scrolling;
never infer their owner from the newest message, filename or timestamp. The list reloads
when the turn finishes and on reopening. Files without a recorded message (including
older servers) remain in the separate file list for compatibility. Each card shows the original
filename, version, content type and size, with a download action, error and retry states.
Downloads use the same host credentials/headers as the assistant API, create a temporary
browser blob and release it afterwards. The filename keeps its extension.

For a custom file view, import `NhAssistantArtifactsComponent` from
`@newheap/platform-ai-chat` and use
`<nh-assistant-artifacts [conversationId]="id" [busy]="turnRunning" />`.
`items` supplies already-loaded files without another listing request; omit it for a standalone list.
`compact` hides the standalone loading/empty state for inline use. A custom thread opts
in through `NhAssistantThreadComponent.conversationId`.
`NhAssistantApiService.getArtifacts` lists versions; `downloadArtifact` returns a
`Promise<Blob>`. Install the backend version that maps the conversation artifact routes
before upgrading the frontend. No host download page or public file URL is required.

The existing `NhAssistantAgentArtifactsComponent` export from `/agent-runs` and
`nh-assistant-agent-artifacts` selector remain aliases of this shared implementation.
It also supports agent threads, retaining their restricted-result protection.

## Avoid
- Building a generic JSON form for agent metadata, or editing it inside the agent editor's form; render
  the application's own editor in the entry's slot.
- Letting an application's editor of agent metadata save while `NhAssistantAgentMetadataSlot.readOnly`
  is true, or changing a field an agent package locks through your own screens; unlink the part first,
  as every save refuses the change with `{field}: locked`.
- Registering the metadata editors in the application's root providers, which loads the administration
  with the first page; register them on the administration route.

- Building a node editor or a graph of an agent's configuration beside the run configuration; its
  flow is the overview and each step opens the form that changes it.
- Rendering an agent's result (`AgentLatestRun.result`, `AgentRunHistoryItem.result` or
  `AgentRunResult.result`) as HTML or through an unsanitized Markdown pipe; it is model output. Show
  previews as text and the whole result with `nh-assistant-run-result`.
- Showing "Run now" from the client's own idea of who may run an agent; use the server's `canStart`.
- Grouping or sorting a page of the inbox in the client, or selecting a group's proposals beyond the
  page; ask for `grouped` and let "Select group" select what is shown.
- Keeping a selection of proposals of your own across pages or filters and deciding it in one call; a
  person decides only what is shown, which is what the list's own selection sends.
- Binding letter keys of your own to the proposals on the document or the page, or letting `a` decide
  the selection; the compact list's letters act only while the focus is in one of its rows (WCAG 2.1.4)
  and decide only that row's proposal.
- Recording an inbox visit from a list that shows only part of the inbox's scope; set `recordVisit`
  to `false` there.
- Building an agents page that reads each agent's runs and decides "new" itself; use
  `nh-assistant-agent-board`, which follows the server's visibility and the person's visits.
- Recording a board visit before reading the board; the visit then hides what is new.
- Reading a board's route parameters in the library's place, or embedding a full inbox in every tile of
  a busy board; listen to `openInbox` and route to the application's own filtered inbox.
- Sending the assistant requests through host `HttpClient` interceptors or
  `EventSource`; the library streams through `fetch` with the token from
  `getAccessToken`.
- Registering `provideNhAssistant` in feature components or placing more than one
  panel in the same injector scope.
- Showing the launcher from a host-side permission check alone; the server status
  and the access policy together decide visibility.
- Rendering model text or previews with `bypassSecurityTrustHtml` or custom
  `innerHTML`; use the thread component, which renders Markdown through a strict
  DOMPurify allow-list and shows inline HTML as text.
- Asserting rendered Markdown in a test right after the first `detectChanges`; the renderer loads on
  first use, so await `fixture.whenStable()` and detect changes again first.
- Rendering an untrusted document yourself, or inserting a diagram library's SVG into the page; use
  `nh-assistant-document` with an `NhAssistantDiagramRenderer`, and load the drawing library inside
  `render` rather than in the application's initial bundle.
- Displaying raw server messages. Show the translated `messageKey` of an `error`
  event and fall back to the code.
- Mapping HTTP statuses to texts or swallowing a failed catalog, search, lookup or download as
  "nothing found". Every assistant error carries a code with one status and its field errors; turn it
  into an `NhAssistantError` (`toNhAssistantError`), show it with its key and a generic fallback, at
  its field when `errors` names one, and offer Retry where it helps. `getAccounts` asks in parts of 50
  ids, the server's limit.
- Leaving a completed turn unexplained in a custom layout. Render
  `NhAssistantStore.notice` as a dismissible, non-blocking notice: it carries the
  `errorCode` of a `completed` turn (for example `assistant-tool-call-limit-reached`)
  or `assistant-no-answer` when the turn produced no answer text. Only `failed`
  turns use the blocking `error`.
- Deciding approvals outside the approval card or without the proposal hash of
  the pending approval.
- Offering an agent thread's proposals to the author of a turn, or to everyone with a role
  on the subject, instead of following `thread.decisions`; deciding a run's proposal
  through the conversation's `decide` stream.
- Listing every tool call as its own card in a custom thread, or folding an approval
  card into a collapsed tool group.
- Disabling the message editor while a turn runs, clearing a draft when blocked Enter
  is pressed, or stealing focus after the user moved to another control.
- Keeping the composer's unsent text in `localStorage` or `sessionStorage`, or placing
  `nh-assistant-composer` in a custom layout without `unsent` and `unsentChange`, so a closed
  drawer drops what the person typed.
- Showing `approval.summary`, raw scope ids or argument JSON as the primary approval
  explanation.
- Replacing library translations wholesale in the host files; override single
  keys only.
- Putting permissions, tokens, personal data or free text from forms into the page
  context, or treating it as authorization; send route, title and entity references
  only.
- Hiding the page-context icon or removing its tooltip and opt-out action.
- Putting an access token, page context or another user's identity in
  `getStateScope`, or sharing a scope between the live API and a mock playground.
- Importing `NhAssistantAdminComponent` in an eagerly loaded module or showing the
  administration link from a host permission check alone.
- Displaying, logging or prefilling an MCP server secret. Omit `secret` to keep it,
  send `""` to clear it, and send a new value only when the administrator replaces
  it.
- Enabling remote MCP tools by default or deriving their effect from remote
  annotations such as `readOnlyHint`; they are untrusted hints.
- Offering background runs with the server's own credential (`headlessUse: 'organization'`)
  for a server that forwards the user's token; it only offers `personal`, which needs the
  person's consent in `nh-assistant-mcp-connections`.
- Sending a stored MCP secret and a `secretReference` together; the editor sends one of
  them, and a new one replaces the other.
- Opening an MCP authorization with `noopener`, after an `await`, or accepting its
  completion message from any window but the popup for the started flow; completing it
  with anything but the starter's own session.
- Retrying an administration save after `assistant-version-conflict` without
  reloading the latest version.
- Offering free text for events, subject sets, rules, policies or profiles in a custom run
  configuration screen, or sending a skill change with `apply: 'live'` unless the
  administrator chose live over a candidate in shadow.
- Asking administrators for an account's GUID when the catalog reports `accountSearch`, or showing
  a refused save only at the top of the page instead of at its fields and next to the save button.
- Offering an agent that only works on its own in the chat; keep it out with `offeredInChat: false`
  or `HideFromChat()`.
- Offering "Run now", run states or shadow mode for a chat-only agent (`chatOnly`); it never runs on
  its own and the server refuses them.
- Typing object type ids or policy names in a custom agent screen; offer the run catalog's
  `subjectTypes` by name and its `agentPolicies`, and send what an agent works on as one set of fields.
- Listing the run catalog's `subjectTypes` as kinds of objects without leaving out `isSystem`, or
  offering a schedule "for the whole application" to an agent that does not work on it.
- Blocking new conversations while a turn runs, or rebuilding a second status list
  next to `activity`, `runningCount` and `unreadCount`.
- Marking conversations as read on arrival instead of when the user sees them.
- Registering the push worker at the root scope next to an application service worker,
  requesting notification permission without a user action, or showing a notification
  while the user looks at the application.
- Sharing the invitation token in logs, analytics or a URL query string; keep it in the
  fragment.
- Overriding `Authorization` or other library headers through `getRequestHeaders`, or
  sending secrets in extra headers.
- Relying on `getRequestHeaders` alone for a hub whose policy needs a header value, or
  returning a token or another secret from `getHubQueryParameters`; URLs appear in
  server and proxy logs.
- Hiding proposals or runs in the host based on its own role checks instead of the
  subject role the server reports, or showing the content of a restricted result.
- Asking for a reason before an approver may reject a proposal, making the feedback
  question required, or showing other people's feedback texts outside the administrators'
  report.
- Requesting agent work once per list row, or importing the `agent-runs` entry point into an
  eagerly loaded page.
- Building subject links or subject type names in each screen; let the server's type
  registration name and link them, and override only routes that differ with `subjectLinks`.

## Verification

Run `npm --prefix src/Front-end run nh-ai-chat:test:compatibility` from the repository
root. It installs the local common, toast and assistant tarballs without peer
overrides, compiles a strict consumer on Angular 20/21/22 and runs its assistant
smoke check in headless Chrome. Set `CHROME_BIN` if Chrome is not auto-detected.

In the assistant playground (SPM-248), send `html`. Copy the safe link and check it has
only one `utm_source=sample-portal` alongside `view=brand` and `#colors`. The script link has no destination.

Run the library tests headless (`npm run nh-ai-chat:test -- --browsers=ChromeHeadless`):
the SSE parser handles fragmented chunks, keep-alive comments and terminal events;
the store turns a contract event sequence into the expected messages, tool calls
and approvals and sends the proposal hash exactly once, and a completed turn with
an error code or without answer text sets a notice while the conversation stays
usable; the launcher disappears for
`enabled: false` and a denying policy; model text with a script tag renders no
script; `en` and `nl` have identical keys and a regional language such as `nl-NL`
receives the `nl` texts; and the mock emits exactly the contract
event fields. The attachment tests check type, size and number before any upload, follow the
progress to the stored file, send it with the message, stop a removed upload, show failures and the
uploading state at the composer, show a message's files by name, type and size, fit a 375px screen
without horizontal overflow, and get the server's upload codes from the mock. The preference tests save, validate the 1,000-character limit and show
failures; the administration tests save context versions and report conflicts,
create, disable, reset and delete agents after confirmation, put an agent and a skill in
shadow and back and replace and restore a technical account, show for a stopped agent whether
releasing the kill switch switches it back off or makes it work again (and that the mock API serves
`offBeforeStop` as the server does), never render a stored
secret and send it only on replace or clear, ask a user name for `basic`, send a
`secretReference` instead of a secret and show the server's reference, certificate and
fallback transport, offer `personal` only for a forwarded token, keep synced MCP tools
disabled as changes, show remote hints as hints and warn after a remote schema change. For
OAuth servers they save only after discovery and confirmation, send the client secret only
when entered, connect the organization through the mock authorization window, report a
denied authorization and disconnect after confirmation. For personal connections they show the card
of an answer without a connection, connect from it and ask again, report a denied authorization on
the card, connect and disconnect in the preferences, hide the consent switch where background use is
not offered, and complete a redirect-mode return from its fragment. The
preference tests also allow and withdraw background use of a personal server. The run
configuration tests give an administration agent run settings, show refused fields and an
account that may not sign in, add a skill that starts in shadow and a trigger that is put
live, keep the run settings while skills or triggers remain, keep skills and triggers in
code read only, save a skill change as a candidate that is compared and promoted, save a trigger
change as a candidate that shows its changes, comparison and history and is promoted or discarded,
start a new agent in shadow, and start a consultation off and switch it on. They also
show errors at their fields and next to the actions before and after a refused save, choose the
technical account by name, and create an agent that works on its own through the guided setup, kept
out of the chat; the picker tests cover the combobox keys, filtering and the server search. The
page-context tests send the getter result read in the injection context, truncate
long fields, keep sending when the getter throws, and send `null` after the user
removes the chip. The UI-state tests restart the store, verify scoped restoration
and inaccessible-conversation fallback, and check that restored chats send only
the current page hint. In the
host, open the assistant playground and walk through a new conversation, a
streamed answer, a tool call, approve, reject, stop, an error, an agent switch,
the page-context tooltip and opt-out on a simulated project page, the preferences and the
administration tabs at desktop and mobile width in light
and dark mode. The collaboration tests run two conversations at once, mark only a
viewed conversation as read, show a colleague's turn live with a name, show an application
message that arrives while the tab streams a turn where loading the conversation again puts it, refuse a
decision about another participant's approval, create, revoke and join links, invite
from the directory and forget a conversation removed elsewhere (SPM-265). In the
playground, start a second prompt while the first still answers, watch the chip row
and the launcher badge, share the conversation and let the simulated colleague
continue it. The agent-run API tests call every agent-run endpoint with the documented
method and path, bind a decision to the proposal hash and report a four-eyes refusal
with its code; the transport tests send the extra headers without letting them replace
the library's own, and the live tests ask the hub to watch the whole application's agent work while a screen watches it,
renew the watch and stop with the last screen, the inbox reloads on a proposal of the whole application
while it is shown, not after it closed and not for a person without the agent's view policy
(`NhAssistantMockBackend.publishAgentWork`), and the live tests put `getHubQueryParameters` on the hub URL without
letting them replace `access_token`. The store tests offer each open proposal of an agent
thread to the approvers the server names, decide a run's proposal once with its hash
through the agent-run endpoint and reload the thread, and show a refused decision; the
thread tests label a trigger message as an event and give each approval card its own
right. The question tests offer the choices of a question only to its addressee, emit one answer,
show an answered, expired or cancelled question read-only in English and Dutch, follow the question
events in the reducer and answer through the mock API, which refuses another person and an expired
question. The agent-run component tests offer decisions only to people who may
decide, approve the proposal shown, resolve an unknown outcome without running it again,
start the agent with the trimmed message and drop the start notice once the run ended.
In the management portal, sign in as the project lead, open the
intake reviews page, start the reviewer for a project and follow its run, memory and
files, and decide a waiting proposal from the inbox. Let a manager create a project,
add the lead as approver on the project members page, open the thread in the assistant
panel as the lead and approve the proposal there; confirm that the hub connects over
WebSockets (SPM-277). The compact list tests keep the cards as the default, show a row's object, kind
of action, summary, agent, expiry and markers, expand a row in place to its card, move one tab stop with
the arrow keys, Home, End, `j` and `k`, select with Space and `x`, decide only the focused row with `a`
and `r` and ask afterwards, give the next row the focus, keep the letters out of fields, the feedback
form and modified keys, list the keys with `?` and return the focus with Escape, fit 375px and pass
through the inbox; on the intake reviews page choose "Compact list with keyboard keys" and decide with
the keys (SPM-277). The feedback tests keep sending disabled until a category is chosen,
send one proposal through `PUT` and several through the bulk endpoint, offer the question
after a rejection and on closed proposals the caller may comment on, and give the panel's
approval card the question only for proposals the user rejected; the report tests load
the summary, list and export with the chosen period and filters. Reject a proposal on the
intake reviews page, answer the question, and open the report as an administrator
(SPM-279). Open the project directory and assert one summary request for all badges, open a
project's dialog and decide or reject its suggestions there, and open the reviewer's
conversation from it (SPM-280). In the assistant playground's administration, open the
project planner's run configuration, add a skill by the progress-note rules and see it in
shadow next to the skills in code (SPM-295). In the portal's real assistant administration, sign in
as the project lead and open the project starter's run configuration: the account by name, the
policy explained, the kickoff skill and its live trigger (SPM-298). The flow tests show an agent created
here and one in code as six ordered steps with what each trigger runs for, where a tool's proposals
wait and which MCP servers serve runs without a person; they show a trigger that no longer fits, a tool
that is no longer offered and a server without background use at their step, open every form from its
step and return the focus, open the editor and the runs and come back, open the MCP servers tab, ask
an agent without run settings for the guided setup, retry its latest runs after a coded failure and fit
375px without scrolling sideways. In the portal's real administration, open the run configuration of
the project starter, the project follow-up and the project planner and read each as one flow (SPM-298). The subject tests name the
type and open the server's link through the router, keep a modified click for the browser, apply a
host's `subjectLinks` override, refuse links that are neither in the application nor `https`, and
search a type's readable subjects by name or name a subject given by id through the mock API. In the
portal, follow a project's link in the intake reviews inbox and see that project selected (SPM-301).
The works-on tests show an agent in code with its statement and one that does not say with its known
kinds, create an agent that works on tasks and the whole application with a run policy, refuse a
choice without kinds of objects before the server is called, edit it back to all objects, offer per
division only with divisions, offer a typed event only to agents that work on its kind, and check the
mock API's field errors. The whole-application tests offer "The whole application" to a schedule
only for an agent that works on it, send `subjectSet: null`, require a set otherwise, show the
server's refusal at the choice, name "Every division" for a per-division agent, keep the choice
within 375px, offer per division with and without divisions, keep `nh-system` out of the kinds, name
a subject of the whole application once in the proposal cards and the thread view, and check that the
mock API lists `nh-system`, refuses a schedule without a set for an agent that does not work on the
application and puts a narrowed one out of effect (`not-worked-on`). In the assistant playground's
administration, the project planner shows that it works on projects, the project assistant shows all
objects with projects as known, and per division is offered because the sample lists its divisions
(SPM-302). The run-now tests open the dialog from an agent card, run the agent for the whole
application with the whole application chosen and focused, on an object chosen with the picker after
asking for one, and in a division found by name; they offer only what the agent works on, show the
server's refusal in the dialog, return focus and open the conversation from the receipt. They also show
a paused agent's `waiting` receipt as a warning, a `deferred` one as information and a refused start
with its coded text. The error tests download files with coded errors, keep a failed run catalog,
search, lookup and account name lookup visible with Retry, name accounts without their ID next to the
name and label the ID of an account without a name, show the outcome of a redirect-mode
connection on its card, show the MCP server editor's and the runs view's field errors at their fields,
and check that the mock API answers every code with the server's status (one shared table), caps
account lookups at 50 ids and keeps proposals of the whole application to people who pass the
agent's view policy. The object
agents tests list the agents of a project and of the whole application, run one now on the object
without asking what, show its latest result shortened with an ellipsis and its open proposals, open
its work on demand, offer no run to a reader, show the empty and failed states and stay within 375px.
The subject picker names the whole application as the one subject of an app-wide agent and searches
the divisions for a per-division agent, and a form of the assistant keeps its fields within a 375px
page that sets no `box-sizing` of its own. The portal's project editor shows the agents of the project
with `nh-assistant-object-agents`, and the playground's administration runs the project follow-up now
(SPM-303). The placed-proposal tests name the run of the whole application, of a division and of
another object of an unnamed or a named kind on the cards, emit its conversation from the list, the
inbox and the thread view, open it in the panel from the subject suggestions, keep the line within
375px, decide a placed proposal from the inbox, and let the mock API serve and decide such proposals
(`NhAssistantMockScenario.proposals`, `NhAssistantMockProposal`) with the server's validation. The
portal's intake reviews inbox and the project editor's suggestions open the follow-up's conversation
of the whole application from its proposals at a project (SPM-302). The run-result tests render an
answer with inline HTML, an image and a script link as safe Markdown without running anything, say
when an answer was cut, when a run kept none and when it is not available, list the visible and count
the hidden proposals, download a file, open a run's result from the run timeline and the object agents,
and stay within 375px; the runs-view tests list every run of an agent with shadow runs marked, send the
status and the period, refuse an inverted period at its field, narrow to one object, open a run and
return focus to its action, and let the mock API list and filter runs with the server's visibility and
validation (`NhAssistantMockScenario.runs`, `NhAssistantMockRun`). A result the rules wrote per culture
(`results` of `NhAssistantMockRun` and `NhAssistantMockRunNow`) reads in the request's language in the
mock API's results, histories, object agents and boards, and the run-result tests show it to an English
and a Dutch reader. The playground's administration shows earlier runs of the project follow-up
(SPM-304). The board tests show a group's tiles with
what each agent works on, render the latest result as safe Markdown, mark what is new, record the
visit once after reading the board, show no "New" on the next visit, open the whole result, the
history and run now, show a board that is not available, and keep one column without sideways scrolling
at 375px and several columns on a wide page; the inbox overview tests show that an agent's proposals on
a division's board ask the inbox for that division and on the board of the whole application for none; the editor tests save the groups an administrator chooses
and mark those of the code, and the mock API serves groups, memberships, boards and visits with the
server's validation (`NhAssistantMockScenario.agentGroups`, `NhAssistantMockAgentGroup`). The portal's
Project management page shows the group's board with the project follow-up against the real back-end,
and the playground shows it on the mock API (SPM-304). The compact board tests fold what an agent is
about behind its disclosure, show two lines of the result with "More", which opens the whole result,
and fit 375px; the board routing tests emit the agent and the division from the count of open
proposals to a host that listens, in either density, without an inline inbox, and open the tile's own
inbox from the count of a compact tile while nobody listens, in rows and without "Decide all", which a
comfortable tile's own inbox keeps. The portal's Project management board is
compact, and the follow-up's count of open proposals opens the intake reviews inbox filtered on the
follow-up (SPM-304).
The inbox overview tests pass the division, run and grouping to the inbox and reload from the first
page when one changes, render a header per group and subject and per run, say how much of a group is
shown and that it continues, select with "Select group" only the shown pending proposals the person may
decide, mark what is new since the last visit and what arrives while shown, record the visit once, and
let a run result's reader select and decide the run's proposals; the mock API serves parents, the
division filter, the grouped order with its totals and the inbox's visits (SPM-310). The tests of the
inbox by kind of action pass `toolId`, `expiresBefore` and `sort` to the inbox and reload from the first
page when one changes, and the mock API filters and sorts by them and counts per agent, kind of action
and subject type what it lists, as the server does (`nh-assistant-inbox-by-kind.spec.ts`). The tests of
deciding the whole inbox show "Decide all" with its overview per kind, the proposals that stay, the
tallies afterwards, the overview's own filter, token and reason, a refused decision and the switch, and
let the mock API serve the overview, a decision of its set once, a repeat, an unknown token and the
versions and individual decisions of several by id (`nh-assistant-inbox-bulk-decision.spec.ts`). The
selection tests keep a selection through a refresh of the same page, drop it on the next page so
"Approve selected" sends only the proposal selected there, and drop a proposal the host no longer shows,
also when it comes back (SPM-310).
SPM-248, SPM-253, SPM-265, SPM-277, SPM-279, SPM-280, SPM-295, SPM-298, SPM-301 to SPM-304 and SPM-310
are the executable references.

Render a document with inline HTML, a `javascript:` link, a relative link to another document of the
bundle, a diagram and a diagram with a mistake: nothing runs, the relative link opens the other document
at its heading, the drawing library loads only once a document has a diagram, and the broken block
shows its source with the reason (SPM-336).
