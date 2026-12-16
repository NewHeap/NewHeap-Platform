namespace NewHeap.Platform.AI.Chat.Entities;

/// <summary>
/// One version of a data-defined skill of an agent. The live version is in effect; a candidate runs
/// in shadow next to it until it is promoted or discarded; superseded versions are the history.
/// </summary>
public sealed class AssistantAgentSkillDefinition
{
    public Guid Id { get; set; }

    public string AgentId { get; set; } = string.Empty;

    public string SkillId { get; set; } = string.Empty;

    public int Version { get; set; }

    /// <summary>
    /// One of <see cref="NhAssistantSkillDefinitionStatuses"/>.
    /// </summary>
    public string Status { get; set; } = NhAssistantSkillDefinitionStatuses.Live;

    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// The instructions appended to the agent's own, as the application stored them;
    /// <see langword="null"/> when the version takes them from an asset of the application
    /// (<see cref="InstructionsAssetId"/>).
    /// </summary>
    public string? Instructions { get; set; }

    /// <summary>
    /// The SHA-256 of <see cref="Instructions"/>, lowercase hex, or of the asset's content when the
    /// version takes its instructions from an asset.
    /// </summary>
    public string? InstructionsHash { get; set; }

    /// <summary>
    /// The id of the application's text asset the version takes its instructions from, with
    /// <see cref="InstructionsAssetVersion"/> and <see cref="InstructionsHash"/>; <see langword="null"/>
    /// for inline instructions or none.
    /// </summary>
    public string? InstructionsAssetId { get; set; }

    /// <summary>
    /// The version of the asset <see cref="InstructionsAssetId"/> names.
    /// </summary>
    public int? InstructionsAssetVersion { get; set; }

    public string ToolSelectorsJson { get; set; } = "[]";

    public string? ProfileName { get; set; }

    /// <summary>
    /// The classification of the data the skill's runs send to the model, one of
    /// <see cref="NhAssistantDataClassificationNames"/>; <see langword="null"/> uses the agent's.
    /// </summary>
    public string? DataClassification { get; set; }

    /// <summary>
    /// Whether a run in the skill reads files, when its agent accepts them too. A new skill accepts
    /// none until an administrator switches it on.
    /// </summary>
    public bool AcceptsFiles { get; set; }

    /// <summary>
    /// The largest file in bytes a run in the skill reads, at most the application's
    /// <see cref="NhAssistantLimits.MaxFileBytes"/>; <see langword="null"/> keeps the agent's.
    /// </summary>
    public int? MaxFileBytes { get; set; }

    /// <summary>
    /// The most pages of one file; <see langword="null"/> keeps the agent's.
    /// </summary>
    public int? MaxFilePages { get; set; }

    /// <summary>
    /// The most files of one turn; <see langword="null"/> keeps the agent's.
    /// </summary>
    public int? MaxFilesPerTurn { get; set; }

    /// <summary>
    /// The most estimated file tokens of one turn; <see langword="null"/> keeps the agent's.
    /// </summary>
    public int? MaxFileTokensPerTurn { get; set; }

    /// <summary>
    /// The name of a rule handler registered with <c>AddRuleHandler</c>.
    /// </summary>
    public string? RuleHandlerName { get; set; }

    public long? MaxTokensPerRun { get; set; }

    public int? DailyToolCalls { get; set; }

    public long? DailyTokens { get; set; }

    public string? ApprovalPolicyId { get; set; }

    /// <summary>
    /// The JSON Schema of the typed result a run in the skill ends with (AO-11), at most
    /// <see cref="NhAssistantAgentConfigurationLimits.MaxResultSchemaLength"/> characters, within the subset
    /// the platform enforces; <see langword="null"/> for a skill whose runs end with text only, as for
    /// versions stored before it existed.
    /// </summary>
    public string? ResultSchemaJson { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = string.Empty;

    public string? Reason { get; set; }
}

/// <summary>
/// One version of a data-defined trigger: a named trigger event or a schedule that starts an agent, in
/// one of its skills or routed by the agent itself. Versions are append-only, as those of a data skill:
/// the live version is in effect; a candidate fires in shadow next to it until it is promoted or
/// discarded; superseded and discarded versions are the history. One row per trigger id and version.
/// </summary>
public sealed class AssistantAgentTriggerDefinition
{
    public string Id { get; set; } = string.Empty;

    public string AgentId { get; set; } = string.Empty;

    /// <summary>
    /// One of <see cref="NhAssistantSkillDefinitionStatuses"/>: the statuses of trigger versions are
    /// those of skill versions. A trigger stored before trigger versions existed is live.
    /// </summary>
    public string Status { get; set; } = NhAssistantSkillDefinitionStatuses.Live;

    public string? SkillId { get; set; }

    /// <summary>
    /// <c>event</c>, <c>schedule</c> or <c>webhook</c>.
    /// </summary>
    public string Source { get; set; } = NhAssistantDataTriggerSources.Event;

    /// <summary>
    /// The trigger event registered with <c>AddTriggerEvent</c>, for an event trigger.
    /// </summary>
    public string? EventName { get; set; }

    /// <summary>
    /// The names of the trigger event's filters the trigger applies, as a JSON array in the order
    /// the administration chose them; <see langword="null"/> applies none. Only an event trigger
    /// has filters.
    /// </summary>
    public string? FiltersJson { get; set; }

    public string? Cron { get; set; }

    /// <summary>
    /// The IANA or Windows id of the schedule's time zone.
    /// </summary>
    public string? TimeZone { get; set; }

    /// <summary>
    /// The subject set registered with <c>AddSubjectSet</c>, for a schedule.
    /// </summary>
    public string? SubjectSetName { get; set; }

    /// <summary>
    /// The message every run of a schedule or a webhook receives.
    /// </summary>
    public string? Message { get; set; }

    /// <summary>
    /// For a webhook (AO-10): the object type the field <see cref="SubjectField"/> of the payload names
    /// the subject of; <see langword="null"/> starts the agent on the whole application.
    /// </summary>
    public string? SubjectType { get; set; }

    /// <summary>
    /// For a webhook with a <see cref="SubjectType"/>: the path of the payload's field that holds the
    /// subject's id, property names joined by dots, such as <c>project.id</c>.
    /// </summary>
    public string? SubjectField { get; set; }

    public string Conflict { get; set; } = string.Empty;

    public int DebounceSeconds { get; set; }

    /// <summary>
    /// The trigger's runs work in the agent's shadow thread. A new trigger starts in shadow. The live
    /// version carries the trigger's mode; a new version takes it over, and a candidate works in shadow
    /// whatever it says.
    /// </summary>
    public bool Shadow { get; set; } = true;

    public int Version { get; set; } = 1;

    /// <summary>
    /// When the version was stored; <see cref="UpdatedAt"/> follows its status and mode.
    /// </summary>
    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = string.Empty;

    public DateTimeOffset UpdatedAt { get; set; }

    public string UpdatedBy { get; set; } = string.Empty;

    public string? Reason { get; set; }

    public Guid ConcurrencyStamp { get; set; }
}

/// <summary>
/// The run settings of an agent created in the administration: who answers for its runs, how its
/// proposals are approved, its budgets, ceiling and retries, gateway reads, triage and rules. Grants
/// are never data: such an agent acts with the rights of the account it answers to.
/// </summary>
public sealed class AssistantAgentRunConfiguration
{
    public string AgentId { get; set; } = string.Empty;

    /// <summary>
    /// Incremented on every change.
    /// </summary>
    public int Version { get; set; } = 1;

    /// <summary>
    /// One of <see cref="NhAssistantAccountabilities"/>.
    /// </summary>
    public string Accountability { get; set; } = NhAssistantAccountabilities.Agent;

    public string? ServiceAccountActorId { get; set; }

    public bool DelegateFromInitiator { get; set; }

    public bool AllowGatewayReads { get; set; }

    /// <summary>
    /// One of <see cref="NhAssistantElevatedReadNames"/>.
    /// </summary>
    public string ElevatedReads { get; set; } = NhAssistantElevatedReadNames.Restricted;

    public string? ApprovalPolicyId { get; set; }

    public int RetryCount { get; set; } = 3;

    public int? DailyToolCalls { get; set; }

    public long? DailyTokens { get; set; }

    public int MaxConcurrentRuns { get; set; } = 4;

    public int MaxRunsPerSubjectPerDay { get; set; } = 10;

    public long? MaxTokensPerRun { get; set; }

    public string? TriageProfileName { get; set; }

    /// <summary>
    /// The name of a rule handler registered with <c>AddRuleHandler</c>.
    /// </summary>
    public string? RuleHandlerName { get; set; }

    /// <summary>
    /// Whether people's messages and the agent's tools may give it files. An agent accepts none until
    /// an administrator switches it on.
    /// </summary>
    public bool AcceptsFiles { get; set; }

    /// <summary>
    /// The largest file in bytes the agent reads, at most the application's
    /// <see cref="NhAssistantLimits.MaxFileBytes"/>; <see langword="null"/> keeps the application's.
    /// </summary>
    public int? MaxFileBytes { get; set; }

    /// <summary>
    /// The most pages of one file; <see langword="null"/> keeps the application's.
    /// </summary>
    public int? MaxFilePages { get; set; }

    /// <summary>
    /// The most files of one turn; <see langword="null"/> keeps the application's.
    /// </summary>
    public int? MaxFilesPerTurn { get; set; }

    /// <summary>
    /// The most estimated file tokens of one turn; <see langword="null"/> keeps the application's.
    /// </summary>
    public int? MaxFileTokensPerTurn { get; set; }

    /// <summary>
    /// The kinds of alert the agent's rules may raise and resolve, out of those the code registers with
    /// <c>AddAlertKind</c> (FB93): a JSON array of distinct kind ids ordered by id, at most
    /// <see cref="NhAssistantAgentConfigurationLimits.MaxAlertKinds"/>; <see langword="null"/> for none,
    /// as for settings stored before the list existed.
    /// </summary>
    public string? AlertKindsJson { get; set; }

    /// <summary>
    /// Whether the agent keeps a short visible plan of its work with <c>update_plan</c>, as an agent in
    /// code does with <c>KeepPlan()</c>. Off until an administrator switches it on.
    /// </summary>
    public bool KeepsPlan { get; set; }

    /// <summary>
    /// The JSON Schema of the agent's working memory per thread (AO-7), at most
    /// <see cref="NhAssistantAgentConfigurationLimits.MaxMemorySchemaLength"/> characters, within the
    /// subset the platform enforces; <see langword="null"/> for an agent without a working memory, as for
    /// settings stored before it existed.
    /// </summary>
    public string? MemorySchemaJson { get; set; }

    /// <summary>
    /// The version of <see cref="MemorySchemaJson"/>, from 1, as <c>Memory&lt;TMemory&gt;(schemaVersion)</c>
    /// names it in code; <see langword="null"/> without a schema.
    /// </summary>
    public int? MemorySchemaVersion { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = string.Empty;

    public DateTimeOffset UpdatedAt { get; set; }

    public string UpdatedBy { get; set; } = string.Empty;

    public string? Reason { get; set; }

    public Guid ConcurrencyStamp { get; set; }
}

/// <summary>
/// A consultation an administrator defined as data: other assistants may consult the agent about
/// subjects of one type, with this description and instructions, by whom and by which routes, within
/// the ceiling in code. One row per agent and subject type; every change is its next version.
/// </summary>
public sealed class AssistantAgentConsultationDefinition
{
    public string AgentId { get; set; } = string.Empty;

    public string SubjectType { get; set; } = string.Empty;

    /// <summary>
    /// Incremented on every change.
    /// </summary>
    public int Version { get; set; } = 1;

    /// <summary>
    /// What the asking model reads about the agent, so it consults it at the right moment.
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Extra instructions the agent follows when it is consulted, next to its own.
    /// </summary>
    public string? Instructions { get; set; }

    /// <summary>
    /// The SHA-256 of <see cref="Instructions"/>, lowercase hex.
    /// </summary>
    public string? InstructionsHash { get; set; }

    /// <summary>
    /// The role the asking person needs on the subject, one of <see cref="NhAssistantSubjectRoleNames"/>.
    /// </summary>
    public string MinimumRole { get; set; } = NhAssistantSubjectRoleNames.Reader;

    /// <summary>
    /// The authorization policy the asking person must pass, one the application lists with
    /// <c>AddAgentPolicy</c>; <see langword="null"/> uses the agent's required policy, else the
    /// assistant's access policy.
    /// </summary>
    public string? AskerPolicy { get; set; }

    /// <summary>
    /// The routes of the agent's proposals, a JSON array of <see cref="NhAssistantConsultationRoutes"/>;
    /// an empty array keeps the consultation read-only.
    /// </summary>
    public string RoutesJson { get; set; } = "[]";

    /// <summary>
    /// The role the asking person needs before the agent may propose, one of
    /// <see cref="NhAssistantSubjectRoleNames"/>.
    /// </summary>
    public string ProposalRole { get; set; } = NhAssistantSubjectRoleNames.Participant;

    /// <summary>
    /// The approval policy of the consultation's proposals, registered with <c>AddApprovalPolicy</c>;
    /// <see langword="null"/> uses the agent's.
    /// </summary>
    public string? ProposalPolicyId { get; set; }

    /// <summary>
    /// The tools the consulted agent is offered, a JSON array of tool selectors within the agent's own;
    /// <see langword="null"/> offers every tool of the agent.
    /// </summary>
    public string? ToolSelectorsJson { get; set; }

    public int MaxToolCalls { get; set; } = 4;

    public int TimeoutSeconds { get; set; } = 60;

    public int MaxAnswerChars { get; set; } = 4_000;

    public int MaxHistoryMessages { get; set; } = 20;

    /// <summary>
    /// Also generates the request tool, when the ceiling allows requests.
    /// </summary>
    public bool AllowRequests { get; set; }

    /// <summary>
    /// Generates only the request tool, never the consult tool; needs <see cref="AllowRequests"/>.
    /// </summary>
    public bool RequestsOnly { get; set; }

    /// <summary>
    /// MCP clients may see the consultation's tools, when the ceiling allows MCP.
    /// </summary>
    public bool ExposeToMcp { get; set; }

    /// <summary>
    /// The classification of the answers, one of <see cref="NhAssistantDataClassificationNames"/>;
    /// <see langword="null"/> uses the agent's.
    /// </summary>
    public string? DataClassification { get; set; }

    /// <summary>
    /// The consultation is switched off: it is not offered, and asking agents get none of its tools,
    /// until an administrator switches it on. A consultation stored before it could be switched off is
    /// on.
    /// </summary>
    public bool Off { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = string.Empty;

    public DateTimeOffset UpdatedAt { get; set; }

    public string UpdatedBy { get; set; } = string.Empty;

    public string? Reason { get; set; }

    public Guid ConcurrencyStamp { get; set; }
}

/// <summary>
/// One version of an administrator's switch that lets one agent run one tool without a person's
/// approval (FB82), which the tool allows in code (<see cref="NhAiToolAttribute.AllowWithoutApproval"/>).
/// Versions are append-only: the highest version of an agent and a tool is the switch in effect, and
/// the earlier ones say who switched what when. A switch applies only to the tool contract it was made
/// for (<see cref="ContractHash"/>); a tool whose contract changed reads as off until it is switched
/// again, first in shadow.
/// </summary>
public sealed class AssistantAgentToolSwitch
{
    public const int MaxReasonLength = 500;

    public Guid Id { get; set; }

    public string AgentId { get; set; } = string.Empty;

    public string ToolId { get; set; } = string.Empty;

    /// <summary>The version, from 1, per agent and tool.</summary>
    public int Version { get; set; }

    /// <summary>One of <see cref="NhAssistantWithoutApprovalModes"/>.</summary>
    public string Mode { get; set; } = NhAssistantWithoutApprovalModes.Off;

    /// <summary>The contract hash of the tool when the switch was made.</summary>
    public string ContractHash { get; set; } = string.Empty;

    public string ChangedBy { get; set; } = string.Empty;

    public DateTimeOffset ChangedAt { get; set; }

    /// <summary>Why, kept with the switch and left out of the business audit.</summary>
    public string? Reason { get; set; }

    /// <summary>
    /// The most runs without approval of the agent and the tool per day that the administrator set with
    /// the switch (AO-5), lower than the application's maximum; <see langword="null"/> for the
    /// application's maximum alone.
    /// </summary>
    public int? MaxRunsPerDay { get; set; }

    /// <summary>
    /// The hash of the agent's live rule scripts when the version was set, for an agent whose rule scripts
    /// may run without approval (AO-2); a live switch reads as shadow once another script is live
    /// (<c>scriptChanged</c>). <see langword="null"/> for every other agent.
    /// </summary>
    public string? RuleScriptsHash { get; set; }

    /// <summary>
    /// Why the platform set the version itself, such as
    /// <see cref="NhAssistantWithoutApprovalReasons.RepeatedFailures"/> when a live switch returned to
    /// shadow (AO-5); <see langword="null"/> for a version a person or the application set.
    /// </summary>
    public string? ReasonCode { get; set; }
}

/// <summary>
/// One run without approval of an agent and a tool (AO-5): a call that a live switch let run, or a
/// proposal of a tool the application executes that a live switch approved. The rows bound the runs per
/// day (<see cref="Number"/> is unique per agent, tool and day), count the failures for the fallback and
/// say what ran without a person. They cascade with the agent's row.
/// </summary>
public sealed class AssistantWithoutApprovalRun
{
    public const int MaxCodeLength = 128;

    public Guid Id { get; set; }

    public string AgentId { get; set; } = string.Empty;

    public string ToolId { get; set; } = string.Empty;

    /// <summary>The day on the application's clock (UTC date) the run counts for.</summary>
    public DateOnly Day { get; set; }

    /// <summary>The run's number on its day for the agent and the tool, from 1.</summary>
    public int Number { get; set; }

    /// <summary>The version of the switch that let it run.</summary>
    public int SwitchVersion { get; set; }

    /// <summary>One of <see cref="NhAssistantWithoutApprovalSources"/>.</summary>
    public string Source { get; set; } = NhAssistantWithoutApprovalSources.Model;

    /// <summary>The hash of the live rule script version whose write it was, for <c>rule-script</c>.</summary>
    public string? RuleScriptHash { get; set; }

    /// <summary>The number of that rule script version.</summary>
    public int? RuleScriptVersion { get; set; }

    /// <summary>Whether the application executes the tool, so the switch approved a proposal (AO-3).</summary>
    public bool ExecutedByApplication { get; set; }

    /// <summary>The agent's thread the call belongs to.</summary>
    public Guid ConversationId { get; set; }

    /// <summary>The call's tool invocation.</summary>
    public Guid InvocationId { get; set; }

    /// <summary>The proposal the switch approved, for a tool the application executes.</summary>
    public Guid? ApprovalId { get; set; }

    /// <summary>The agent run of the call, if any.</summary>
    public Guid? RunId { get; set; }

    /// <summary>When the switch let it run, on the application's clock.</summary>
    public DateTimeOffset RanAt { get; set; }

    /// <summary>One of <see cref="NhAssistantWithoutApprovalOutcomes"/>.</summary>
    public string Outcome { get; set; } = NhAssistantWithoutApprovalOutcomes.Pending;

    /// <summary>The failure code of the call, or the application's code of its report.</summary>
    public string? OutcomeCode { get; set; }

    /// <summary>When the outcome was known, on the application's clock.</summary>
    public DateTimeOffset? ClosedAt { get; set; }
}

/// <summary>
/// The modes of a switch that lets an agent run a tool without approval, as the administration API
/// names them.
/// </summary>
public static class NhAssistantWithoutApprovalModes
{
    /// <summary>Every call that needs approval becomes a proposal.</summary>
    public const string Off = "off";

    /// <summary>
    /// Every call still becomes a proposal, and the platform records that it would have run without
    /// approval.
    /// </summary>
    public const string Shadow = "shadow";

    /// <summary>The agent's calls run without a proposal and are audited as run without approval.</summary>
    public const string Live = "live";

    public static bool IsKnown(string? mode)
    {
        return mode is Off or Shadow or Live;
    }

    public static NhAiWithoutApprovalMode ToMode(string mode)
    {
        return mode switch
        {
            Shadow => NhAiWithoutApprovalMode.Shadow,
            Live => NhAiWithoutApprovalMode.Live,
            _ => NhAiWithoutApprovalMode.Off
        };
    }
}

/// <summary>
/// One row whose value changes with every change of the data-defined run configuration, so every
/// host knows when to reload.
/// </summary>
public sealed class AssistantRunConfigurationStamp
{
    public int Id { get; set; }

    public Guid Value { get; set; }

    public DateTimeOffset ChangedAt { get; set; }
}

/// <summary>
/// The statuses of a data-defined skill version.
/// </summary>
public static class NhAssistantSkillDefinitionStatuses
{
    /// <summary>The version in effect.</summary>
    public const string Live = "live";

    /// <summary>A version that runs in shadow next to the live one until it is promoted or discarded.</summary>
    public const string Candidate = "candidate";

    /// <summary>An earlier version, kept as history.</summary>
    public const string Superseded = "superseded";

    /// <summary>A candidate that was discarded or replaced, kept as history.</summary>
    public const string Discarded = "discarded";
}

/// <summary>
/// The sources of a data-defined trigger.
/// </summary>
public static class NhAssistantDataTriggerSources
{
    public const string Event = "event";

    public const string Schedule = "schedule";

    /// <summary>
    /// A signed call of an external system (AO-10), when code allows it with
    /// <c>UseWebhookTriggersAsData</c>.
    /// </summary>
    public const string Webhook = "webhook";
}

/// <summary>
/// The shared secret of a webhook trigger defined as data (AO-10), one row per trigger id. The platform
/// generates it, stores it protected with ASP.NET Data Protection and gives it out once: an
/// administrator fetches it after the trigger was created or imported, or reads it from a rotation. A
/// rotation keeps the previous secret valid until <see cref="PreviousValidUntil"/>. The secret is not
/// part of a trigger version: a new version keeps it, and removing the trigger removes it.
/// </summary>
public sealed class AssistantAgentWebhookSecret
{
    public const int MaxProtectedLength = 1_000;

    public string TriggerId { get; set; } = string.Empty;

    /// <summary>The secret in effect, protected; never the plain text.</summary>
    public string ProtectedSecret { get; set; } = string.Empty;

    /// <summary>
    /// The secret before the last rotation, protected; <see langword="null"/> without a rotation or
    /// once it may no longer verify calls.
    /// </summary>
    public string? PreviousProtectedSecret { get; set; }

    /// <summary>
    /// Until when, on the application's clock, the previous secret still verifies calls.
    /// </summary>
    public DateTimeOffset? PreviousValidUntil { get; set; }

    /// <summary>
    /// When the secret in effect was made: at the trigger's creation or import, or at its last rotation.
    /// </summary>
    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = string.Empty;

    /// <summary>
    /// When an administrator fetched the secret in effect; <see langword="null"/> while it waits to be
    /// fetched. A secret is given out once.
    /// </summary>
    public DateTimeOffset? FetchedAt { get; set; }

    public string? FetchedBy { get; set; }

    /// <summary>When the secret was last rotated; <see langword="null"/> before a rotation.</summary>
    public DateTimeOffset? RotatedAt { get; set; }

    public Guid ConcurrencyStamp { get; set; }
}

/// <summary>
/// A verified delivery of a webhook trigger defined as data, kept for as long as a repeated delivery
/// could still pass the timestamp check: a delivery id is accepted once per trigger, and the calls of
/// the last minute count against the trigger's limit.
/// </summary>
public sealed class AssistantWebhookDelivery
{
    public string TriggerId { get; set; } = string.Empty;

    public string DeliveryId { get; set; } = string.Empty;

    public DateTimeOffset ReceivedAt { get; set; }
}

/// <summary>
/// One version of a subject set an administrator composed over a gateway resource that code declares as a
/// source (AO-9): the source, filters and order the gateway offers for it, and the most subjects per tick.
/// Versions are append-only: the live version is in effect, earlier versions and the versions of a removed
/// set are the history. One row per set name and version.
/// </summary>
public sealed class AssistantSubjectSetDefinition
{
    /// <summary>
    /// The set's name, which a data schedule names as it names a set registered with <c>AddSubjectSet</c>.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    public int Version { get; set; }

    /// <summary>
    /// <see cref="NhAssistantSkillDefinitionStatuses.Live"/> or <see cref="NhAssistantSkillDefinitionStatuses.Superseded"/>.
    /// </summary>
    public string Status { get; set; } = NhAssistantSkillDefinitionStatuses.Live;

    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// The source code declared with <c>AddGatewaySubjectSource</c>: the name of its gateway resource.
    /// </summary>
    public string SourceName { get; set; } = string.Empty;

    /// <summary>
    /// The filters as a JSON array of <c>{ key, operator, value }</c>; <see langword="null"/> for none.
    /// </summary>
    public string? FiltersJson { get; set; }

    /// <summary>
    /// The order as a JSON array of <c>{ key, direction }</c>; <see langword="null"/> for the resource's own.
    /// </summary>
    public string? OrderByJson { get; set; }

    /// <summary>
    /// The most subjects a tick starts, at most the source's maximum.
    /// </summary>
    public int MaxSubjectsPerTick { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = string.Empty;

    /// <summary>
    /// When the status last changed and by whom: when a later version superseded it or the set was removed.
    /// </summary>
    public DateTimeOffset UpdatedAt { get; set; }

    public string UpdatedBy { get; set; } = string.Empty;

    public string? Reason { get; set; }
}
