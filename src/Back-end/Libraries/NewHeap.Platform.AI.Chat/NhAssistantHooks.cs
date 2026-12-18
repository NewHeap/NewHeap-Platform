namespace NewHeap.Platform.AI.Chat;

/// <summary>
/// The kind of content-free assistant event delivered to <see cref="INhAssistantBusinessAuditSink"/>.
/// </summary>
public enum NhAssistantAuditEventKind
{
    ToolInvoked = 0,
    ApprovalRequested = 1,
    ApprovalApproved = 2,
    ApprovalRejected = 3,
    ApprovalExpired = 4,
    AdminContextUpdated = 10,
    AdminAgentCreated = 11,
    AdminAgentUpdated = 12,
    AdminAgentDeleted = 13,
    AdminAgentReset = 14,
    AdminMcpServerCreated = 15,
    AdminMcpServerUpdated = 16,
    AdminMcpServerDeleted = 17,
    AdminMcpServerSynced = 18,
    AdminMcpToolUpdated = 19,

    /// <summary>
    /// The owner created or replaced the invitation link of a conversation.
    /// </summary>
    ConversationShareLinkCreated = 20,

    /// <summary>
    /// The owner revoked the invitation link of a conversation.
    /// </summary>
    ConversationShareLinkRevoked = 21,

    /// <summary>
    /// A person joined a conversation through its invitation link. <see cref="NhAssistantAuditEvent.ObjectId"/> is that person.
    /// </summary>
    ConversationParticipantJoined = 22,

    /// <summary>
    /// The owner invited a person directly. <see cref="NhAssistantAuditEvent.ObjectId"/> is that person.
    /// </summary>
    ConversationParticipantInvited = 23,

    /// <summary>
    /// The owner removed a participant. <see cref="NhAssistantAuditEvent.ObjectId"/> is that person.
    /// </summary>
    ConversationParticipantRemoved = 24,

    /// <summary>
    /// A participant left a conversation.
    /// </summary>
    ConversationParticipantLeft = 25,

    /// <summary>
    /// A trigger started, queued or joined an agent run. <c>ResultCode</c> is the trigger outcome.
    /// </summary>
    AgentTriggerAccepted = 30,

    /// <summary>
    /// A trigger was rejected, ignored or deduplicated. <c>ResultCode</c> is the reason.
    /// </summary>
    AgentTriggerRejected = 31,

    /// <summary>
    /// An agent run ended. <c>ResultCode</c> is the run status, followed by the failure code as
    /// <c>status:code</c>; <see cref="NhAssistantAuditEvent.RunStatus"/> and
    /// <see cref="NhAssistantAuditEvent.RunFailureCode"/> carry them apart. The run facts
    /// <see cref="NhAssistantAuditEvent.TriggerKind"/>, <see cref="NhAssistantAuditEvent.Shadow"/>,
    /// <see cref="NhAssistantAuditEvent.SkillVersion"/>, <see cref="NhAssistantAuditEvent.TriggerVersion"/>
    /// and <see cref="NhAssistantAuditEvent.ModelCallCount"/> let an audit sink count runs, runs without a
    /// model call and shadow runs per agent, skill and trigger without reading the assistant's tables.
    /// </summary>
    AgentRunEnded = 32,

    /// <summary>
    /// An approved agent proposal finished executing. <c>ResultCode</c> is the proposal status. For a
    /// tool the application executes, the application's report sets
    /// <see cref="NhAssistantAuditEvent.ExecutionOutcome"/> and <see cref="NhAssistantAuditEvent.ExecutionCode"/>,
    /// and a report deadline that passed without a report records <c>execution-unknown</c> with the
    /// execution code <c>report-overdue</c>.
    /// </summary>
    AgentProposalExecuted = 33,

    /// <summary>
    /// A person resolved an execution with an unknown outcome.
    /// </summary>
    AgentProposalResolved = 34,

    /// <summary>
    /// An administrator or the application stopped an agent (the kill switch): its active runs
    /// were cancelled. <c>ResultCode</c> is <c>cancelled-{count}</c>.
    /// </summary>
    AdminAgentRunsStopped = 35,

    /// <summary>
    /// An administrator or the application resumed a paused or stopped agent, or switched on one
    /// that was off. <c>ResultCode</c> is <c>resumed-{count}</c>, the runs it started for waiting
    /// inputs.
    /// </summary>
    AdminAgentRunsResumed = 36,

    /// <summary>
    /// An assistant consulted an agent. <c>ResultCode</c> is <c>completed</c> or the refusal or
    /// failure code; <see cref="NhAssistantAuditEvent.ConsultationId"/> names the record when the
    /// consultation started.
    /// </summary>
    AgentConsulted = 37,

    /// <summary>
    /// An assistant asked an agent to work on a subject. <c>ResultCode</c> is the trigger outcome or
    /// the refusal code.
    /// </summary>
    AgentRequested = 38,

    /// <summary>
    /// A person said what was wrong with a closed agent proposal. <c>ResultCode</c> is the feedback
    /// category; the text never reaches the audit sink.
    /// </summary>
    AgentProposalFeedbackGiven = 39,

    /// <summary>
    /// An administrator exported the proposal feedback of an agent. <c>ObjectId</c> is the agent.
    /// </summary>
    AdminAgentFeedbackExported = 40,

    /// <summary>
    /// An open or approved proposal closed as stale because an application guard reported that it
    /// no longer fits. <c>ResultCode</c> is the kind and the guard's reason code as
    /// <c>kind:reason</c>, and <c>ObjectId</c> the stage (revalidation, decision or execution); no
    /// content is recorded.
    /// </summary>
    AgentProposalInvalidated = 41,

    /// <summary>
    /// An agent did not record a proposal because the same one is open or was rejected recently.
    /// <c>ApprovalId</c> is the existing proposal and <c>ResultCode</c> the outcome
    /// (<c>assistant-proposal-already-open</c> or <c>assistant-proposal-recently-rejected</c>).
    /// </summary>
    AgentProposalDeduplicated = 42,

    /// <summary>
    /// A newer proposal for the same objects replaced a pending one, which is withdrawn.
    /// <c>ApprovalId</c> is the replaced proposal and <c>ObjectId</c> the newer one.
    /// </summary>
    AgentProposalSuperseded = 43,

    /// <summary>
    /// An administrator or the application paused an agent: it starts no runs and its events wait.
    /// <c>ResultCode</c> is <c>paused</c>.
    /// </summary>
    AdminAgentPaused = 44,

    /// <summary>
    /// An agent handed work on a subject to another agent. <c>AgentId</c> is the target,
    /// <c>AskingAgentId</c> the source and <see cref="NhAssistantAuditEvent.SourceRunId"/> its run;
    /// <c>RunId</c> is the target's run once there is one. <c>ResultCode</c> is the outcome or the
    /// refusal code. The message is never recorded.
    /// </summary>
    AgentHandedOff = 45,

    /// <summary>
    /// An administrator exported the evaluation of a shadow variant against its live agent.
    /// <c>ObjectId</c> is the variant; <c>AgentId</c> the live agent.
    /// </summary>
    AdminAgentEvaluationExported = 46,

    /// <summary>
    /// An administrator started a replay of recorded runs into a shadow variant. <c>ObjectId</c> is
    /// the replay, <c>AgentId</c> the variant and <c>AskingAgentId</c> the agent whose runs it replays.
    /// </summary>
    AdminAgentReplayStarted = 47,

    /// <summary>
    /// An administrator or the application changed the shadow mode of an agent, or of one skill
    /// with <c>SkillId</c>. <c>ResultCode</c> is <c>shadow</c>, <c>live</c> or <c>code</c> when the
    /// code decides again.
    /// </summary>
    AdminAgentShadowChanged = 48,

    /// <summary>
    /// An administrator or the application changed the technical account that answers for an
    /// agent's runs. <c>ObjectId</c> is the account that answers now; <c>ResultCode</c> is
    /// <c>set</c>, or <c>code</c> when the account in code answers again.
    /// </summary>
    AdminAgentServiceAccountChanged = 49,

    /// <summary>
    /// An administrator or the application saved or removed a skill defined as data.
    /// <c>ObjectId</c> and <c>SkillId</c> are the skill, <c>AgentVersion</c> its version and
    /// <c>InstructionsHash</c> the hash of its instructions; <c>ResultCode</c> is <c>created</c>,
    /// <c>changed</c> or <c>removed</c>.
    /// </summary>
    AdminAgentSkillDefinitionChanged = 50,

    /// <summary>
    /// An administrator or the application saved, removed or put in shadow or live a trigger defined
    /// as data. <c>ObjectId</c> and <c>TriggerId</c> are the trigger, <c>SkillId</c> the skill it
    /// starts and <c>AgentVersion</c> its version; <c>ResultCode</c> is <c>created</c>,
    /// <c>changed</c>, <c>removed</c>, <c>shadow</c> or <c>live</c>.
    /// </summary>
    AdminAgentTriggerDefinitionChanged = 51,

    /// <summary>
    /// An administrator or the application saved or removed the run settings of an agent created in
    /// the administration. <c>ObjectId</c> is the agent and <c>AgentVersion</c> the settings'
    /// version; <c>ResultCode</c> is <c>created</c>, <c>changed</c> or <c>removed</c>.
    /// </summary>
    AdminAgentRunSettingsChanged = 52,

    /// <summary>
    /// Headless requests to a <c>forward-user-token</c> MCP server received delegated tokens for the
    /// person the run acts for, or were refused them; one event per turn, server, person and outcome.
    /// <see cref="NhAssistantAuditEvent.ObjectId"/> is the server, <see cref="NhAssistantAuditEvent.ActorId"/>
    /// the person, <see cref="NhAssistantAuditEvent.ResultCode"/> <c>issued</c> or the refusal code and
    /// <see cref="NhAssistantAuditEvent.TokenCount"/> the number of tokens.
    /// </summary>
    McpDelegatedTokenIssued = 53,

    /// <summary>
    /// A person gave or withdrew consent to background use of an MCP server.
    /// <see cref="NhAssistantAuditEvent.ResultCode"/> is <c>allowed</c> or <c>withdrawn</c>.
    /// </summary>
    McpBackgroundUseChanged = 54,

    /// <summary>
    /// A personal or organization OAuth connection became active. <see cref="NhAssistantAuditEvent.ObjectId"/>
    /// is the server, <see cref="NhAssistantAuditEvent.ActorId"/> the person who connected it and
    /// <see cref="NhAssistantAuditEvent.ResultCode"/> <c>organization</c> or <c>user</c>.
    /// </summary>
    McpConnectionConnected = 55,

    /// <summary>
    /// An OAuth connection was removed; <see cref="NhAssistantAuditEvent.ResultCode"/> is <c>person</c>,
    /// <c>administrator</c>, <c>server-changed</c> or <c>retention</c>.
    /// </summary>
    McpConnectionDisconnected = 56,

    /// <summary>
    /// Renewing an OAuth connection failed permanently; its owner has to connect again.
    /// </summary>
    McpConnectionReauthorizationRequired = 57,

    /// <summary>
    /// An administrator revoked all personal connections of a server.
    /// </summary>
    AdminMcpConnectionsRevoked = 58,

    /// <summary>
    /// An administrator confirmed a server's authorization server and resource after discovery.
    /// </summary>
    AdminMcpServerAuthorizationConfirmed = 59,

    /// <summary>
    /// A run placed a proposal for another object in the agent's thread at that object.
    /// <see cref="NhAssistantAuditEvent.ConversationId"/> is the thread at the object,
    /// <see cref="NhAssistantAuditEvent.SubjectType"/> and <see cref="NhAssistantAuditEvent.SubjectId"/>
    /// name the object and <see cref="NhAssistantAuditEvent.ObjectId"/> is the run's own thread.
    /// </summary>
    AgentProposalPlaced = 60,

    /// <summary>
    /// A run's proposal for another object was not placed there.
    /// <see cref="NhAssistantAuditEvent.ResultCode"/> is the reason, one of
    /// <see cref="NhAssistantPlacementReasons"/>, and <see cref="NhAssistantAuditEvent.ObjectId"/> the
    /// object the call named as <c>type/id</c>, when it named a valid one.
    /// </summary>
    AgentProposalNotPlaced = 61,

    /// <summary>
    /// An administrator or the application switched an agent off, or one skill with
    /// <c>SkillId</c>: its triggers are ignored until it is switched on. <c>ResultCode</c> is
    /// <c>off</c>; switching it on again is <see cref="AdminAgentRunsResumed"/>.
    /// </summary>
    AdminAgentSwitchedOff = 62,

    /// <summary>
    /// A turn gave a file to the model. <see cref="NhAssistantAuditEvent.FileId"/>,
    /// <see cref="NhAssistantAuditEvent.FileName"/>, <see cref="NhAssistantAuditEvent.FileMediaType"/>
    /// and <see cref="NhAssistantAuditEvent.FileHash"/> name it,
    /// <see cref="NhAssistantAuditEvent.ObjectId"/> is how it reached the turn (one of
    /// <see cref="NhAssistantFileOrigins"/>) and, for a tool result, <c>ToolId</c> and
    /// <c>InvocationId</c> name the call. For a file a reading tool turned into text,
    /// <see cref="NhAssistantAuditEvent.FileReaderId"/> names the reader and
    /// <see cref="NhAssistantAuditEvent.FileTextCached"/> says whether the text came from the
    /// conversation's cache. Never its content.
    /// </summary>
    FileRead = 63,

    /// <summary>
    /// A turn did not give a file to the model. <see cref="NhAssistantAuditEvent.ResultCode"/> is the
    /// refusal, such as <see cref="NhAssistantErrorCodes.FileForbidden"/>; the file fields and
    /// <see cref="NhAssistantAuditEvent.ObjectId"/> are as for <see cref="FileRead"/>, without a hash
    /// when the file was not read.
    /// </summary>
    FileRefused = 64,

    /// <summary>
    /// An administrator or the application switched the routes of an agent's consultations within
    /// the ceiling in code. <see cref="NhAssistantAuditEvent.ResultCode"/> lists each route with
    /// <c>on</c>, <c>off</c> or <c>code</c>, such as
    /// <c>asker-decides=on;subject-agent-rights=off;subject-asker-rights=code</c>.
    /// </summary>
    AdminAgentConsultationRoutesChanged = 65,

    /// <summary>
    /// An administrator or the application added, changed or removed a consultation defined as data.
    /// <see cref="NhAssistantAuditEvent.SubjectType"/> and <see cref="NhAssistantAuditEvent.ObjectId"/>
    /// name its subject type, <see cref="NhAssistantAuditEvent.AgentVersion"/> and
    /// <see cref="NhAssistantAuditEvent.ConsultationVersion"/> its version,
    /// <see cref="NhAssistantAuditEvent.InstructionsHash"/> the hash of its instructions and
    /// <see cref="NhAssistantAuditEvent.ResultCode"/> is <c>created</c>, <c>changed</c> or
    /// <c>removed</c>. Never its description or instructions.
    /// </summary>
    AdminAgentConsultationDefinitionChanged = 66,

    /// <summary>
    /// The application posted a message into a conversation with
    /// <see cref="INhAssistantConversationMessages.PostAsync"/>. <see cref="NhAssistantAuditEvent.ActorId"/>
    /// is <c>application</c>, <see cref="NhAssistantAuditEvent.ObjectId"/> the message and
    /// <see cref="NhAssistantAuditEvent.ResultCode"/> <c>posted</c>, or <c>notified</c> when the
    /// conversation's people were notified too (by Web Push, in the application's inbox or both);
    /// <see cref="NhAssistantAuditEvent.ApplicationMessageTrusted"/> says whether the model follows it
    /// as the application's instruction; for an agent thread
    /// <see cref="NhAssistantAuditEvent.SubjectType"/> and <see cref="NhAssistantAuditEvent.SubjectId"/>
    /// name its subject. The text, title, link and sender are never recorded. A repeated post with the
    /// same idempotency key records nothing.
    /// </summary>
    ApplicationMessagePosted = 70,

    /// <summary>
    /// An administrator or the application stored or removed the value of an agent metadata entry
    /// (<c>AddAgentMetadata</c>). <see cref="NhAssistantAuditEvent.AgentId"/> is the agent,
    /// <see cref="NhAssistantAuditEvent.ObjectId"/> and <see cref="NhAssistantAuditEvent.MetadataEntry"/>
    /// the entry's name, <see cref="NhAssistantAuditEvent.AgentVersion"/> the agent's new version for an
    /// agent created at runtime or the override's version for an agent in code, and
    /// <see cref="NhAssistantAuditEvent.ResultCode"/> <c>created</c>, <c>changed</c> or <c>removed</c>.
    /// Never the value.
    /// </summary>
    AdminAgentMetadataChanged = 71,

    /// <summary>
    /// The assistant handed an approved proposal of a tool the application executes
    /// (<see cref="NhAssistantBuilder.ExecuteInApplication"/>) to the application's
    /// <see cref="INhAssistantProposalExecutor"/>, once per hand-off, right before the executor runs.
    /// <see cref="NhAssistantAuditEvent.ResultCode"/> is <c>handed-off</c>. How the execution ended follows
    /// as <see cref="AgentProposalExecuted"/>: the application's report, or its executor's refusal, with
    /// <see cref="NhAssistantAuditEvent.ExecutionOutcome"/> and <see cref="NhAssistantAuditEvent.ExecutionCode"/>;
    /// an executor that threw or a report deadline that passed as <c>execution-unknown</c> with the
    /// execution code <c>hand-off-failed</c> or <c>report-overdue</c>. Never the arguments.
    /// </summary>
    AgentProposalHandedToApplication = 72,

    /// <summary>
    /// An administrator or the application added, changed or removed a hand-off defined as data
    /// (<see cref="NhAssistantBuilder.UseHandOffsAsData"/>). <see cref="NhAssistantAuditEvent.AgentId"/>
    /// is the agent that accepts it, <see cref="NhAssistantAuditEvent.SubjectType"/> and
    /// <see cref="NhAssistantAuditEvent.ObjectId"/> its subject type,
    /// <see cref="NhAssistantAuditEvent.AgentVersion"/> its version and
    /// <see cref="NhAssistantAuditEvent.ResultCode"/> <c>created</c>, <c>changed</c> or <c>removed</c>.
    /// Never its description.
    /// </summary>
    AdminAgentHandOffDefinitionChanged = 80,

    /// <summary>
    /// An administrator or the application exported agents as an agent package.
    /// <see cref="NhAssistantAuditEvent.ObjectId"/> and <see cref="NhAssistantAuditEvent.PackageId"/> are
    /// the package, <see cref="NhAssistantAuditEvent.PackageVersion"/> its version,
    /// <see cref="NhAssistantAuditEvent.PackageHash"/> the SHA-256 of its canonical JSON and
    /// <see cref="NhAssistantAuditEvent.PackageAgentCount"/> the number of agents in it;
    /// <see cref="NhAssistantAuditEvent.ResultCode"/> is <c>exported</c>. Never its content.
    /// </summary>
    AdminAgentPackageExported = 81,

    /// <summary>
    /// An administrator or the application imported an agent package, after every part was audited as
    /// its own save. <see cref="NhAssistantAuditEvent.ObjectId"/> and
    /// <see cref="NhAssistantAuditEvent.PackageId"/> are the package,
    /// <see cref="NhAssistantAuditEvent.PackageVersion"/> its version,
    /// <see cref="NhAssistantAuditEvent.PackageHash"/> the SHA-256 of its canonical JSON and
    /// <see cref="NhAssistantAuditEvent.PackageAgentCount"/> the number of agents in it;
    /// <see cref="NhAssistantAuditEvent.ResultCode"/> is <c>created</c> for a package the host did not
    /// have and <c>upgraded</c> otherwise. Never its content.
    /// </summary>
    AdminAgentPackageImported = 82,

    /// <summary>
    /// An administrator or the application unlinked an agent, or one part of it, from its agent
    /// package, so its locks no longer hold. <see cref="NhAssistantAuditEvent.AgentId"/> is the agent,
    /// <see cref="NhAssistantAuditEvent.PackagePart"/> and <see cref="NhAssistantAuditEvent.ObjectId"/> the
    /// part key (<c>*</c> for the whole agent), <see cref="NhAssistantAuditEvent.PackageId"/> and
    /// <see cref="NhAssistantAuditEvent.PackageVersion"/> the package; <see cref="NhAssistantAuditEvent.ResultCode"/>
    /// is <c>unlinked</c>, or <c>left-behind</c> when an upgrade no longer contains it.
    /// </summary>
    AdminAgentPackageUnlinked = 83,

    /// <summary>
    /// An administrator or the application assigned an MCP server to an agent, or removed the
    /// assignment, through <c>INhAssistantMcpServers</c>, without changing the agent's definition or
    /// version. <see cref="NhAssistantAuditEvent.ObjectId"/> is the server,
    /// <see cref="NhAssistantAuditEvent.AgentId"/> the agent and <see cref="NhAssistantAuditEvent.ResultCode"/>
    /// <c>assigned</c> or <c>unassigned</c>. A call that changes nothing is not audited; an agent save
    /// that replaces the agent's servers is audited as <see cref="AdminAgentUpdated"/>.
    /// </summary>
    AdminMcpServerAssignmentChanged = 90,

    /// <summary>
    /// An administrator or the application promoted a shadow variant created as data onto its live
    /// agent, after the change of the live agent, the skills it moved and the removal of the variant
    /// were audited as their own events. <see cref="NhAssistantAuditEvent.AgentId"/> and
    /// <see cref="NhAssistantAuditEvent.LiveAgentId"/> are the live agent,
    /// <see cref="NhAssistantAuditEvent.AgentVersion"/> its new version,
    /// <see cref="NhAssistantAuditEvent.ObjectId"/> the variant that was removed and
    /// <see cref="NhAssistantAuditEvent.ResultCode"/> <c>promoted</c>. Never the definition.
    /// </summary>
    AdminAgentShadowVariantPromoted = 91,

    /// <summary>
    /// The agent asked a question with <c>ask_question</c> in a person's chat (LS21) and the turn waits
    /// for its answer. <see cref="NhAssistantAuditEvent.InvocationId"/> is the question,
    /// <see cref="NhAssistantAuditEvent.ActorId"/> the person whose turn it is and
    /// <see cref="NhAssistantAuditEvent.ObjectId"/> the addressee. Never the question or its choices.
    /// </summary>
    QuestionAsked = 100,

    /// <summary>
    /// The addressee answered a question (LS21) and the turn continued.
    /// <see cref="NhAssistantAuditEvent.InvocationId"/> is the question, <see cref="NhAssistantAuditEvent.ActorId"/>
    /// the person who answered and <see cref="NhAssistantAuditEvent.ResultCode"/> <c>answered</c>. Never
    /// the answer.
    /// </summary>
    QuestionAnswered = 101,

    /// <summary>
    /// A question expired without an answer (LS21), found when its addressee answered too late.
    /// <see cref="NhAssistantAuditEvent.InvocationId"/> is the question, <see cref="NhAssistantAuditEvent.ObjectId"/>
    /// the addressee and <see cref="NhAssistantAuditEvent.ResultCode"/> <c>assistant-question-expired</c>.
    /// </summary>
    QuestionExpired = 102,

    /// <summary>
    /// An administrator or the application stored the reviewed settings of an MCP tool that no sync of
    /// its server has seen yet, such as a tool of a server the host cannot reach yet. The tool stays
    /// <c>missing</c>, without a schema, and no turn offers it until a sync sees it.
    /// <see cref="NhAssistantAuditEvent.ObjectId"/> is <c>&lt;server&gt;/&lt;remote name&gt;</c> and
    /// <see cref="NhAssistantAuditEvent.ResultCode"/> <c>enabled</c> or <c>disabled</c>. A later change of
    /// its settings is audited as <see cref="AdminMcpToolUpdated"/>.
    /// </summary>
    AdminMcpToolReviewedBeforeSync = 113,

    /// <summary>
    /// The first sync that saw an MCP tool reviewed before any sync
    /// (<see cref="AdminMcpToolReviewedBeforeSync"/>) made it <c>available</c> with its reviewed settings
    /// and the schema it saw, next to the server's <see cref="AdminMcpServerSynced"/>.
    /// <see cref="NhAssistantAuditEvent.ObjectId"/> is <c>&lt;server&gt;/&lt;remote name&gt;</c> in the
    /// server's spelling, <see cref="NhAssistantAuditEvent.ActorId"/> the actor of the sync and
    /// <see cref="NhAssistantAuditEvent.ResultCode"/> <c>enabled</c>, when the turns of its agents offer
    /// it from now on, or <c>disabled</c>.
    /// </summary>
    AdminMcpToolSeenAfterReview = 114,

    /// <summary>
    /// The application recorded a deferred proposal of an agent for a person without a run
    /// (<c>INhAssistantProposals.ProposeForAsync</c>), next to the proposal's
    /// <see cref="ApprovalRequested"/>. <see cref="NhAssistantAuditEvent.ActorId"/> and
    /// <see cref="NhAssistantAuditEvent.InitiatorActorId"/> are the person,
    /// <see cref="NhAssistantAuditEvent.ConversationId"/> the agent's thread at the subject that
    /// <see cref="NhAssistantAuditEvent.SubjectType"/> and <see cref="NhAssistantAuditEvent.SubjectId"/>
    /// name, <see cref="NhAssistantAuditEvent.ApprovalPolicyId"/> the policy the proposal waits under and
    /// <see cref="NhAssistantAuditEvent.IdempotencyKey"/> the application's key;
    /// <see cref="NhAssistantAuditEvent.ResultCode"/> is <c>assistant-proposal-recorded</c>. Never the
    /// arguments or the presentations. A repeat with the same key records nothing.
    /// </summary>
    AgentProposalRecordedForPerson = 120,

    /// <summary>
    /// The application's report of a proposal approved in a person's chat started a follow-up turn there
    /// (<see cref="NhAssistantApplicationExecutionBuilder.ContinueChatAfterReport"/>), which nobody typed.
    /// <see cref="NhAssistantAuditEvent.TurnId"/> is that turn; <see cref="NhAssistantAuditEvent.ActorId"/> and
    /// <see cref="NhAssistantAuditEvent.InitiatorActorId"/> are the person whose rights it runs with, the one
    /// whose turn made the proposal; <see cref="NhAssistantAuditEvent.ApprovalId"/> is the reported proposal,
    /// <see cref="NhAssistantAuditEvent.ResultCode"/> its status after the report and
    /// <see cref="NhAssistantAuditEvent.Channel"/> <c>execution-report</c>, which every event of the turn names.
    /// </summary>
    ChatFollowUpStarted = 121,

    /// <summary>
    /// A report of a proposal approved in a person's chat started no follow-up turn there.
    /// <see cref="NhAssistantAuditEvent.ResultCode"/> says why: <c>running</c> or <c>waiting-for-approval</c>
    /// for a chat that runs a turn or waits for a decision or an answer,
    /// <see cref="NhAssistantApplicationExecutionCodes.ChatAnswered"/> for a chat with a newer message, or the
    /// code a message of that person would get, such as <c>assistant-context-unavailable</c> when their
    /// principal cannot be rebuilt or <c>assistant-agent-forbidden</c> when they fail the assistant's or the
    /// agent's policy. <see cref="NhAssistantAuditEvent.TurnId"/> is empty.
    /// </summary>
    ChatFollowUpSkipped = 122,

    /// <summary>
    /// An administrator or the application switched whether an agent runs a tool without approval (FB82):
    /// <see cref="NhAssistantAuditEvent.ObjectId"/> is the agent, <see cref="NhAssistantAuditEvent.ToolId"/>
    /// the tool, <see cref="NhAssistantAuditEvent.ActorId"/> who switched,
    /// <see cref="NhAssistantAuditEvent.ResultCode"/> the new mode (<c>off</c>, <c>shadow</c> or <c>live</c>,
    /// <see cref="Entities.NhAssistantWithoutApprovalModes"/>) and
    /// <see cref="NhAssistantAuditEvent.WithoutApprovalVersion"/> the switch's new version. Never the reason.
    /// <see cref="NhAssistantAuditEvent.ConversationId"/> and <see cref="NhAssistantAuditEvent.TurnId"/> are empty.
    /// </summary>
    AdminAgentToolWithoutApprovalChanged = 124,

    /// <summary>
    /// A switch in shadow found that an agent's call would have run without approval (FB82); the call
    /// still became the proposal of the <see cref="ApprovalRequested"/> next to it, which people decide.
    /// <see cref="NhAssistantAuditEvent.ApprovalId"/> is that proposal, <see cref="NhAssistantAuditEvent.ToolId"/>
    /// the tool, <see cref="NhAssistantAuditEvent.WithoutApprovalVersion"/> the switch's version and
    /// <see cref="NhAssistantAuditEvent.ResultCode"/> <c>shadow</c>; <see cref="NhAssistantAuditEvent.RunId"/>,
    /// <see cref="NhAssistantAuditEvent.SubjectType"/> and <see cref="NhAssistantAuditEvent.SubjectId"/> name the run and
    /// the object, as on <see cref="ApprovalApproved"/> (AO-21).
    /// </summary>
    AgentProposalWouldRunWithoutApproval = 125,

    /// <summary>
    /// An agent's call ran without approval because a switch for the agent and the tool is live (FB82),
    /// next to the call's <see cref="ToolInvoked"/>. <see cref="NhAssistantAuditEvent.InvocationId"/> is the
    /// call, <see cref="NhAssistantAuditEvent.ToolId"/> the tool, <see cref="NhAssistantAuditEvent.WithoutApprovalVersion"/>
    /// the switch's version and <see cref="NhAssistantAuditEvent.ResultCode"/> how the call ended:
    /// <c>succeeded</c> or its failure code. <see cref="NhAssistantAuditEvent.RunId"/>,
    /// <see cref="NhAssistantAuditEvent.SubjectType"/> and <see cref="NhAssistantAuditEvent.SubjectId"/> name the run and
    /// the object the switch decided for, as on <see cref="ApprovalApproved"/> (AO-21).
    /// </summary>
    AgentToolRanWithoutApproval = 126,

    /// <summary>
    /// An alert was raised (FB87): recorded for the first time, updated in place or delivered again.
    /// <see cref="NhAssistantAuditEvent.AlertId"/> is the alert, <see cref="NhAssistantAuditEvent.AlertKind"/>
    /// its kind, <see cref="NhAssistantAuditEvent.AlertRevision"/> its revision,
    /// <see cref="NhAssistantAuditEvent.SubjectType"/> and <see cref="NhAssistantAuditEvent.SubjectId"/> its
    /// subject, <see cref="NhAssistantAuditEvent.AlertRecipientCount"/> the people it reaches now and
    /// <see cref="NhAssistantAuditEvent.ResultCode"/> <c>raised</c>, <c>updated</c> or <c>redelivered</c>
    /// (<see cref="NhAssistantAlertCodes"/>). <see cref="NhAssistantAuditEvent.AgentId"/> and
    /// <see cref="NhAssistantAuditEvent.RunId"/> name the agent and run whose rules raised it; both are
    /// empty for the application's code. <see cref="NhAssistantAuditEvent.Shadow"/> marks a shadow alert.
    /// Never its parameters, title or text.
    /// </summary>
    AgentAlertRaised = 127,

    /// <summary>
    /// An open alert closed: <see cref="NhAssistantAuditEvent.ResultCode"/> is <c>resolved</c> when a rule
    /// or the application resolved it and <c>expired</c> when its expiry passed
    /// (<see cref="NhAssistantAlertStatuses"/>), <c>not-raised</c> when a rule run on its subject did not
    /// raise it again and <c>revalidated</c> when its kind's check resolved it
    /// (<see cref="NhAssistantAlertCodes"/>), with the alert, kind, revision, subject and shadow mark of
    /// <see cref="AgentAlertRaised"/>.
    /// </summary>
    AgentAlertResolved = 128,

    /// <summary>
    /// A person dismissed an alert: <see cref="NhAssistantAuditEvent.ActorId"/> is the person, with the
    /// alert, kind, revision and subject of <see cref="AgentAlertRaised"/>. Raising it again does not reach
    /// them until its key changes.
    /// </summary>
    AgentAlertDismissed = 129,

    /// <summary>
    /// A recipient of an alert was left out because they no longer qualify, when the alert was raised,
    /// delivered or read: <see cref="NhAssistantAuditEvent.ActorId"/> is the person left out and
    /// <see cref="NhAssistantAuditEvent.ResultCode"/> why (<see cref="NhAssistantAlertDropReasons"/>), with
    /// the alert, kind and subject of <see cref="AgentAlertRaised"/>.
    /// </summary>
    AgentAlertRecipientDropped = 130,

    /// <summary>
    /// An administrator changed the settings of an alert kind (FB87 phase 2, <c>PUT admin/alert-kinds/{id}</c>):
    /// <see cref="NhAssistantAuditEvent.ActorId"/> is the administrator, <see cref="NhAssistantAuditEvent.AlertKind"/>
    /// and <see cref="NhAssistantAuditEvent.ObjectId"/> the kind, <see cref="NhAssistantAuditEvent.ResultCode"/>
    /// <c>created</c> for its first settings and <c>changed</c> otherwise, and
    /// <see cref="NhAssistantAuditEvent.ChangedFields"/> which settings changed (<c>enabled</c>,
    /// <c>delivery-mode</c>, <c>digest-times</c>, <c>workdays-only</c>, <c>immediately-from</c>,
    /// <c>quiet-hours</c>). Never the values nor the reason. <see cref="NhAssistantAuditEvent.ConversationId"/>
    /// and <see cref="NhAssistantAuditEvent.TurnId"/> are empty.
    /// </summary>
    AdminAlertKindChanged = 131,

    /// <summary>
    /// An administrator or the application switched whether an agent's language model raises alerts of a
    /// kind (FB87-9, <c>PUT admin/agents/{id}/alert-kinds/{kindId}/model</c>): <see cref="NhAssistantAuditEvent.ObjectId"/>
    /// is the agent, <see cref="NhAssistantAuditEvent.AlertKind"/> the kind, <see cref="NhAssistantAuditEvent.ActorId"/>
    /// who switched, <see cref="NhAssistantAuditEvent.ResultCode"/> the new mode (<c>off</c>, <c>shadow</c>
    /// or <c>live</c>, <see cref="Entities.NhAssistantAlertModelModes"/>) and
    /// <see cref="NhAssistantAuditEvent.AlertModelSwitchVersion"/> the switch's new version. Never the reason.
    /// <see cref="NhAssistantAuditEvent.ConversationId"/> and <see cref="NhAssistantAuditEvent.TurnId"/> are empty.
    /// </summary>
    AdminAlertModelSwitchChanged = 132,

    /// <summary>
    /// An administrator, or the agent builder for one, saved a version of a rule script (RB-2,
    /// <c>POST admin/agents/{id}/rule-script/versions</c>): <see cref="NhAssistantAuditEvent.ObjectId"/> and
    /// <see cref="NhAssistantAuditEvent.AgentId"/> are the agent, <see cref="NhAssistantAuditEvent.SkillId"/> the
    /// skill or <see langword="null"/> for the agent's own rules, <see cref="NhAssistantAuditEvent.ActorId"/> the
    /// person, <see cref="NhAssistantAuditEvent.ResultCode"/> the version's status (<c>live</c> or
    /// <c>candidate</c>), <see cref="NhAssistantAuditEvent.RuleScriptVersion"/> the version and
    /// <see cref="NhAssistantAuditEvent.RuleScriptHash"/> the SHA-256 of its script; with
    /// <see cref="NhAssistantAuditEvent.AskingAgentId"/> the agent that wrote it for the person. Never the
    /// script, the writes or the reason.
    /// </summary>
    AdminRuleScriptSaved = 133,

    /// <summary>
    /// A version of a rule script went live (RB-3), saved straight live or set live from a candidate, with
    /// the fields of <see cref="AdminRuleScriptSaved"/>; <see cref="NhAssistantAuditEvent.ResultCode"/> is
    /// <c>live</c>.
    /// </summary>
    AdminRuleScriptLive = 134,

    /// <summary>
    /// The candidate of a rule script started or stopped running in shadow, with the fields of
    /// <see cref="AdminRuleScriptSaved"/>; <see cref="NhAssistantAuditEvent.ResultCode"/> is <c>shadow</c> or
    /// <c>no-shadow</c>.
    /// </summary>
    AdminRuleScriptShadowChanged = 135,

    /// <summary>
    /// The candidate of a rule script was discarded, with the fields of <see cref="AdminRuleScriptSaved"/>;
    /// <see cref="NhAssistantAuditEvent.ResultCode"/> is <c>discarded</c>.
    /// </summary>
    AdminRuleScriptDiscarded = 136,

    /// <summary>
    /// A version of a rule script ran without effects on chosen subjects (RB-5), with the fields of
    /// <see cref="AdminRuleScriptSaved"/>; <see cref="NhAssistantAuditEvent.ResultCode"/> is <c>completed</c>
    /// when it completed on every subject and <c>stopped</c> otherwise. Never the subjects or what it did.
    /// </summary>
    AdminRuleScriptDryRun = 137,

    /// <summary>
    /// An administrator of the assistant withdrew a proposal that waited for a decision, as a last
    /// resort when nobody can decide it. <c>ActorId</c> is the administrator, <c>ApprovalId</c> the
    /// proposal and <c>ResultCode</c> <c>assistant-proposal-withdrawn-by-administrator</c>; the reason is
    /// stored with the proposal and never recorded here.
    /// </summary>
    AdminProposalWithdrawn = 138,

    /// <summary>
    /// The agent called a client tool in a person's chat and the turn waits for that person's browser to
    /// run it in the application's own interface. <see cref="NhAssistantAuditEvent.ToolId"/> is the tool,
    /// <see cref="NhAssistantAuditEvent.InvocationId"/> the call and <see cref="NhAssistantAuditEvent.ObjectId"/>
    /// the person whose browser runs it. Never the arguments.
    /// </summary>
    ClientToolRequested = 139,

    /// <summary>
    /// The browser reported the result of a client tool and the turn continued.
    /// <see cref="NhAssistantAuditEvent.ActorId"/> is the person, <see cref="NhAssistantAuditEvent.InvocationId"/>
    /// the call and <see cref="NhAssistantAuditEvent.ResultCode"/> the reported status: <c>completed</c>,
    /// <c>declined</c>, <c>unavailable</c> or <c>failed</c>. Never the outcome, the id or the data.
    /// </summary>
    ClientToolCompleted = 140,

    /// <summary>
    /// A client tool call expired without a result, found when the browser reported too late or a new
    /// message came. <see cref="NhAssistantAuditEvent.ResultCode"/> is <c>assistant-client-tool-expired</c>.
    /// </summary>
    ClientToolExpired = 141,

    /// <summary>
    /// An administrator-connected MCP server asked the person of a chat turn for input while its tool ran
    /// (MCP elicitation), and the tool call waits for the answer. <see cref="NhAssistantAuditEvent.ObjectId"/>
    /// is the server, <see cref="NhAssistantAuditEvent.ToolId"/> and <see cref="NhAssistantAuditEvent.InvocationId"/>
    /// the call, <see cref="NhAssistantAuditEvent.ActorId"/> the person who is asked and
    /// <see cref="NhAssistantAuditEvent.ResultCode"/> the mode, <c>form</c> or <c>url</c>. Never the server's
    /// message, the fields or the link.
    /// </summary>
    McpElicitationRequested = 160,

    /// <summary>
    /// A request for input of an MCP server closed, with the server, call and person of
    /// <see cref="McpElicitationRequested"/>; <see cref="NhAssistantAuditEvent.ResultCode"/> is
    /// <c>&lt;mode&gt;-&lt;outcome&gt;</c>, such as <c>form-accepted</c>, <c>url-cancelled</c> or
    /// <c>form-expired</c>, and <c>form-unanswerable</c> or <c>url-unsupported</c> for a request that was
    /// declined without asking anyone because no person can answer or the chat cannot show it. Never the
    /// answer.
    /// </summary>
    McpElicitationClosed = 161,

    /// <summary>
    /// A person rated an assistant message in a chat, or changed their rating. <c>ObjectId</c> is the
    /// message and <c>ResultCode</c> the rating, followed by <c>:</c> and the category when the person
    /// chose one, such as <c>up</c> or <c>down:incorrect</c>. Never the text.
    /// </summary>
    MessageFeedbackGiven = 170,

    /// <summary>
    /// A person withdrew their rating of an assistant message. <c>ObjectId</c> is the message.
    /// </summary>
    MessageFeedbackWithdrawn = 171,

    /// <summary>
    /// An administrator changed the application's default preferences. <c>ObjectId</c> is
    /// <see cref="NhAssistantApplicationPreferences.DefaultId"/>. Never the values.
    /// </summary>
    AdminDefaultPreferencesUpdated = 180,

    /// <summary>
    /// A live switch approved an agent's proposal of a tool the application executes in place of a person
    /// (AO-3), next to the proposal's <see cref="ApprovalRequested"/>; the proposal is handed to the
    /// application as after a person's approval. <see cref="NhAssistantAuditEvent.ApprovalId"/> is the
    /// proposal, <see cref="NhAssistantAuditEvent.ToolId"/> the tool,
    /// <see cref="NhAssistantAuditEvent.WithoutApprovalVersion"/> the switch's version and
    /// <see cref="NhAssistantAuditEvent.ResultCode"/> <c>approved</c>; <see cref="NhAssistantAuditEvent.RunId"/>,
    /// <see cref="NhAssistantAuditEvent.SubjectType"/> and <see cref="NhAssistantAuditEvent.SubjectId"/> name the run and
    /// the object, as on <see cref="ApprovalApproved"/> (AO-21).
    /// </summary>
    AgentProposalApprovedWithoutApproval = 190,

    /// <summary>
    /// A live switch would have let an agent's call run without approval, but the agent and the tool
    /// reached the daily maximum of runs without approval (AO-5), so the call became the proposal of the
    /// <see cref="ApprovalRequested"/> next to it. <see cref="NhAssistantAuditEvent.ApprovalId"/> is that
    /// proposal, <see cref="NhAssistantAuditEvent.ToolId"/> the tool,
    /// <see cref="NhAssistantAuditEvent.WithoutApprovalVersion"/> the switch's version and
    /// <see cref="NhAssistantAuditEvent.ResultCode"/> <c>assistant-without-approval-daily-maximum</c>, with the run and
    /// the object as on <see cref="ApprovalApproved"/> (AO-21).
    /// </summary>
    AgentToolWithoutApprovalHeld = 191,

    /// <summary>
    /// The platform returned a live switch for running a tool without approval to shadow by itself after
    /// repeated failed, stale or uncertain outcomes (AO-5). <see cref="NhAssistantAuditEvent.ActorId"/> is
    /// the platform (<c>assistant-system</c>), <see cref="NhAssistantAuditEvent.ObjectId"/> the agent,
    /// <see cref="NhAssistantAuditEvent.ToolId"/> the tool, <see cref="NhAssistantAuditEvent.WithoutApprovalVersion"/>
    /// the switch's new version and <see cref="NhAssistantAuditEvent.ResultCode"/> the reason
    /// (<c>repeated-failures</c>). <see cref="NhAssistantAuditEvent.RunId"/> is the run whose failed, stale or uncertain
    /// outcome tipped it, with <see cref="NhAssistantAuditEvent.SubjectType"/> and
    /// <see cref="NhAssistantAuditEvent.SubjectId"/> of its thread (AO-21).
    /// </summary>
    AgentToolWithoutApprovalFellBack = 192,

    /// <summary>
    /// An administrator created a named HTTP connection of the governed HTTP tools (AO-8).
    /// <c>ObjectId</c> is the connection and <c>ResultCode</c> its authentication mode. Never the
    /// address, the secret or its reference.
    /// </summary>
    AdminHttpConnectionCreated = 210,

    /// <summary>
    /// An administrator changed an HTTP connection, with the fields of <see cref="AdminHttpConnectionCreated"/>.
    /// </summary>
    AdminHttpConnectionUpdated = 211,

    /// <summary>
    /// An administrator removed an HTTP connection. <c>ObjectId</c> is the connection.
    /// </summary>
    AdminHttpConnectionDeleted = 212,

    /// <summary>
    /// An administrator tested an HTTP connection with a harmless request. <c>ObjectId</c> is the
    /// connection and <c>ResultCode</c> <c>ok</c> or the code of the failure. Never the response.
    /// </summary>
    AdminHttpConnectionTested = 213,

    /// <summary>
    /// An administrator fetched the secret of a webhook trigger defined as data (AO-10), which is given out
    /// once. <c>ObjectId</c> and <c>TriggerId</c> are the trigger. Never the secret.
    /// </summary>
    AdminAgentWebhookSecretFetched = 220,

    /// <summary>
    /// An administrator rotated the secret of a webhook trigger defined as data (AO-10); the previous
    /// secret stays valid for the period the code chose. <c>ObjectId</c> and <c>TriggerId</c> are the
    /// trigger. Never a secret.
    /// </summary>
    AdminAgentWebhookSecretRotated = 221,

    /// <summary>
    /// An administrator saved the next version of a subject set as data or removed it (AO-9).
    /// <see cref="NhAssistantAuditEvent.ObjectId"/> is the set's name, <see cref="NhAssistantAuditEvent.AgentVersion"/>
    /// its version and <see cref="NhAssistantAuditEvent.ResultCode"/> <c>created</c>, <c>changed</c> or
    /// <c>removed</c>. Never its filters or values.
    /// </summary>
    AdminSubjectSetDefinitionChanged = 230,

    /// <summary>
    /// A tick of a data schedule did not read the subject set as data it names, so it started nothing (AO-9).
    /// <see cref="NhAssistantAuditEvent.AgentId"/> is the schedule's agent, <see cref="NhAssistantAuditEvent.TriggerId"/>
    /// the schedule, <see cref="NhAssistantAuditEvent.ObjectId"/> the set and <see cref="NhAssistantAuditEvent.ResultCode"/>
    /// the refusal, such as <c>assistant-subject-set-unreadable</c> or the gateway's code.
    /// </summary>
    AgentSubjectSetRefused = 231,

    /// <summary>
    /// A deferred proposal of an agent thread expired because nobody decided it within its lifetime, and its
    /// approval policy did not escalate it (AO-20); the run maintenance closed it as <c>expired</c>.
    /// <see cref="NhAssistantAuditEvent.ActorId"/> is the platform (<c>assistant-system</c>),
    /// <see cref="NhAssistantAuditEvent.ApprovalId"/> the proposal, <see cref="NhAssistantAuditEvent.ToolId"/> the
    /// tool, <see cref="NhAssistantAuditEvent.ApprovalPolicyId"/> its policy and
    /// <see cref="NhAssistantAuditEvent.ResultCode"/> what the policy does on expiry: <c>withdraw</c>, or
    /// <c>fail-run</c> when its run fails too (<see cref="NhAssistantProposalExpiryActions"/>);
    /// <see cref="NhAssistantAuditEvent.RunId"/>, <see cref="NhAssistantAuditEvent.SubjectType"/> and
    /// <see cref="NhAssistantAuditEvent.SubjectId"/> name the run and the object, as on <see cref="ApprovalApproved"/>.
    /// A consultation's proposal records <see cref="ApprovalExpired"/> next to it, as before. Never the arguments.
    /// </summary>
    AgentProposalExpired = 260,

    /// <summary>
    /// The approval policy of a deferred proposal escalated it when its lifetime ended without a decision (AO-20):
    /// it waits on under the escalation policy, with that policy's lifetime, approvers and reminders.
    /// <see cref="NhAssistantAuditEvent.ApprovalPolicyId"/> is the policy the proposal waited under,
    /// <see cref="NhAssistantAuditEvent.ResultCode"/> the escalation policy, with the actor, proposal, tool, run
    /// and object of <see cref="AgentProposalExpired"/>.
    /// </summary>
    AgentProposalEscalated = 261,

    /// <summary>
    /// An escalated deferred proposal was closed at the end of its escalation, because nobody decided it under
    /// the escalation policy either (AO-20): the proposal is <c>expired</c> and withdrawn.
    /// <see cref="NhAssistantAuditEvent.ResultCode"/> is what the escalation policy does on expiry (<c>withdraw</c>
    /// or <c>fail-run</c>), with the actor, proposal, tool, policy, run and object of
    /// <see cref="AgentProposalExpired"/>.
    /// </summary>
    AgentProposalWithdrawnAfterEscalation = 262,

    /// <summary>
    /// The application withdrew a step of its own flow (<c>INhAssistantAgentTriggers.WithdrawStepAsync</c>, AO-22):
    /// <see cref="NhAssistantAuditEvent.ResultCode"/> is <c>withdrawn</c> when nothing of the step had run (its
    /// waiting input was dropped and a queued run of it ended as cancelled) and <c>cancelled</c> when its run had
    /// started and ends at its next safe point. <see cref="NhAssistantAuditEvent.ActorId"/> is the application,
    /// <see cref="NhAssistantAuditEvent.TriggerId"/> <c>application-step</c>, with the agent, thread, run, skill and
    /// object of the step. Never the step's key, message or payload. A withdrawal that finds nothing to withdraw
    /// records nothing.
    /// </summary>
    AgentStepWithdrawn = 263
}

/// <summary>
/// A content-free assistant audit event. It carries identifiers, versions, codes and timestamps,
/// and for a file its bounded, normalized name (<see cref="FileName"/>): never prompts, messages,
/// tool arguments, tool results or file content.
/// </summary>
public sealed record NhAssistantAuditEvent(
    NhAssistantAuditEventKind Kind,
    Guid ConversationId,
    Guid TurnId,
    string ActorId,
    string AgentId,
    int AgentVersion,
    DateTimeOffset OccurredAt)
{
    public string? ToolId { get; init; }

    public int? ToolVersion { get; init; }

    public Guid? InvocationId { get; init; }

    /// <summary>
    /// Safe outcome code, such as <c>succeeded</c> or a stable failure code.
    /// </summary>
    public string? ResultCode { get; init; }

    public Guid? ApprovalId { get; init; }

    public Guid? ProposalId { get; init; }

    public DateTimeOffset? StartedAt { get; init; }

    public DateTimeOffset? CompletedAt { get; init; }

    /// <summary>
    /// Identifier of the administered object (agent, MCP server, tool or context) for administration events.
    /// </summary>
    public string? ObjectId { get; init; }

    /// <summary>
    /// Identity of the application context used by the turn: <c>default@&lt;version&gt;</c> and its hash.
    /// </summary>
    public string? ApplicationContextVersion { get; init; }

    public string? ApplicationContextHash { get; init; }

    /// <summary>
    /// Identity of the agent instructions: <c>&lt;asset-id&gt;@&lt;version&gt;</c> and their hash.
    /// </summary>
    public string? InstructionsVersion { get; init; }

    public string? InstructionsHash { get; init; }

    /// <summary>
    /// Hash of the user preferences applied to the turn, never their text.
    /// </summary>
    public string? PreferencesHash { get; init; }

    /// <summary>
    /// Number of situational facts from turn context providers, never their text.
    /// </summary>
    public int? ContextFactCount { get; init; }

    /// <summary>
    /// Number of entities in the client's page context, never their ids or labels.
    /// </summary>
    public int? PageEntityCount { get; init; }

    /// <summary>
    /// Whether the client sent a page context with the user message.
    /// </summary>
    public bool? HadPageContext { get; init; }

    /// <summary>
    /// Hash of the application map the turn read, never its text.
    /// </summary>
    public string? ApplicationMapHash { get; init; }

    /// <summary>
    /// Context hash of the retrieved context the turn read, never its items.
    /// </summary>
    public string? RetrievedContextHash { get; init; }

    /// <summary>
    /// The agent run the event belongs to, for events of an agent thread.
    /// </summary>
    public Guid? RunId { get; init; }

    public string? TriggerId { get; init; }

    public string? SubjectType { get; init; }

    public string? SubjectId { get; init; }

    /// <summary>
    /// The person who caused the run or turn, when a person did.
    /// </summary>
    public string? InitiatorActorId { get; init; }

    /// <summary>
    /// Whether an agent grant or the initiator's own rights allowed the tool.
    /// </summary>
    public NhAiGrantSource GrantSource { get; init; }

    public string? ApprovalPolicyId { get; init; }

    /// <summary>
    /// The skill of the agent a trigger, run or state change concerns.
    /// </summary>
    public string? SkillId { get; init; }

    /// <summary>
    /// What started the run of an <see cref="NhAssistantAuditEventKind.AgentRunEnded"/> event, one of
    /// <see cref="NhAssistantTriggerKinds"/>; <see langword="null"/> for other events and for a run
    /// whose trigger is no longer registered.
    /// </summary>
    public string? TriggerKind { get; init; }

    /// <summary>
    /// The version of the skill defined as data that the run of an
    /// <see cref="NhAssistantAuditEventKind.AgentRunEnded"/> event worked in; <see langword="null"/>
    /// for a skill in code, a run without a skill and other events.
    /// </summary>
    public int? SkillVersion { get; init; }

    /// <summary>
    /// The version of the trigger defined as data that started the run of an
    /// <see cref="NhAssistantAuditEventKind.AgentRunEnded"/> event; <see langword="null"/> for a trigger
    /// in code, a reserved trigger such as a start by hand, and other events. The run of a candidate
    /// version is a shadow run (<see cref="Shadow"/>) in that version, as for a skill's candidate, while
    /// the live version's runs carry the live version.
    /// </summary>
    public int? TriggerVersion { get; init; }

    /// <summary>
    /// The version of the switch that lets an agent run a tool without approval (FB82), on the events
    /// <see cref="NhAssistantAuditEventKind.AdminAgentToolWithoutApprovalChanged"/>,
    /// <see cref="NhAssistantAuditEventKind.AgentProposalWouldRunWithoutApproval"/> and
    /// <see cref="NhAssistantAuditEventKind.AgentToolRanWithoutApproval"/>; <see langword="null"/> for
    /// other events.
    /// </summary>
    public int? WithoutApprovalVersion { get; init; }

    /// <summary>
    /// Whether the run of an <see cref="NhAssistantAuditEventKind.AgentRunEnded"/> event worked in the
    /// agent's shadow thread, where nothing it proposes executes; <see langword="null"/> for other
    /// events.
    /// </summary>
    public bool? Shadow { get; init; }

    /// <summary>
    /// The governed model calls the run of an <see cref="NhAssistantAuditEventKind.AgentRunEnded"/>
    /// event made across its turns and attempts, triage included: 0 for a run by rules alone and for
    /// a run that ended before its first call. <see langword="null"/> for other events.
    /// </summary>
    public int? ModelCallCount { get; init; }

    /// <summary>
    /// The status the run of an <see cref="NhAssistantAuditEventKind.AgentRunEnded"/> event ended
    /// with, one of <see cref="NhAssistantRunStatuses"/>, without its failure code;
    /// <see langword="null"/> for other events.
    /// </summary>
    public string? RunStatus { get; init; }

    /// <summary>
    /// The failure code the run of an <see cref="NhAssistantAuditEventKind.AgentRunEnded"/> event
    /// ended with, such as <c>assistant-approval-expired</c>; <see langword="null"/> when it ended
    /// without one and for other events.
    /// </summary>
    public string? RunFailureCode { get; init; }

    /// <summary>
    /// The consultation the event belongs to: the consultation itself, or a tool call or proposal of
    /// the consulted agent.
    /// </summary>
    public Guid? ConsultationId { get; init; }

    /// <summary>
    /// How deep the consultation is nested; 1 for an assistant that consults an agent directly.
    /// </summary>
    public int? ConsultationDepth { get; init; }

    /// <summary>
    /// The agent whose turn consulted or requested another agent, when an agent turn did, or that
    /// handed work off.
    /// </summary>
    public string? AskingAgentId { get; init; }

    /// <summary>
    /// How a consultation proposal is decided and whose rights execute it, one of
    /// <see cref="NhAssistantConsultationRoutes"/>, on the request, decision, expiry and execution
    /// events of a proposal a consultation left; <see langword="null"/> for other events.
    /// </summary>
    public string? ConsultationRoute { get; init; }

    /// <summary>
    /// Why a call of a consulted agent that changes something was not proposed, one of
    /// <see cref="NhAssistantConsultationRefusalReasons"/>, on its
    /// <see cref="NhAssistantAuditEventKind.ToolInvoked"/> event with
    /// <c>assistant-consult-proposal-refused</c>.
    /// </summary>
    public string? ConsultationRefusalReason { get; init; }

    /// <summary>
    /// Where the consultation of an <see cref="NhAssistantAuditEventKind.AgentConsulted"/> or
    /// <see cref="NhAssistantAuditEventKind.AdminAgentConsultationDefinitionChanged"/> event comes from,
    /// one of <see cref="NhAssistantConsultationSources"/>; <see langword="null"/> for other events.
    /// </summary>
    public string? ConsultationSource { get; init; }

    /// <summary>
    /// The version of the consultation defined as data the event concerns; <see langword="null"/>
    /// for a consultation in code and other events.
    /// </summary>
    public int? ConsultationVersion { get; init; }

    /// <summary>
    /// The name of the agent metadata entry (<c>AddAgentMetadata</c>) an
    /// <see cref="NhAssistantAuditEventKind.AdminAgentMetadataChanged"/> event concerns; never its value.
    /// <see langword="null"/> for other events.
    /// </summary>
    public string? MetadataEntry { get; init; }

    /// <summary>
    /// For an <see cref="NhAssistantAuditEventKind.AdminAgentCreated"/> event of a data shadow variant
    /// (<see cref="NhAssistantBuilder.UseShadowVariantsAsData"/>): the live agent it is a variant of,
    /// an agent id. <see langword="null"/> for other events.
    /// </summary>
    public string? LiveAgentId { get; init; }

    /// <summary>
    /// The run of the agent that handed work off.
    /// </summary>
    public Guid? SourceRunId { get; init; }

    /// <summary>
    /// Usage of a consultation: tool calls of the consulted agent, model tokens and the proposals it
    /// left in its thread.
    /// </summary>
    public int? ToolCallCount { get; init; }

    public long? InputTokens { get; init; }

    public long? OutputTokens { get; init; }

    public int? ProposalCount { get; init; }

    /// <summary>
    /// The number of delegated MCP tokens a <see cref="NhAssistantAuditEventKind.McpDelegatedTokenIssued"/>
    /// event covers: those issued, or refused, for one server and person in a turn.
    /// </summary>
    public int? TokenCount { get; init; }

    /// <summary>
    /// Whose credential a <see cref="NhAssistantAuditEventKind.ToolInvoked"/> call of an MCP tool
    /// carried: <c>organization</c> for the server's own credential, the person's actor id for a
    /// personal connection or a forwarded sign-in, or <c>none</c>. Null for other tools.
    /// </summary>
    public string? McpConnectionOwner { get; init; }

    /// <summary>
    /// Whether the message of an <see cref="NhAssistantAuditEventKind.ApplicationMessagePosted"/> event
    /// is trusted (<see cref="NhAssistantApplicationMessage.Trusted"/>): <see langword="true"/> when the
    /// model follows it as the application's instruction, <see langword="false"/> when the model reads
    /// it as information. Null for other events.
    /// </summary>
    public bool? ApplicationMessageTrusted { get; init; }

    /// <summary>
    /// Through which channel a person decided a proposal of an agent thread, on its
    /// <see cref="NhAssistantAuditEventKind.ApprovalApproved"/> or
    /// <see cref="NhAssistantAuditEventKind.ApprovalRejected"/> event: <c>web</c> for the decision
    /// endpoints, or the dash-case code the application passed to the proposal decision service
    /// (<c>INhAssistantProposalDecisionService.DecideAsync</c>), such as <c>messaging-reply</c>. Every
    /// event of a person's turn that <c>INhAssistantConversationTurns</c> ran, such as
    /// <see cref="NhAssistantAuditEventKind.ToolInvoked"/>, <see cref="NhAssistantAuditEventKind.ApprovalRequested"/>
    /// and the decision, names the channel the application passed it. Null for other events, also for the
    /// turns of the conversation endpoints.
    /// </summary>
    public string? Channel { get; init; }

    /// <summary>
    /// The channel's id of the author the application does not know whose message started the turn
    /// (<see cref="NhAssistantExternalAuthor.ExternalId"/>, EC-6), on every event of that turn, with
    /// <see cref="Channel"/>; the turn's actor is then the agent. <see langword="null"/> for other events.
    /// </summary>
    public string? ExternalAuthorId { get; init; }

    /// <summary>
    /// The application's idempotency key of a decision through the proposal decision service, such as
    /// the id of the delivered reply that decided it: at most 100 printable characters without white
    /// space. The audit is the only place that records it. Null for other events and for decisions
    /// without a key.
    /// </summary>
    public string? IdempotencyKey { get; init; }

    /// <summary>
    /// The bulk decision a <see cref="NhAssistantAuditEventKind.ApprovalApproved"/> or
    /// <see cref="NhAssistantAuditEventKind.ApprovalRejected"/> event belongs to: the set of a bulk decision
    /// of a filter (<c>POST approvals/bulk-decisions</c>), or one request that decided several proposals by
    /// id (<c>POST approvals/decisions</c>). Every decision of one bulk decision carries the same id, so
    /// the audit tells it from a decision of one proposal. Null for other events and for single decisions.
    /// </summary>
    public Guid? BatchId { get; init; }

    /// <summary>
    /// How the application said its execution of a proposal ended, on the
    /// <see cref="NhAssistantAuditEventKind.AgentProposalExecuted"/> event of its report
    /// (<see cref="INhAssistantProposalExecutionReports.ReportExecutionAsync"/>): <c>completed</c>,
    /// <c>needs-attention</c> or <c>failed</c> (<see cref="NhAssistantApplicationExecutionCodes"/>). Null for
    /// other events and for executions in the tool's function.
    /// </summary>
    public string? ExecutionOutcome { get; init; }

    /// <summary>
    /// The application's dash-case code of its report or of its executor's refusal, at most 64
    /// characters, or <c>report-overdue</c> when the report deadline passed; never the summary. Null for
    /// other events and for executions in the tool's function.
    /// </summary>
    public string? ExecutionCode { get; init; }

    /// <summary>
    /// The alert an alert event concerns (<see cref="NhAssistantAuditEventKind.AgentAlertRaised"/> to
    /// <see cref="NhAssistantAuditEventKind.AgentAlertRecipientDropped"/>); <see langword="null"/> for
    /// other events.
    /// </summary>
    public Guid? AlertId { get; init; }

    /// <summary>
    /// The kind of the alert of an alert event, a dash-case id registered with <c>AddAlertKind</c>;
    /// <see langword="null"/> for other events.
    /// </summary>
    public string? AlertKind { get; init; }

    /// <summary>
    /// The revision of the alert of an alert event: 1 when it was raised, one more for every update in
    /// place; <see langword="null"/> for other events.
    /// </summary>
    public int? AlertRevision { get; init; }

    /// <summary>
    /// The people an alert reaches after an <see cref="NhAssistantAuditEventKind.AgentAlertRaised"/>
    /// event, after every check; never who they are. <see langword="null"/> for other events.
    /// </summary>
    public int? AlertRecipientCount { get; init; }

    /// <summary>
    /// The settings an administrator changed in an <see cref="NhAssistantAuditEventKind.AdminAlertKindChanged"/>
    /// event: dash-case names of settings separated by commas, such as <c>enabled,digest-times</c>; never their
    /// values. <see langword="null"/> for other events.
    /// </summary>
    public string? ChangedFields { get; init; }

    /// <summary>
    /// <see langword="true"/> on an <see cref="NhAssistantAuditEventKind.AgentAlertRaised"/> event of an
    /// alert that the agent's language model raised through <c>assistant.alert.raise</c> (FB87-9), whose
    /// parameters are the model's; <see langword="null"/> otherwise.
    /// </summary>
    public bool? AlertRaisedByModel { get; init; }

    /// <summary>
    /// The new version of the switch in an <see cref="NhAssistantAuditEventKind.AdminAlertModelSwitchChanged"/>
    /// event; <see langword="null"/> for other events.
    /// </summary>
    public int? AlertModelSwitchVersion { get; init; }

    /// <summary>
    /// The version of the rule script of an <see cref="NhAssistantAuditEventKind.AdminRuleScriptSaved"/> to
    /// <see cref="NhAssistantAuditEventKind.AdminRuleScriptDryRun"/> event; <see langword="null"/> for other events.
    /// </summary>
    public int? RuleScriptVersion { get; init; }

    /// <summary>
    /// The SHA-256 of the script of that version, lowercase hexadecimal, as the origin of its calls names it;
    /// never the script.
    /// </summary>
    public string? RuleScriptHash { get; init; }

    /// <summary>
    /// The most characters of <see cref="FileName"/>.
    /// </summary>
    public const int MaxFileNameLength = 256;

    /// <summary>
    /// The application's id of the file a <see cref="NhAssistantAuditEventKind.FileRead"/> or
    /// <see cref="NhAssistantAuditEventKind.FileRefused"/> event concerns: an identifier.
    /// </summary>
    public string? FileId { get; init; }

    /// <summary>
    /// The name of the file a <see cref="NhAssistantAuditEventKind.FileRead"/> or
    /// <see cref="NhAssistantAuditEventKind.FileRefused"/> event concerns, as the application reports it
    /// in the file's reference: at most <see cref="MaxFileNameLength"/> characters, without control,
    /// format or separator characters, with white space as single spaces and in Unicode normalization
    /// form C. It is the only free text of the event, so an audit reader recognises a file without asking
    /// the application; never the content.
    /// </summary>
    public string? FileName { get; init; }

    /// <summary>
    /// The file's media type as a code, lowercase without parameters, such as <c>application/pdf</c>.
    /// </summary>
    public string? FileMediaType { get; init; }

    /// <summary>
    /// The SHA-256 of the content the model received, <c>sha256:&lt;hex&gt;</c>; never the content. For a
    /// file a reading tool turned into text, the SHA-256 of the file's content that the reader received.
    /// </summary>
    public string? FileHash { get; init; }

    /// <summary>
    /// The reading tool that turned the file into text, or that refused or failed it: the id of a
    /// reader of the application (<c>AddFileReader</c>), or <c>mcp.&lt;server&gt;</c> for an MCP server
    /// set up as reader, whose credential <see cref="McpConnectionOwner"/> names. Null when the model
    /// read the file itself.
    /// </summary>
    public string? FileReaderId { get; init; }

    /// <summary>
    /// For a <see cref="NhAssistantAuditEventKind.FileRead"/> of a file a reading tool turned into text:
    /// <see langword="true"/> when the text came from the conversation's cache of reader texts, so the
    /// reader of <see cref="FileReaderId"/> received nothing in this turn; <see langword="false"/> when
    /// the reader made it now. Null when the model read the file itself and for a refusal.
    /// </summary>
    public bool? FileTextCached { get; init; }

    /// <summary>
    /// The agent package an <see cref="NhAssistantAuditEventKind.AdminAgentPackageExported"/>,
    /// <see cref="NhAssistantAuditEventKind.AdminAgentPackageImported"/> or
    /// <see cref="NhAssistantAuditEventKind.AdminAgentPackageUnlinked"/> event concerns: a dash-case
    /// package id. Null for other events.
    /// </summary>
    public string? PackageId { get; init; }

    /// <summary>
    /// The version of the agent package of a package event. Null for other events.
    /// </summary>
    public int? PackageVersion { get; init; }

    /// <summary>
    /// The SHA-256 of the canonical JSON of the agent package of an export or import event, lowercase
    /// hex; never the package. Null for other events.
    /// </summary>
    public string? PackageHash { get; init; }

    /// <summary>
    /// The part key of an <see cref="NhAssistantAuditEventKind.AdminAgentPackageUnlinked"/> event, a
    /// code such as <c>skill:triage</c> (<see cref="NhAssistantPackagePartKinds"/>), or <c>*</c> for the
    /// whole agent. Null for other events.
    /// </summary>
    public string? PackagePart { get; init; }

    /// <summary>
    /// The number of agents in the agent package of an export or import event. Null for other events.
    /// </summary>
    public int? PackageAgentCount { get; init; }

    /// <summary>
    /// The actor id of the user who impersonated <see cref="ActorId"/> when the event's change was made in
    /// an impersonation session (the NewHeap impersonation origin), such as a withdrawn consent to
    /// background use (<see cref="NhAssistantAuditEventKind.McpBackgroundUseChanged"/>) or a removed
    /// personal connection (<see cref="NhAssistantAuditEventKind.McpConnectionDisconnected"/>); an
    /// impersonation session never grants these. Null when the person made the change in their own
    /// session, and for other events.
    /// </summary>
    public string? ImpersonationOriginActorId { get; init; }
}

/// <summary>
/// Consumer hook for application audit logs. Implementations receive content-free events
/// for governed tool calls and approval decisions made through the assistant.
/// </summary>
public interface INhAssistantBusinessAuditSink
{
    ValueTask RecordAsync(NhAssistantAuditEvent evt, CancellationToken ct);
}

/// <summary>
/// One person's feedback on a closed agent proposal, as <see cref="INhAssistantProposalFeedbackSink"/>
/// receives it. Unlike audit events it carries the person's text, because the sink exists to
/// analyse it; it never carries the tool input.
/// </summary>
/// <param name="AgentVersion">The agent row version of the run that proposed it, or <see langword="null"/> for a consultation.</param>
/// <param name="ApprovalStatus">The proposal's status when the feedback was given, such as <c>rejected</c>.</param>
/// <param name="Category">One of <see cref="NhAssistantProposalFeedbackCategories"/>.</param>
/// <param name="Group">One of <see cref="NhAssistantProposalFeedbackGroups"/>.</param>
/// <param name="Bulk">The feedback was given once for several proposals rejected together.</param>
public sealed record NhAssistantProposalFeedback(
    Guid Id,
    Guid ApprovalId,
    Guid ProposalId,
    Guid? RunId,
    string ScopeKey,
    string AgentId,
    int? AgentVersion,
    string ToolId,
    string ToolContractHash,
    NhAiSubjectRef Subject,
    string ApprovalStatus,
    string Category,
    string Group,
    string? Text,
    string AuthorActorId,
    bool Bulk,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

/// <summary>
/// Consumer hook that receives every proposal feedback after it was stored, for example to forward
/// it to the application's own analytics. Register it with
/// <c>NhAssistantBuilder.AddProposalFeedbackSink</c>. A failing sink is logged and never undoes the
/// feedback.
/// </summary>
public interface INhAssistantProposalFeedbackSink
{
    ValueTask RecordAsync(NhAssistantProposalFeedback feedback, CancellationToken cancellationToken);
}

/// <summary>
/// One person's rating of an assistant message in a chat, as <see cref="INhAssistantMessageFeedbackSink"/>
/// receives it. Unlike audit events it carries the person's text, because the sink exists to analyse
/// it; it never carries the message or the question it answered.
/// </summary>
/// <param name="TurnId">The turn that wrote the message, or <see langword="null"/> when it is unknown.</param>
/// <param name="TenantId">The tenant of the conversation, or <see langword="null"/> without tenancy.</param>
/// <param name="AgentVersion">The agent row version of the conversation when the rating was given.</param>
/// <param name="Rating">One of <see cref="NhAssistantMessageFeedbackRatings"/>.</param>
/// <param name="Category">One of <see cref="NhAssistantMessageFeedbackCategories"/>, or <see langword="null"/>.</param>
/// <param name="Withdrawn">The person took the rating back; the record no longer exists.</param>
public sealed record NhAssistantMessageFeedback(
    Guid Id,
    Guid MessageId,
    Guid ConversationId,
    Guid? TurnId,
    string? TenantId,
    string AgentId,
    int AgentVersion,
    string Rating,
    string? Category,
    string? Text,
    string AuthorActorId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    bool Withdrawn = false);

/// <summary>
/// Consumer hook that receives every message rating after it was stored or withdrawn, for example to
/// forward it to the application's own analytics. Register it with
/// <c>NhAssistantBuilder.AddMessageFeedbackSink</c>. A failing sink is logged and never undoes the
/// rating.
/// </summary>
public interface INhAssistantMessageFeedbackSink
{
    ValueTask RecordAsync(NhAssistantMessageFeedback feedback, CancellationToken cancellationToken);
}

/// <summary>
/// Optional hook that names a conversation after its first user message.
/// </summary>
public interface INhAssistantTitleGenerator
{
    /// <summary>
    /// Returns a title of at most 200 characters, or <see langword="null"/> to leave the title empty.
    /// </summary>
    ValueTask<string?> GenerateAsync(
        string agentId,
        string firstMessage,
        CancellationToken cancellationToken = default);
}

internal sealed class NhAssistantFirstLineTitleGenerator : INhAssistantTitleGenerator
{
    private const int MaxTitleLength = 80;

    public ValueTask<string?> GenerateAsync(
        string agentId,
        string firstMessage,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var firstLine = firstMessage
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault();
        if (string.IsNullOrWhiteSpace(firstLine))
        {
            return ValueTask.FromResult<string?>(null);
        }

        var title = firstLine.Length <= MaxTitleLength
            ? firstLine
            : firstLine[..(MaxTitleLength - 1)].TrimEnd() + "…";
        return ValueTask.FromResult<string?>(title);
    }
}
