namespace NewHeap.Platform.AI.Chat;

/// <summary>
/// The parts of an agent in an agent package (PK8 of the agent packages plan) and their keys: an
/// agent's definition (<c>agent</c>), its run settings (<c>runSettings</c>), and one key per data
/// skill (<c>skill:{id}</c>), data trigger (<c>trigger:{id}</c>), consultation defined as data
/// (<c>consultation:{subjectType}</c>), hand-off defined as data (<c>handOff:{subjectType}</c>),
/// entry of agent metadata (<c>metadata:{name}</c>), the live rule script of the agent's own rules
/// (<c>ruleScript</c>) or of a skill (<c>ruleScript:{skillId}</c>), and a subject set as data that its data
/// triggers name (<c>subjectSet:{name}</c>, AO-9). A package locks parts by these keys, the preview reports an
/// outcome per key and an administrator unlinks one key at a time.
/// </summary>
public static class NhAssistantPackagePartKinds
{
    /// <summary>The agent's definition, or for an agent in code its overrides.</summary>
    public const string Agent = "agent";

    /// <summary>The run settings of an agent created in the administration, without the technical account.</summary>
    public const string RunSettings = "runSettings";

    /// <summary>A data skill, by skill id.</summary>
    public const string Skill = "skill";

    /// <summary>A data trigger, by trigger id.</summary>
    public const string Trigger = "trigger";

    /// <summary>A consultation defined as data, by subject type.</summary>
    public const string Consultation = "consultation";

    /// <summary>A hand-off defined as data that the agent accepts, by subject type.</summary>
    public const string HandOff = "handOff";

    /// <summary>The agent's value of an entry of agent metadata, by entry name.</summary>
    public const string Metadata = "metadata";

    /// <summary>
    /// The live version of a rule script: of the agent's own rules without a key, of a skill by skill id.
    /// </summary>
    public const string RuleScript = "ruleScript";

    /// <summary>
    /// A subject set as data that the agent's data triggers name, by set name (AO-9). Sets belong to the
    /// application, not to one agent: every agent of a package whose triggers name a set carries it, and the
    /// import writes it once.
    /// </summary>
    public const string SubjectSet = "subjectSet";

    /// <summary>
    /// The part key of every agent part a package names: the whole agent when an administrator
    /// unlinks it, never a key of a package's locks.
    /// </summary>
    public const string WholeAgent = "*";

    /// <summary>The kinds whose part key names an id, type or name after a colon.</summary>
    public static IReadOnlyList<string> KeyedKinds { get; } = [Skill, Trigger, Consultation, HandOff, Metadata, RuleScript, SubjectSet];

    /// <summary>
    /// The part key of a kind and its id, type or name: <c>agent</c> and <c>runSettings</c> without
    /// one, the rule script of the agent's own rules as <c>ruleScript</c>, the other kinds as
    /// <c>{kind}:{key}</c>.
    /// </summary>
    public static string PartOf(string kind, string? key = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(kind);
        return kind is Agent or RunSettings || (kind == RuleScript && string.IsNullOrEmpty(key))
            ? kind
            : kind + ":" + key;
    }

    /// <summary>
    /// Reads a part key into its kind and its id, type or name; <see langword="false"/> for a key of
    /// no known kind or a keyed kind without a valid dash-case key, or for a subject set without a valid
    /// set name (dash-case segments joined by dots).
    /// </summary>
    public static bool TryParse(string? part, out string kind, out string key)
    {
        kind = string.Empty;
        key = string.Empty;
        if (string.IsNullOrWhiteSpace(part))
        {
            return false;
        }
        if (part is Agent or RunSettings or RuleScript)
        {
            kind = part;
            return true;
        }

        var colon = part.IndexOf(':', StringComparison.Ordinal);
        if (colon <= 0 || colon == part.Length - 1)
        {
            return false;
        }

        var partKind = part[..colon];
        var partKey = part[(colon + 1)..];
        var validKey = partKind == SubjectSet ? NhAssistantBlockNames.IsValid(partKey) : NhAssistantNames.IsSegment(partKey);
        if (!KeyedKinds.Contains(partKind, StringComparer.Ordinal) || !validKey)
        {
            return false;
        }

        kind = partKind;
        key = partKey;
        return true;
    }
}

/// <summary>
/// The fields an agent package may lock per part kind (PK8): a lock names <see cref="All"/> for the
/// whole part or some of these fields. Every save path refuses a change of a locked field with the
/// field error <c>{field}: locked</c> (<see cref="NhAssistantFieldErrors.Locked"/>), named as in this
/// list; removing a part with locks, or deleting or resetting an agent linked to a package, fails with
/// <c>409 assistant-package-locked</c> until an administrator unlinks it. Operations stay free: run
/// state, pauses, the kill switch, shadow mode, the technical account and groups.
/// </summary>
public static class NhAssistantPackageLockFields
{
    /// <summary>The whole part: every field of its kind.</summary>
    public const string All = "*";

    /// <summary>
    /// The fields of an agent's definition. An agent in code carries only the first six, the ones an
    /// administrator may override on it.
    /// </summary>
    public static IReadOnlyList<string> Agent { get; } =
    [
        "displayName",
        "description",
        "instructions",
        "toolSelectors",
        "requiredPolicy",
        "autonomy",
        "offeredInChat",
        "worksOn",
        "profile",
        "dataClassification",
        "compositions",
        "scripts"
    ];

    /// <summary>
    /// The fields of the run settings of an agent created in the administration. The technical
    /// account is not one: it never travels and stays free. <c>alertKinds</c> is the list of alert
    /// kinds the agent may raise (FB93), <c>memorySchema</c> the schema of its working memory with its
    /// version (AO-7).
    /// </summary>
    public static IReadOnlyList<string> RunSettings { get; } =
    [
        "accountability",
        "delegateFromInitiator",
        "allowGatewayReads",
        "elevatedReads",
        "approvalPolicy",
        "retryCount",
        "dailyBudget",
        "maxConcurrentRuns",
        "maxRunsPerSubjectPerDay",
        "maxTokensPerRun",
        "triageProfile",
        "ruleHandler",
        "files",
        "alertKinds",
        "memorySchema"
    ];

    /// <summary>
    /// The fields of a data skill. <c>resultSchema</c> is the schema of the typed result its runs end with
    /// (AO-11).
    /// </summary>
    public static IReadOnlyList<string> Skill { get; } =
    [
        "description",
        "instructions",
        "tools",
        "profile",
        "ruleHandler",
        "maxTokensPerRun",
        "dailyBudget",
        "approvalPolicy",
        "dataClassification",
        "files",
        "resultSchema"
    ];

    /// <summary>The fields of a data trigger.</summary>
    public static IReadOnlyList<string> Trigger { get; } =
    [
        "skill",
        "source",
        "event",
        "filters",
        "cron",
        "timeZone",
        "subjectSet",
        "message",
        "conflict",
        "debounceSeconds",
        "subjectType",
        "subjectField"
    ];

    /// <summary>The fields of a consultation defined as data.</summary>
    public static IReadOnlyList<string> Consultation { get; } =
    [
        "description",
        "instructions",
        "minimumRole",
        "askerPolicy",
        "routes",
        "proposalRole",
        "proposalPolicy",
        "toolSelectors",
        "limits",
        "allowRequests",
        "requestsOnly",
        "exposeToMcp",
        "dataClassification"
    ];

    /// <summary>The fields of a rule script's live version: its script and the writes it may call.</summary>
    public static IReadOnlyList<string> RuleScript { get; } =
    [
        "script",
        "writes"
    ];

    /// <summary>The fields of a hand-off defined as data.</summary>
    public static IReadOnlyList<string> HandOff { get; } =
    [
        "sources",
        "description",
        "notifySource",
        "maxPerSubjectPerDay"
    ];

    /// <summary>The field of an entry of agent metadata.</summary>
    public static IReadOnlyList<string> Metadata { get; } = ["value"];

    /// <summary>
    /// The fields of a subject set as data (AO-9): every field of its definition, which every change of the
    /// set in the administration, by the agent builder or by another import keeps while it is locked.
    /// </summary>
    public static IReadOnlyList<string> SubjectSet { get; } =
    [
        "description",
        "source",
        "filters",
        "orderBy",
        "maxSubjectsPerTick"
    ];

    /// <summary>
    /// The lockable fields of a part kind of <see cref="NhAssistantPackagePartKinds"/>; empty for an
    /// unknown kind.
    /// </summary>
    public static IReadOnlyList<string> Of(string kind)
    {
        return kind switch
        {
            NhAssistantPackagePartKinds.Agent => Agent,
            NhAssistantPackagePartKinds.RunSettings => RunSettings,
            NhAssistantPackagePartKinds.Skill => Skill,
            NhAssistantPackagePartKinds.Trigger => Trigger,
            NhAssistantPackagePartKinds.Consultation => Consultation,
            NhAssistantPackagePartKinds.HandOff => HandOff,
            NhAssistantPackagePartKinds.Metadata => Metadata,
            NhAssistantPackagePartKinds.RuleScript => RuleScript,
            NhAssistantPackagePartKinds.SubjectSet => SubjectSet,
            _ => []
        };
    }
}
