using NewHeap.Platform.AI.AgentFramework;

namespace NewHeap.Platform.AI.Chat;

/// <summary>
/// Operational limits for assistant turns. Configure them through
/// <c>NhAssistantBuilder.WithLimits</c>.
/// </summary>
public sealed class NhAssistantLimits
{
    /// <summary>
    /// Maximum characters stored for tool arguments or results by default (64 KB): the default of
    /// <see cref="NhAssistantLimitOptions.MaxStoredJsonCharacters"/>, which <c>ConfigureLimits</c> may raise
    /// up to <see cref="NhAssistantLimitOptions.HardMaxStoredJsonCharacters"/>. It still bounds the working
    /// memory of an agent's thread.
    /// </summary>
    public const int MaxStoredJsonCharacters = NhAssistantLimitOptions.DefaultMaxStoredJsonCharacters;

    /// <summary>
    /// Maximum characters of an argument or result preview shown in the UI.
    /// </summary>
    public const int MaxPreviewCharacters = 2_000;

    /// <summary>
    /// Maximum characters of an agent's stored tool-selector list (its JSON array). This
    /// storage bound applies in addition to <see cref="MaxToolSelectorsPerAgent"/>.
    /// </summary>
    public const int MaxStoredToolSelectorCharacters = 8_000;

    /// <summary>
    /// Maximum characters of the text of one proposal feedback or message feedback.
    /// </summary>
    public const int MaxFeedbackCharacters = 1_000;

    /// <summary>
    /// Maximum characters of the explanation of a stale proposal in one culture.
    /// </summary>
    public const int MaxStaleExplanationCharacters = 500;

    /// <summary>
    /// Maximum characters of the stored explanations of a stale proposal in all its cultures.
    /// </summary>
    public const int MaxStaleExplanationsSerializedLength = 6_000;

    /// <summary>
    /// Maximum application objects one proposal is indexed by.
    /// </summary>
    public const int MaxProposalKeys = 32;

    /// <summary>
    /// Maximum open proposals one revalidation checks; it checks the oldest first.
    /// </summary>
    public const int MaxRevalidatedProposals = 200;

    /// <summary>
    /// Maximum application objects one revalidation by key names.
    /// </summary>
    public const int MaxRevalidationKeys = 256;

    /// <summary>
    /// Maximum characters of the JSON payload a trigger stores with one event for rule handlers by
    /// default: the default of <see cref="NhAssistantLimitOptions.MaxInputPayloadCharacters"/>, which
    /// <c>ConfigureLimits</c> may raise up to <see cref="NhAssistantLimitOptions.HardMaxInputPayloadCharacters"/>.
    /// </summary>
    public const int MaxInputPayloadCharacters = NhAssistantLimitOptions.DefaultMaxInputPayloadCharacters;

    /// <summary>
    /// The longest reason stored with a pause, stop or resume of an agent.
    /// </summary>
    public const int MaxStateReasonCharacters = 500;

    /// <summary>
    /// Maximum characters of the answer a run keeps as its result (K13) by default; a longer answer keeps
    /// its beginning and is marked truncated. Files the run saved stay artifacts. It is the default of
    /// <see cref="NhAssistantLimitOptions.MaxRunResultCharacters"/>, which <c>ConfigureLimits</c> may raise
    /// up to <see cref="NhAssistantLimitOptions.HardMaxRunResultCharacters"/>.
    /// </summary>
    public const int MaxRunResultCharacters = NhAssistantLimitOptions.DefaultMaxRunResultCharacters;

    /// <summary>
    /// The most proposals one bulk decision of a filter decides (<c>POST approvals/bulk-decisions</c>):
    /// its overview puts at most this many in its set, the first ones in the inbox's order, and says how
    /// many remain for a next round.
    /// </summary>
    public const int MaxBulkDecisionProposals = 200;

    /// <summary>
    /// How long the set of a bulk decision's overview may be decided, on the application's clock; a later
    /// decision is refused with <see cref="NhAssistantErrorCodes.BulkDecisionExpired"/>.
    /// </summary>
    public static TimeSpan BulkDecisionLifetime { get; } = TimeSpan.FromMinutes(15);

    /// <summary>
    /// The default of <see cref="MaxInstructionCharacters"/>.
    /// </summary>
    public const int DefaultMaxInstructionCharacters = 32_768;

    /// <summary>
    /// The most <see cref="MaxInstructionCharacters"/> can be set to: what one model call accepts.
    /// </summary>
    public const int HardMaxInstructionCharacters = NhAiAgentCreateRequest.MaxInstructionCharacters;

    /// <summary>
    /// Maximum governed tool calls in one turn. Further calls end the turn gracefully. A turn that
    /// continues after a question goes on with what it has left; a decision on an inline approval
    /// starts a new allowance.
    /// </summary>
    public int MaxToolCallsPerTurn { get; set; } = 8;

    /// <summary>
    /// The characters of the text one model call of a turn reads: the instructions, the application
    /// map, the turn data and the retrieved context together. From 4,096 to
    /// <see cref="HardMaxInstructionCharacters"/>; <see cref="DefaultMaxInstructionCharacters"/> by
    /// default. What does not fit is left out, retrieved passages first, and instructions over the
    /// limit fail the turn with <c>assistant-instructions-too-long</c>. A higher limit costs tokens in
    /// every model call, so raise it only with a model profile whose input budget takes it;
    /// <see cref="INhAssistantInstructionBudgets"/> shows how much of it an agent uses.
    /// </summary>
    public int MaxInstructionCharacters { get; set; } = DefaultMaxInstructionCharacters;

    /// <summary>
    /// Maximum characters of one user message.
    /// </summary>
    public int MaxMessageChars { get; set; } = 8_000;

    /// <summary>
    /// Deadline of one turn, including model calls and tool execution.
    /// </summary>
    public TimeSpan TurnTimeout { get; set; } = TimeSpan.FromSeconds(120);

    /// <summary>
    /// Durable daily tool-call budget per accountable human actor (UTC day).
    /// </summary>
    public int DailyToolCallBudgetPerActor { get; set; } = 200;

    /// <summary>
    /// Optional durable daily model-call budget per accountable human actor (UTC day).
    /// <see langword="null"/> leaves model calls bounded by the model profile only.
    /// </summary>
    public int? DailyModelCallBudgetPerActor { get; set; }

    /// <summary>
    /// Lifetime of a proposal that waits for a human decision.
    /// </summary>
    public TimeSpan ApprovalLifetime { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>
    /// How long a turn waits, on the application's clock, for the browser of the person whose turn it is
    /// to run a client tool (<see cref="NhAssistantBuilder.AddClientTool{TInput}"/>) and report its result,
    /// for example while the person fills in the form the tool opened. A later result is refused with
    /// <see cref="NhAssistantErrorCodes.ClientToolExpired"/> and releases the conversation. 15 minutes by
    /// default; from one minute to one day.
    /// </summary>
    public TimeSpan ClientToolLifetime { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Maximum number of tools offered to one agent in one turn.
    /// </summary>
    public int MaxToolsPerAgent { get; set; } = 64;

    /// <summary>
    /// Maximum tool selectors of one agent, for code-defined and administrator-managed
    /// agents alike. Prefer prefix selectors such as <c>projects.*</c> over long lists of
    /// exact tool ids; the selectors must also fit
    /// <see cref="MaxStoredToolSelectorCharacters"/>. Raising it does not offer more tools
    /// per turn; <see cref="MaxToolsPerAgent"/> bounds that.
    /// </summary>
    public int MaxToolSelectorsPerAgent { get; set; } = 128;

    /// <summary>
    /// Maximum persisted messages replayed to the model as conversation history.
    /// </summary>
    public int MaxHistoryMessages { get; set; } = 40;

    /// <summary>
    /// How many summaries of earlier runs a new agent run starts with.
    /// </summary>
    public int MaxRunSummaries { get; set; } = 3;

    /// <summary>
    /// The largest artifact a tool may save, in bytes.
    /// </summary>
    public int MaxArtifactBytes { get; set; } = 1024 * 1024;

    /// <summary>
    /// Lifetime of an in-progress durable idempotency lease before another caller may take it over.
    /// </summary>
    public TimeSpan IdempotencyLeaseDuration { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Maximum people the owner can share one conversation with, not counting the owner.
    /// </summary>
    public int MaxParticipantsPerConversation { get; set; } = 20;

    /// <summary>
    /// The longest lifetime any approval policy may give a proposal.
    /// </summary>
    public static TimeSpan MaxApprovalLifetime { get; } = TimeSpan.FromDays(30);

    /// <summary>
    /// How often the maintenance job expires, reminds and escalates proposals.
    /// </summary>
    public TimeSpan MaintenanceInterval { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>
    /// How deep consultations may nest: 1 lets an assistant consult an agent, while the consulted
    /// agent consults nobody. At most 3. An agent already in the chain is never consulted again.
    /// </summary>
    public int MaxConsultationDepth { get; set; } = 1;

    /// <summary>
    /// How many consultations one person may cause per UTC day, through any assistant.
    /// </summary>
    public int MaxConsultationsPerActorPerDay { get; set; } = 50;

    /// <summary>
    /// How many consultations one turn may start, from 1 to 100; <see langword="null"/>, the default,
    /// leaves them unlimited, bounded only by <see cref="MaxToolCallsPerTurn"/>, because each
    /// consultation is a tool call of the asking turn. An agent's own limit
    /// (<c>NhAssistantAgentRunBuilder.MaxConsultationsPerTurn</c>) replaces it for that agent's turns.
    /// Every consultation the turn starts counts, also one refused later; a further one is refused with
    /// <see cref="NhAssistantErrorCodes.ConsultTurnLimit"/> before it costs anything.
    /// </summary>
    public int? MaxConsultationsPerTurn { get; set; }

    /// <summary>
    /// How many proposals of consultations that execute with the consulted agent's own rights
    /// (<c>AtSubject(NhAssistantConsultationRights.Agent)</c>) one person may have waiting at one
    /// subject. A further one is refused with the reason <c>open-limit</c>, so the subject's approvers
    /// are not flooded. 1 to 100; 5 by default.
    /// </summary>
    public int MaxOpenConsultationProposalsPerAsker { get; set; } = 5;

    /// <summary>
    /// How many hand-offs a chain of agents may hold: 2 lets the agent that received work hand it on
    /// once more. At most 3. An agent already in the chain never receives work from it again.
    /// </summary>
    public int MaxHandOffDepth { get; set; } = 2;

    /// <summary>
    /// How many proposals one run may place at other objects than its own, such as a weekly run for
    /// the whole application that proposes to complete projects. Further ones are not placed and the
    /// model reads the reason <c>limit</c>; 0 places none. At most 200.
    /// </summary>
    public int MaxPlacedProposalsPerRun { get; set; } = 20;

    /// <summary>
    /// How many rejected proposals of its thread, with the feedback people gave, a new agent run
    /// starts with, so it does not propose them again unchanged. 0 leaves them out. At most 20.
    /// </summary>
    public int MaxRejectionsInContext { get; set; } = 5;

    /// <summary>
    /// How far back a new agent run sees rejected proposals of its thread.
    /// </summary>
    public TimeSpan RejectionContextWindow { get; set; } = TimeSpan.FromDays(30);

    /// <summary>
    /// The characters of titles and texts a subject briefing gives a model turn, at most 32,000.
    /// Sections beyond it are left out with a note. The briefing counts against the turn's history.
    /// </summary>
    public int MaxBriefingCharacters { get; set; } = 8_000;

    /// <summary>
    /// How long a subject briefing provider may take; a slower one leaves the turn without a briefing.
    /// </summary>
    public TimeSpan BriefingTimeout { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// The characters of the application map a turn reads, at most 16,000. Resources beyond it are
    /// left out with a note to use <c>search-resources</c>.
    /// </summary>
    public int MaxApplicationMapCharacters { get; set; } = 4_000;

    /// <summary>
    /// How long the application map sources may take together; slower ones leave the turn without
    /// the map.
    /// </summary>
    public TimeSpan ApplicationMapTimeout { get; set; } = TimeSpan.FromSeconds(2);

    /// <summary>
    /// The most characters of the formatted retrieved context block a turn reads, at most 24,000; an
    /// agent's own bound is cut to it. Passages beyond it are left out with a note.
    /// </summary>
    public int MaxRetrievedCharacters { get; set; } = 6_000;

    /// <summary>
    /// How long retrieval may take; a slower resolver leaves the turn without retrieved context.
    /// </summary>
    public TimeSpan RetrievalTimeout { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// How long a board remembers when a person last looked at it, from one day to ten years; by
    /// default 180 days. The run maintenance removes older visits, and visits of groups the host no
    /// longer registers; a board then shows everything that waits as new again.
    /// </summary>
    public TimeSpan BoardVisitRetention { get; set; } = TimeSpan.FromDays(180);

    /// <summary>
    /// The largest file a turn reads, in bytes: 20 MB by default, at most 100 MB. A larger file is
    /// refused with <see cref="NhAssistantErrorCodes.FileTooLarge"/>. An agent or skill can lower it.
    /// </summary>
    public int MaxFileBytes { get; set; } = 20 * 1024 * 1024;

    /// <summary>
    /// The most pages of a file whose page count the application reports: 100 by default, at most
    /// 10,000. A longer file is refused with <see cref="NhAssistantErrorCodes.FileTooManyPages"/>.
    /// </summary>
    public int MaxFilePages { get; set; } = 100;

    /// <summary>
    /// The most files one turn reads, from attachments and tool results together: 5 by default, at most
    /// 50. Files beyond it are refused with <see cref="NhAssistantErrorCodes.FileCountLimit"/>. Files a
    /// turn opens again from earlier turns are bounded by it separately.
    /// </summary>
    public int MaxFilesPerTurn { get; set; } = 5;

    /// <summary>
    /// The most estimated tokens of the files of one turn: 100,000 by default, from 1,000 to
    /// 2,000,000. A file counts 1,000 tokens per page, an image one page, and a file without a page
    /// count one page per started 100 KB. A file beyond it is refused with
    /// <see cref="NhAssistantErrorCodes.FileTokenLimit"/>. Files a turn opens again from earlier turns
    /// are bounded by it separately.
    /// </summary>
    public int MaxFileTokensPerTurn { get; set; } = 100_000;

    /// <summary>
    /// How long a conversation keeps the text a reading tool made of a file: 24 hours by default, at
    /// most 30 days; <see cref="TimeSpan.Zero"/> keeps none. Within it a later turn that opens the same
    /// content again (the same SHA-256) and would choose the same reader gives the model the kept text
    /// instead of sending the file to the reader once more; the file is still opened through the file
    /// source with that turn's actor, so access and classification are checked again. The text is
    /// protected with the host's data protection and removed with its conversation; without data
    /// protection nothing is kept.
    /// </summary>
    public TimeSpan ReaderTextRetention { get; set; } = TimeSpan.FromHours(24);

    /// <summary>
    /// The most alerts one run raises, from 1 to 1,000: 50 by default. Its rules' further alerts are
    /// refused with <see cref="NhAssistantAlertCodes.LimitReached"/>; the run itself goes on.
    /// </summary>
    public int MaxAlertsPerRun { get; set; } = 50;

    /// <summary>
    /// The most new alerts one subject gets per day on the application's clock (a UTC day), from 1 to
    /// 1,000: 20 by default. A raise that updates an open alert in place is no new alert; a further new
    /// one is refused with <see cref="NhAssistantAlertCodes.LimitReached"/>. Shadow alerts count apart.
    /// </summary>
    public int MaxAlertsPerSubjectPerDay { get; set; } = 20;

    /// <summary>
    /// How long a resolved or expired alert and its deliveries are kept before the run maintenance
    /// purges them, from one day to 365 days: 30 days by default. Open alerts are never purged.
    /// </summary>
    public TimeSpan AlertRetention { get; set; } = TimeSpan.FromDays(30);

    /// <summary>
    /// The most alerts the delivery sends one person per day on the application's clock (a UTC day),
    /// from 1 to 1,000: 50 by default. Each alert in a digest counts, and an alert delivered again
    /// counts once. A further delivery that day is withheld with the reason <c>limit-reached</c>
    /// (<see cref="NhAssistantAlertDeliveryStatuses.Withheld"/>): the alert stays in the person's alert
    /// list, and raising it again on a later day delivers it then.
    /// </summary>
    public int MaxAlertsPerPersonPerDay { get; set; } = 50;

    /// <summary>
    /// The most alerts one digest lists, from 1 to 50: 10 by default, most urgent first; the digest ends
    /// with "and N more" for the rest, which its title counts as well.
    /// </summary>
    public int MaxAlertDigestLines { get; set; } = 10;

    /// <summary>
    /// How long a delivery of an alert waits for a fresh context of its person's rights in a host whose
    /// principals come from the application's access source (<c>UsePrincipalsFromAccessSource</c>),
    /// counted from the moment the delivery fell due on the application's clock, from one minute to 30
    /// days: 24 hours by default. While the application holds no fresh context the platform cannot tell
    /// whether the person may read the alert's subject, so the delivery stays pending and a later
    /// maintenance pass checks the person again, about every five minutes. Once the person is back it
    /// goes out; after this wait it is dropped with <see cref="NhAssistantAlertDropReasons.NoFreshContext"/>,
    /// and an alert that expires earlier takes it back as expired. A person whose fresh rights give no
    /// read role is dropped at once.
    /// </summary>
    public TimeSpan AlertFreshContextWait { get; set; } = TimeSpan.FromHours(24);

    /// <summary>
    /// How often the run maintenance looks for the open proposals of agent runs and consultations whose
    /// object no longer exists, such as a record removed without the application's own deletion, and
    /// closes them as not applicable with <see cref="NhAssistantErrorCodes.ProposalSubjectGone"/>. Once an
    /// hour by default, at most once a day; <see cref="TimeSpan.Zero"/> looks at every pass. A look reads
    /// at most <see cref="MaxGoneSubjectChecksPerPass"/> proposals per pass and continues at the next
    /// pass until it read them all. A decision of such a proposal closes it at once.
    /// </summary>
    public TimeSpan GoneSubjectCheckInterval { get; set; } = TimeSpan.FromHours(1);

    /// <summary>
    /// The most open proposals one maintenance pass reads in its look for objects that no longer exist
    /// (<see cref="GoneSubjectCheckInterval"/>); it describes each of their subjects once.
    /// </summary>
    public const int MaxGoneSubjectChecksPerPass = 1_000;

    internal void Validate()
    {
        if (MaintenanceInterval < TimeSpan.FromSeconds(1) || MaintenanceInterval > TimeSpan.FromHours(1))
        {
            throw new ArgumentOutOfRangeException(nameof(MaintenanceInterval), "The maintenance interval is between one second and one hour.");
        }

        if (GoneSubjectCheckInterval < TimeSpan.Zero || GoneSubjectCheckInterval > TimeSpan.FromDays(1))
        {
            throw new ArgumentOutOfRangeException(nameof(GoneSubjectCheckInterval), "The check for objects that no longer exist runs between every pass and once a day.");
        }

        if (MaxToolCallsPerTurn < 1
            || MaxInstructionCharacters is < 4_096 or > HardMaxInstructionCharacters
            || MaxMessageChars < 1
            || MaxMessageChars > 64_000
            || TurnTimeout <= TimeSpan.Zero
            || DailyToolCallBudgetPerActor < 1
            || DailyModelCallBudgetPerActor is < 1
            || ApprovalLifetime <= TimeSpan.Zero
            || ClientToolLifetime < TimeSpan.FromMinutes(1)
            || ClientToolLifetime > TimeSpan.FromDays(1)
            || MaxToolsPerAgent < 1
            || MaxToolSelectorsPerAgent < 1
            || MaxHistoryMessages < 1
            || MaxRunSummaries is < 0 or > 20
            || MaxArtifactBytes is < 1 or > 16 * 1024 * 1024
            || IdempotencyLeaseDuration <= TimeSpan.Zero
            || MaxParticipantsPerConversation is < 1 or > 100
            || MaxConsultationDepth is < 1 or > 3
            || MaxConsultationsPerActorPerDay < 1
            || MaxConsultationsPerTurn is < 1 or > 100
            || MaxOpenConsultationProposalsPerAsker is < 1 or > 100
            || MaxHandOffDepth is < 1 or > 3
            || MaxPlacedProposalsPerRun is < 0 or > 200
            || MaxRejectionsInContext is < 0 or > 20
            || RejectionContextWindow < TimeSpan.FromDays(1)
            || RejectionContextWindow > TimeSpan.FromDays(365)
            || MaxBriefingCharacters is < 1 or > 32_000
            || BriefingTimeout <= TimeSpan.Zero
            || BriefingTimeout > TimeSpan.FromMinutes(1)
            || MaxApplicationMapCharacters is < 500 or > 16_000
            || ApplicationMapTimeout <= TimeSpan.Zero
            || ApplicationMapTimeout > TimeSpan.FromSeconds(30)
            || MaxRetrievedCharacters is < 500 or > 24_000
            || RetrievalTimeout <= TimeSpan.Zero
            || RetrievalTimeout > TimeSpan.FromSeconds(30)
            || BoardVisitRetention < TimeSpan.FromDays(1)
            || BoardVisitRetention > TimeSpan.FromDays(3_650)
            || MaxFileBytes is < 1 or > 100 * 1024 * 1024
            || MaxFilePages is < 1 or > 10_000
            || MaxFilesPerTurn is < 1 or > 50
            || MaxFileTokensPerTurn is < 1_000 or > 2_000_000
            || ReaderTextRetention < TimeSpan.Zero
            || ReaderTextRetention > TimeSpan.FromDays(30)
            || MaxAlertsPerRun is < 1 or > 1_000
            || MaxAlertsPerSubjectPerDay is < 1 or > 1_000
            || AlertRetention < TimeSpan.FromDays(1)
            || AlertRetention > TimeSpan.FromDays(365)
            || MaxAlertsPerPersonPerDay is < 1 or > 1_000
            || MaxAlertDigestLines is < 1 or > 50
            || AlertFreshContextWait < TimeSpan.FromMinutes(1)
            || AlertFreshContextWait > TimeSpan.FromDays(30))
        {
            throw new InvalidOperationException("Assistant limits must be positive and bounded.");
        }
    }

    internal NhAssistantLimits Clone()
    {
        return (NhAssistantLimits)MemberwiseClone();
    }
}

/// <summary>
/// Storage options for the library-owned assistant schema.
/// </summary>
public sealed class NhAssistantDbContextOptions
{
    public const string DefaultSchema = "nhai";

    /// <summary>
    /// Database schema that owns the assistant tables. Defaults to <c>nhai</c>.
    /// </summary>
    public string Schema { get; set; } = DefaultSchema;

    /// <summary>
    /// Applies pending library migrations while the host starts. Off by default: applying
    /// migrations is an explicit deployment decision.
    /// </summary>
    public bool RunMigrations { get; set; }
}
