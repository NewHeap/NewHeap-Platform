using System.Text.Json;
using System.Text.Json.Serialization;

namespace NewHeap.Platform.AI.Chat.AspNet.AgentRuns;

/// <summary>
/// A versioned agent package (S7-2): several agents with what belongs to each of them as data, read
/// strictly (<see cref="NhAssistantAgentPackageFormat"/>). It never holds history, candidates, runs,
/// feedback, run state, shadow overrides, MCP server definitions, the technical account or secrets.
/// References travel as names and an import checks them with the save validators.
/// </summary>
/// <param name="Format">Always <see cref="NhAssistantAgentPackageFormat.Name"/>.</param>
/// <param name="FormatVersion">The format's version, <see cref="NhAssistantAgentPackageFormat.Version"/>;
/// a newer one is refused with <c>assistant-package-format-unsupported</c>.</param>
/// <param name="Package">The package's identity: its id and version.</param>
/// <param name="Agents">The agents, 1 to <see cref="NhAssistantAgentPackageFormat.MaxAgents"/>, each id once.</param>
public sealed record NhAssistantAgentPackage(
    string Format,
    int FormatVersion,
    NhAssistantAgentPackageInfo Package,
    IReadOnlyList<NhAssistantPackageAgent> Agents);

/// <summary>
/// The identity of an agent package.
/// </summary>
/// <param name="Id">A dash-case id, at most 128 characters; by default the first agent's id.</param>
/// <param name="Version">1 or higher; an upgrade of a linked package has a higher version.</param>
/// <param name="Description">What the package is for, at most 500 characters.</param>
public sealed record NhAssistantAgentPackageInfo(string Id, int Version, string? Description = null);

/// <summary>
/// One agent in a package (PK1, PK2): an agent created in the administration travels whole, an agent
/// in code as an overlay of what data may change on it, and the import requires the same agent in code.
/// </summary>
/// <param name="Id">The agent's id, kept on import (PK5).</param>
/// <param name="Source"><c>admin</c> for an agent created in the administration, <c>code</c> for an
/// overlay of an agent in code (<see cref="NhAssistantAgentSources"/>).</param>
/// <param name="Definition">The definition of an agent created in the administration (required for
/// <c>admin</c>), or the overrides of an agent in code (part <c>agent</c>).</param>
/// <param name="RunSettings">The run settings of an agent created in the administration, without the
/// technical account (part <c>runSettings</c>); never for an agent in code.</param>
/// <param name="Skills">The live versions of its data skills.</param>
/// <param name="Triggers">The live versions of its data triggers; their ids stay.</param>
/// <param name="Consultations">Its consultations defined as data.</param>
/// <param name="HandOffs">The hand-offs defined as data that it accepts.</param>
/// <param name="Metadata">Its values of entries of agent metadata, by entry name; for an agent in code
/// only overrides of <c>Editable()</c> entries; never values of entries the exporting host registers with
/// <c>HostOwn()</c> (AO-28).</param>
/// <param name="Groups">The groups of agents it is in, by id.</param>
/// <param name="Locks">The locked fields per part key (<see cref="NhAssistantPackagePartKinds"/>), each
/// <c>*</c> or fields of <see cref="NhAssistantPackageLockFields"/>.</param>
/// <param name="Hashes">The SHA-256 of each part's canonical JSON, lowercase hex, by part key, as the
/// exporter computed them (<see cref="NhAssistantAgentPackageFormat.HashOf{T}"/>). Optional for a package a
/// tool writes; a hash that is given must match its part.</param>
public sealed record NhAssistantPackageAgent(
    string Id,
    string Source,
    NhAssistantPackageAgentDefinition? Definition = null,
    NhAssistantPackageRunSettings? RunSettings = null,
    IReadOnlyList<NhAssistantPackageSkill>? Skills = null,
    IReadOnlyList<NhAssistantPackageTrigger>? Triggers = null,
    IReadOnlyList<NhAssistantPackageConsultation>? Consultations = null,
    IReadOnlyList<NhAssistantPackageHandOff>? HandOffs = null,
    IReadOnlyDictionary<string, JsonElement>? Metadata = null,
    IReadOnlyList<string>? Groups = null,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? Locks = null,
    IReadOnlyDictionary<string, string>? Hashes = null)
{
    /// <summary>
    /// The live versions of its rule scripts (RB-2): of its own rules and of its skills, each at most
    /// once, part <c>ruleScript</c> or <c>ruleScript:{skillId}</c>. The import adds each as the next version
    /// within the importing host's <c>UseRuleScriptsAsData</c>, live, or as the candidate in the importing
    /// administrator's name when the host imports rule scripts as candidates (<c>ImportAsCandidate</c>, AO-18)
    /// or requires four eyes; the live version then keeps running. Left out when the agent has none, so older
    /// hosts still read the package.
    /// </summary>
    public IReadOnlyList<NhAssistantPackageRuleScript>? RuleScripts { get; init; }

    /// <summary>
    /// The subject sets as data that its data triggers name (AO-9), part <c>subjectSet:{name}</c>: each with
    /// its source's name, filters, order and maximum per tick, never the objects it lists. A set belongs to the
    /// application, so every agent whose triggers name it carries it. The import creates a set the host does not
    /// have, keeps one it has with the same definition, changes one an earlier version of the package brought,
    /// and refuses a set whose source this host does not declare (<c>assistant-subject-source-not-found</c>) or
    /// that the host has with another definition it did not get from the package
    /// (<c>assistant-subject-set-conflict</c>). Left out when its triggers name none, so older hosts still read
    /// the package.
    /// </summary>
    public IReadOnlyList<NhAssistantPackageSubjectSet>? SubjectSets { get; init; }
}

/// <summary>
/// The definition of an agent, mapped to <see cref="NhAssistantAgentRequest"/> on import. For an agent
/// in code only <see cref="DisplayName"/>, <see cref="Description"/>, <see cref="Instructions"/>,
/// <see cref="ToolSelectors"/>, <see cref="RequiredPolicy"/> and <see cref="Autonomy"/> apply, as the
/// overrides an administrator may make; <see langword="null"/> keeps the code's value.
/// </summary>
/// <param name="Autonomy"><c>suggest</c>, <c>assist</c> or another value of <c>NhAiAutonomyLevel</c> in
/// lowercase.</param>
/// <param name="StartsOff">For a new agent: it starts off.</param>
/// <param name="StartsInShadow">For a new agent: it starts in shadow.</param>
/// <param name="ShadowOf">The live agent a data shadow variant belongs to; another agent of the package
/// or one the host has.</param>
public sealed record NhAssistantPackageAgentDefinition(
    string? DisplayName = null,
    string? Description = null,
    string? Instructions = null,
    NhAssistantInstructionAssetReference? InstructionsAsset = null,
    IReadOnlyList<string>? ToolSelectors = null,
    string? RequiredPolicy = null,
    string? Autonomy = null,
    bool? OfferedInChat = null,
    IReadOnlyList<string>? WorksOnSubjectTypes = null,
    bool? WorksOnAllSubjects = null,
    bool? WorksOnApplication = null,
    bool? PerDivision = null,
    string? RunPolicy = null,
    string? ViewPolicy = null,
    string? Profile = null,
    string? DataClassification = null,
    bool? StartsOff = null,
    bool? StartsInShadow = null,
    string? ShadowOf = null)
{
    /// <summary>
    /// For an agent created in the administration: it uses compositions, within the importing host's
    /// <c>UseCompositionsAsData</c> (field error <c>compositions: not-allowed</c> otherwise). Written only
    /// when on; left out is off.
    /// </summary>
    public bool? Compositions { get; init; }

    /// <summary>
    /// For an agent created in the administration: it uses the script tool, as <see cref="Compositions"/>
    /// does for compositions (<c>scripts: not-allowed</c>).
    /// </summary>
    public bool? Scripts { get; init; }
}

/// <summary>
/// The run settings of an agent created in the administration, mapped to
/// <see cref="NhAssistantAgentRunSettingsRequest"/> on import. The technical account never travels:
/// the import names it per agent (<see cref="NhAssistantAgentPackageImportOptions.ServiceAccounts"/>).
/// </summary>
public sealed record NhAssistantPackageRunSettings(
    string Accountability,
    bool DelegateFromInitiator = false,
    bool AllowGatewayReads = false,
    string? ElevatedReads = null,
    string? ApprovalPolicy = null,
    int? RetryCount = null,
    int? DailyToolCalls = null,
    long? DailyTokens = null,
    int? MaxConcurrentRuns = null,
    int? MaxRunsPerSubjectPerDay = null,
    long? MaxTokensPerRun = null,
    string? TriageProfile = null,
    string? RuleHandler = null,
    bool AcceptsFiles = false,
    int? MaxFileBytes = null,
    int? MaxFilePages = null,
    int? MaxFilesPerTurn = null,
    int? MaxFileTokensPerTurn = null)
{
    /// <summary>
    /// The alert kinds the run settings list, ordered by id (FB93): written only when there are any, so
    /// the hash of run settings without them is the one they had before the list existed. Left out lists
    /// none. The import refuses a kind the importing host does not register as a save does
    /// (<c>alertKinds: not-found</c>); a host before this field refuses such a package as an unknown
    /// property.
    /// </summary>
    public IReadOnlyList<string>? AlertKinds { get; init; }

    /// <summary>
    /// The agent keeps a plan of its work: written only when it does, so the hash of run settings
    /// without it is the one they had before the setting existed. Left out keeps no plan.
    /// </summary>
    public bool? KeepsPlan { get; init; }

    /// <summary>
    /// The JSON Schema of the agent's working memory (AO-7): written only when the settings hold one, so
    /// the hash of run settings without it is the one they had before the schema existed. Left out removes
    /// the importing host's schema. The import checks it as a save does (<c>memorySchema: invalid</c>); a host
    /// before this field refuses such a package as an unknown property.
    /// </summary>
    public string? MemorySchema { get; init; }

    /// <summary>The version of <see cref="MemorySchema"/>, written with it.</summary>
    public int? MemorySchemaVersion { get; init; }
}

/// <summary>
/// The live version of a data skill, mapped to <see cref="NhAssistantDataSkillRequest"/> on import.
/// </summary>
/// <param name="StartsOff">For a new skill: it starts off.</param>
public sealed record NhAssistantPackageSkill(
    string Id,
    string Description,
    string? Instructions = null,
    NhAssistantInstructionAssetReference? InstructionsAsset = null,
    IReadOnlyList<string>? Tools = null,
    string? Profile = null,
    string? RuleHandler = null,
    long? MaxTokensPerRun = null,
    int? DailyToolCalls = null,
    long? DailyTokens = null,
    string? ApprovalPolicy = null,
    string? DataClassification = null,
    bool AcceptsFiles = false,
    int? MaxFileBytes = null,
    int? MaxFilePages = null,
    int? MaxFilesPerTurn = null,
    int? MaxFileTokensPerTurn = null,
    bool? StartsOff = null)
{
    /// <summary>
    /// The JSON Schema of the typed result the skill's runs end with (AO-11): written only when the skill
    /// holds one, so the hash of a skill without it is the one it had before the schema existed. Left out
    /// removes the importing host's schema. The import checks it as a save does (<c>resultSchema: invalid</c>);
    /// a host before this field refuses such a package as an unknown property.
    /// </summary>
    public string? ResultSchema { get; init; }
}

/// <summary>
/// The live version of a data trigger, mapped to <see cref="NhAssistantDataTriggerRequest"/> on
/// import. Its id stays (PK5): an id a trigger of an agent outside the package has is refused.
/// </summary>
/// <param name="Source"><c>event</c>, <c>schedule</c> or <c>webhook</c>.</param>
public sealed record NhAssistantPackageTrigger(
    string Id,
    string Source,
    string? Skill = null,
    string? Event = null,
    IReadOnlyList<string>? Filters = null,
    string? Cron = null,
    string? TimeZone = null,
    string? SubjectSet = null,
    string? Message = null,
    string? Conflict = null,
    int? DebounceSeconds = null)
{
    /// <summary>
    /// For a webhook (AO-10): the object type of its subject, written only for a webhook with one, so the
    /// hash of every other trigger stays as it was. A package never carries the webhook's secret: an import
    /// creates a new one that an administrator fetches (<see cref="NhAssistantAgentPackagePartDto.WebhookSecretToFetch"/>).
    /// A host before this field refuses such a package as an unknown property.
    /// </summary>
    public string? SubjectType { get; init; }

    /// <summary>For a webhook with a subject type: the payload's field with the subject's id.</summary>
    public string? SubjectField { get; init; }
}

/// <summary>
/// A consultation defined as data, mapped to <see cref="NhAssistantDataConsultationRequest"/> on import.
/// </summary>
/// <param name="StartsOff">For a new consultation: it starts off.</param>
public sealed record NhAssistantPackageConsultation(
    string SubjectType,
    string Description,
    string? Instructions = null,
    string? MinimumRole = null,
    string? AskerPolicy = null,
    IReadOnlyList<string>? Routes = null,
    string? ProposalRole = null,
    string? ProposalPolicy = null,
    IReadOnlyList<string>? ToolSelectors = null,
    int? MaxToolCalls = null,
    int? TimeoutSeconds = null,
    int? MaxAnswerChars = null,
    int? MaxHistoryMessages = null,
    bool AllowRequests = false,
    bool ExposeToMcp = false,
    string? DataClassification = null,
    bool? StartsOff = null)
{
    /// <summary>
    /// The consultation takes requests only (<see cref="NhAssistantDataConsultationRequest.RequestsOnly"/>):
    /// written only when it does, without the settings of a consultation's own turn, so a package of a
    /// consultation that is also consulted keeps its hash. A host before this field refuses such a
    /// package as an unknown property instead of importing a consultation that answers too.
    /// </summary>
    public bool? RequestsOnly { get; init; }
}

/// <summary>
/// A hand-off defined as data that the agent accepts, mapped to <see cref="NhAssistantDataHandOffRequest"/>
/// on import. A source may be another agent of the package (PK17) or one the host has.
/// </summary>
public sealed record NhAssistantPackageHandOff(
    string SubjectType,
    IReadOnlyList<string> Sources,
    string? Description = null,
    bool NotifySource = false,
    int? MaxPerSubjectPerDay = null);

/// <summary>
/// A subject set as data in an agent package (AO-9), mapped to <see cref="NhAssistantSubjectSetRequest"/> on
/// import: the definition an administrator composed over a source code declares with
/// <c>AddGatewaySubjectSource</c>, which the importing host must declare under the same name.
/// </summary>
/// <param name="Name">The set's name, as data triggers name it: dash-case segments joined by dots.</param>
/// <param name="Description">What the set selects.</param>
/// <param name="Source">The name of the gateway source the set reads.</param>
/// <param name="MaxSubjectsPerTick">The most subjects a tick starts, within the source's maximum on the
/// importing host.</param>
/// <param name="Filters">Its filters on fields the source's resource offers; left out for none.</param>
/// <param name="OrderBy">Its order on fields the resource offers; left out for none.</param>
public sealed record NhAssistantPackageSubjectSet(
    string Name,
    string Description,
    string Source,
    int MaxSubjectsPerTick,
    IReadOnlyList<NhAssistantPackageSubjectSetFilter>? Filters = null,
    IReadOnlyList<NhAssistantPackageSubjectSetOrder>? OrderBy = null);

/// <summary>
/// A filter of a subject set in an agent package: a field, an operator the gateway offers for it and the
/// value; <see langword="null"/> for an operator without one.
/// </summary>
public sealed record NhAssistantPackageSubjectSetFilter(string Key, string Operator, string? Value = null);

/// <summary>
/// An order of a subject set in an agent package: a field and <c>asc</c> or <c>desc</c>.
/// </summary>
public sealed record NhAssistantPackageSubjectSetOrder(string Key, string Direction);

/// <summary>
/// The live version of a rule script in an agent package: the script and the writing tools it may call.
/// </summary>
/// <param name="Script">The body of an async JavaScript function.</param>
/// <param name="Skill">The skill whose rules it is; <see langword="null"/> for the agent's own rules.</param>
/// <param name="Writes">The writing tools it may call, by id, within the importing host's ceiling.</param>
public sealed record NhAssistantPackageRuleScript(
    string Script,
    string? Skill = null,
    IReadOnlyList<string>? Writes = null);

/// <summary>
/// How an export builds its package (PK13).
/// </summary>
/// <param name="PackageId">The package id; by default the id of the package the first agent is linked
/// to, otherwise the first agent's id. Exporting linked agents keeps their package id.</param>
/// <param name="Version">The package version; by default the next one after the linked package's,
/// otherwise 1.</param>
/// <param name="Description">What the package is for, at most 500 characters.</param>
/// <param name="Locks">Per agent id, the locked fields per part key, each <c>*</c> or fields of
/// <see cref="NhAssistantPackageLockFields"/>; a part the export does not hold is refused.</param>
public sealed record NhAssistantAgentPackageExportOptions(
    string? PackageId = null,
    int? Version = null,
    string? Description = null,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyList<string>>>? Locks = null);

/// <summary>
/// An exported package with the references its agents make to agents outside it (PK18).
/// </summary>
/// <param name="Package">The package, ready to download or import.</param>
/// <param name="Hash">The SHA-256 of the package's canonical JSON, lowercase hex.</param>
/// <param name="Warnings">Every reference to an agent outside the selection, which must exist on the host
/// the package is imported into, and every metadata value the export left out because its entry stays on
/// this host (<see cref="NhAssistantAgentPackageWarnings.HostOwnMetadata"/>, AO-28).</param>
public sealed record NhAssistantAgentPackageExportDto(
    NhAssistantAgentPackage Package,
    string Hash,
    IReadOnlyList<NhAssistantAgentPackageWarningDto> Warnings);

/// <summary>
/// A reference of an exported agent to an agent outside the selection.
/// </summary>
/// <param name="AgentId">The exported agent.</param>
/// <param name="Part">The part that makes the reference, such as <c>handOff:project</c>.</param>
/// <param name="Code">What the reference is, one of <see cref="NhAssistantAgentPackageWarnings"/>.</param>
/// <param name="ReferencedAgentId">The agent outside the selection.</param>
public sealed record NhAssistantAgentPackageWarningDto(
    string AgentId,
    string Part,
    string Code,
    string ReferencedAgentId);

/// <summary>
/// The codes of <see cref="NhAssistantAgentPackageWarningDto.Code"/>.
/// </summary>
public static class NhAssistantAgentPackageWarnings
{
    /// <summary>A hand-off the agent accepts names a source outside the selection.</summary>
    public const string HandOffSource = "hand-off-source";

    /// <summary>The agent is a data shadow variant of a live agent outside the selection.</summary>
    public const string ShadowOf = "shadow-of";

    /// <summary>An agent outside the selection selects a consultation of the agent.</summary>
    public const string ConsultationAsker = "consultation-asker";

    /// <summary>A shadow variant outside the selection receives the agent's triggers.</summary>
    public const string ShadowVariant = "shadow-variant";

    /// <summary>
    /// The export left out the agent's value of the metadata entry its part names (<c>metadata:{name}</c>),
    /// because the entry is registered with <c>HostOwn()</c> (AO-28): the importing host keeps, or sets, its own.
    /// It names no agent outside the selection, so its
    /// <see cref="NhAssistantAgentPackageWarningDto.ReferencedAgentId"/> is the exported agent itself.
    /// </summary>
    public const string HostOwnMetadata = "host-own-metadata";
}

/// <summary>
/// How an import applies a package (PK4, PK7, PK10).
/// </summary>
/// <param name="ServiceAccounts">Per agent id, the technical account on this host for run settings that
/// answer to one; without it such run settings are refused with <c>serviceAccountActorId: required</c>.
/// The account must exist and may sign in (<c>assistant-service-account-not-found</c> otherwise).</param>
/// <param name="Apply"><c>live</c> (default): a changed skill or trigger becomes its new live version;
/// <c>shadow</c>: it becomes the candidate next to the live version, to compare and promote. New skills
/// and triggers start in shadow either way.</param>
/// <param name="Relink">Parts an administrator unlinked that take the package's version again instead of
/// staying <c>kept-local</c>; a reference without a part relinks every part of the agent, also an agent
/// that was unlinked as a whole. To let an existing agent that belongs to no package join the package, name
/// it in <see cref="Join"/> instead.</param>
public sealed record NhAssistantAgentPackageImportOptions(
    IReadOnlyDictionary<string, string>? ServiceAccounts = null,
    string? Apply = null,
    IReadOnlyList<NhAssistantPackagePartReference>? Relink = null)
{
    /// <summary>
    /// Agents of the package, by id, that this host has created in the administration and that belong to no
    /// package, which join the package with this import (AO-27): every part of such an agent takes the package's
    /// version, as for an agent of the package, with the save validators, locks and rights checks of an import,
    /// and is linked to the package's version; the preview and the import mark its part <c>agent</c> with
    /// <see cref="NhAssistantAgentPackagePartDto.JoinsPackage"/>. A subject set of the host that differs from the
    /// package's stays a conflict (<c>assistant-subject-set-conflict</c>) unless <see cref="Relink"/> names it,
    /// because a set belongs to the application. Without it such an agent refuses the package with
    /// <c>assistant-agent-exists</c>, as before. An agent of another package must be unlinked from it first, and
    /// one the host does not have, or that already belongs to the package, is created or upgraded as usual. Each
    /// id must name an agent of the package (<c>join: invalid</c>).
    /// </summary>
    public IReadOnlyList<string>? Join { get; init; }
}

/// <summary>
/// A part of an agent: <paramref name="Part"/> a key of <see cref="NhAssistantPackagePartKinds"/>, or
/// <see langword="null"/> for every part of the agent.
/// </summary>
public sealed record NhAssistantPackagePartReference(string AgentId, string? Part = null);

/// <summary>
/// The outcome per part of a preview or an import (PK6), one of <see cref="NhAssistantPackagePartOutcomes"/>.
/// </summary>
/// <param name="AgentId">The agent.</param>
/// <param name="Part">The part key, such as <c>agent</c> or <c>skill:triage</c>.</param>
/// <param name="Outcome">What the import does or did with the part.</param>
/// <param name="ChangedLocally">Whether the host's part was changed after the last import of the
/// package: an import overwrites the unlocked fields that changed (PK10).</param>
/// <param name="Code">For a refused part without field errors: the failure code, such as
/// <c>assistant-agent-exists</c>; otherwise <see langword="null"/>.</param>
/// <param name="Errors">For a refused part: the field errors of the save validators, by field.</param>
/// <param name="LockedFields">The fields the package locks on the part, <c>*</c> for all.</param>
public sealed record NhAssistantAgentPackagePartDto(
    string AgentId,
    string Part,
    string Outcome,
    bool ChangedLocally,
    string? Code,
    IReadOnlyDictionary<string, string[]>? Errors,
    IReadOnlyList<string> LockedFields)
{
    /// <summary>
    /// For a part an import made a candidate of (<see cref="AsCandidate"/>): the candidate's version;
    /// otherwise <see langword="null"/>, also in a preview.
    /// </summary>
    public int? CandidateVersion { get; init; }

    /// <summary>
    /// <see langword="true"/> for a part the import saves, or saved, as the candidate next to its live version
    /// instead of live: a changed skill or trigger under <c>apply: shadow</c>, and a new or changed rule script on
    /// a host whose ceiling imports rule scripts as candidates (<c>UseRuleScriptsAsData(scripts =&gt;
    /// scripts.ImportAsCandidate())</c>, AO-18) or requires four eyes. The live version keeps running until an
    /// administrator sets the candidate live; a rule script's candidate is saved in the importing administrator's
    /// name. Also <see langword="true"/> for a rule script part that is <c>unchanged</c> because the package's
    /// version already waits as the candidate, which the import leaves as it is. <see langword="null"/> otherwise.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? AsCandidate { get; init; }

    /// <summary>
    /// What the part changes of whose rights the agent uses, who reaches it, who decides its proposals and what
    /// runs without approval, by field; <see langword="null"/> when it changes none of them. An import of such a
    /// part takes the application's agent rights policy (<c>UseAgentRightsPolicy</c>).
    /// </summary>
    public IReadOnlyList<string>? RightsChanges { get; init; }

    /// <summary>
    /// For a webhook trigger the import creates (AO-10): <see langword="true"/>, because a package never
    /// carries a secret and the trigger gets a new one on this host that an administrator must fetch
    /// (<c>POST admin/agents/{id}/triggers/{triggerId}/webhook-secret</c>) and give to the calling system;
    /// until then no call is verified. <see langword="null"/> otherwise; a changed webhook trigger keeps the
    /// host's secret.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? WebhookSecretToFetch { get; init; }

    /// <summary>
    /// For a part <c>metadata:{name}</c> whose entry this host registers with <c>HostOwn()</c> (AO-28):
    /// <see langword="true"/>. Such a part is <c>kept-local</c>: the import never takes the package's value, never
    /// links the part and removes a link an earlier import gave it, so it is never reported as changed or left
    /// behind; the host keeps its own value, or has none. A package exported by a host that registers the entry so
    /// does not carry it at all. <see langword="null"/> otherwise.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? HostOwn { get; init; }

    /// <summary>
    /// For the part <c>agent</c> of an agent this host has that belongs to no package and that the import makes one
    /// of the package's agents (AO-27): <see langword="true"/>. That is an agent created in the administration that
    /// <see cref="NhAssistantAgentPackageImportOptions.Join"/> names (or a <c>Relink</c> of the whole agent), and an
    /// agent in code the package overlays for the first time; its parts take the package's version and are linked.
    /// <see langword="null"/> otherwise, also for a refused part.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? JoinsPackage { get; init; }

    /// <summary>
    /// For a webhook trigger part: its full public address on this host, <c>{PublicBaseUrl}/triggers/{triggerId}</c>,
    /// when the host has <c>NewHeap:AI:Assistant:PublicBaseUrl</c> (AO-25), so the administrator who imports it can
    /// give the calling system its address with the secret; <see langword="null"/> otherwise, also for a refused part.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? WebhookAddress { get; init; }
}

/// <summary>
/// The outcomes of <see cref="NhAssistantAgentPackagePartDto.Outcome"/>.
/// </summary>
public static class NhAssistantPackagePartOutcomes
{
    /// <summary>The host does not have the part; the import adds it.</summary>
    public const string Created = "created";

    /// <summary>The host has the part linked to the package and the package changes it.</summary>
    public const string Changed = "changed";

    /// <summary>The host has the part as the package has it.</summary>
    public const string Unchanged = "unchanged";

    /// <summary>
    /// An administrator unlinked the part; the import leaves it as it is (PK10). Also a metadata part whose entry
    /// stays on this host (<see cref="NhAssistantAgentPackagePartDto.HostOwn"/>, AO-28).
    /// </summary>
    public const string KeptLocal = "kept-local";

    /// <summary>
    /// The host's agent, or part, came from an earlier version of the package that no longer contains
    /// it; the import unlinks it and never deletes it (PK5).
    /// </summary>
    public const string LeftBehind = "left-behind";

    /// <summary>The check refused the part; nothing of the package is imported.</summary>
    public const string Refused = "refused";

    /// <summary>
    /// A part of the live agent that a promoted shadow variant does not carry stays as it is and stays
    /// linked, to the variant's package version, with the locks and the hash of its link
    /// (<see cref="NhAssistantUncarriedParts.Relink"/>, FB33). Only a promotion reports it.
    /// </summary>
    public const string KeptLinked = "kept-linked";
}

/// <summary>
/// What an import would do (<see cref="INhAssistantAgentPackages.PreviewImportAsync"/>) or did.
/// </summary>
/// <param name="PackageId">The package.</param>
/// <param name="PackageVersion">The package's version.</param>
/// <param name="InstalledVersion">The version of the package the host has; <see langword="null"/> for a
/// package it does not have.</param>
/// <param name="Importable">Whether no part is refused.</param>
/// <param name="Parts">Per agent, its parts in dependency order: agent, metadata, run settings, skills,
/// subject sets, triggers, consultations, hand-offs and rule scripts; agents and parts left behind last.</param>
public sealed record NhAssistantAgentPackagePreviewDto(
    string PackageId,
    int PackageVersion,
    int? InstalledVersion,
    bool Importable,
    IReadOnlyList<NhAssistantAgentPackagePartDto> Parts);

/// <summary>
/// What an import did: every part's outcome, as the preview showed it.
/// </summary>
/// <param name="Hash">The SHA-256 of the package's canonical JSON, lowercase hex, as audited.</param>
public sealed record NhAssistantAgentPackageImportDto(
    string PackageId,
    int PackageVersion,
    string Hash,
    IReadOnlyList<NhAssistantAgentPackagePartDto> Parts);

/// <summary>
/// The parts an unlink took out of their package.
/// </summary>
/// <param name="PackageId">The package they belonged to.</param>
/// <param name="Parts">The part keys that are now local.</param>
public sealed record NhAssistantAgentPackageUnlinkDto(
    string AgentId,
    string PackageId,
    IReadOnlyList<string> Parts);

/// <summary>
/// The package link of one part (PK11), as the administration shows it next to the part: which
/// package it came from and which of its fields stay read-only.
/// </summary>
/// <param name="Part">The part key.</param>
/// <param name="PackageId">The package.</param>
/// <param name="PackageVersion">The version of the package the part was imported from.</param>
/// <param name="LockedFields">The locked fields, <c>*</c> for all; empty when the package locks none.</param>
/// <param name="Hash">The SHA-256 of the part's canonical JSON at import.</param>
/// <param name="ChangedLocally">Whether the part changed after its import; the next upgrade overwrites
/// its unlocked fields.</param>
/// <param name="LinkedAt">When the import linked it.</param>
/// <param name="LinkedBy">Who imported it.</param>
public sealed record NhAssistantPackagePartLinkDto(
    string Part,
    string PackageId,
    int PackageVersion,
    IReadOnlyList<string> LockedFields,
    string Hash,
    bool ChangedLocally,
    DateTimeOffset LinkedAt,
    string LinkedBy);

/// <summary>
/// The package an agent belongs to, with the link of every part that is still linked.
/// </summary>
/// <param name="PackageId">The package.</param>
/// <param name="PackageVersion">The version of the package the host has.</param>
/// <param name="Parts">The linked parts, ordered by part key.</param>
public sealed record NhAssistantAgentPackageLinkDto(
    string PackageId,
    int PackageVersion,
    IReadOnlyList<NhAssistantPackagePartLinkDto> Parts);

/// <summary>
/// A package this host imported, as it stores it (PK11), with the current link of every part that is
/// still linked to it (<see cref="INhAssistantAgentPackages.GetPackageAsync"/>). It stays after its
/// agents or parts were unlinked, so the installed version stays known.
/// </summary>
/// <param name="PackageId">The package.</param>
/// <param name="Version">The version of the package the host has.</param>
/// <param name="FormatVersion">The version of the package format it was read with.</param>
/// <param name="Hash">The SHA-256 of the package's canonical JSON at import, lowercase hex.</param>
/// <param name="AgentIds">The agents that belong to the package on this host, ordered by id; an agent
/// the last upgrade no longer contained, or that an administrator unlinked as a whole, is not one.</param>
/// <param name="ImportedAt">When the host imported this version.</param>
/// <param name="ImportedBy">Who imported it.</param>
/// <param name="Agents">The parts still linked to the package, per agent ordered by id; empty once
/// everything was unlinked.</param>
public sealed record NhAssistantInstalledAgentPackageDto(
    string PackageId,
    int Version,
    int FormatVersion,
    string Hash,
    IReadOnlyList<string> AgentIds,
    DateTimeOffset ImportedAt,
    string ImportedBy,
    IReadOnlyList<NhAssistantPackageAgentLinksDto> Agents);

/// <summary>
/// The parts of one agent that are linked to a package.
/// </summary>
/// <param name="AgentId">The agent.</param>
/// <param name="Parts">Its linked parts, ordered by part key, each with whether it changed locally.</param>
public sealed record NhAssistantPackageAgentLinksDto(
    string AgentId,
    IReadOnlyList<NhAssistantPackagePartLinkDto> Parts);

/// <summary>
/// The body of <c>POST admin/agent-packages/export</c>.
/// </summary>
/// <param name="AgentIds">The agents to export, 1 to 20; exactly these (PK18).</param>
public sealed record NhAssistantAgentPackageExportRequest(
    IReadOnlyList<string>? AgentIds,
    NhAssistantAgentPackageExportOptions? Options = null);

/// <summary>
/// The body of <c>POST admin/agent-packages/preview</c> and <c>POST admin/agent-packages/import</c>.
/// </summary>
/// <param name="Package">The package as JSON, read strictly (<see cref="NhAssistantAgentPackageFormat.Read(JsonElement)"/>).</param>
public sealed record NhAssistantAgentPackageImportRequest(
    JsonElement? Package,
    NhAssistantAgentPackageImportOptions? Options = null);

/// <summary>
/// The body of <c>POST admin/agent-packages/read</c> (FB34).
/// </summary>
/// <param name="AgentIds">The agents to read, 1 to 20, each once; agents of different packages may be
/// read together.</param>
public sealed record NhAssistantAgentPackageReadRequest(IReadOnlyList<string>? AgentIds);

/// <summary>
/// The answer of <c>POST admin/agent-packages/read</c> (FB34): the agents as
/// <see cref="INhAssistantAgentPackages.ReadAsync"/> reads them.
/// </summary>
/// <param name="Agents">Exactly the agents asked for, in the same order, each with every part as an
/// export puts it in a package and its SHA-256 per part in <see cref="NhAssistantPackageAgent.Hashes"/>,
/// without locks.</param>
public sealed record NhAssistantAgentPackageReadDto(IReadOnlyList<NhAssistantPackageAgent> Agents);

/// <summary>
/// The answer of <c>POST admin/agent-packages/read-files</c> (AO-13): the package of a folder's ZIP, ready
/// for <c>POST admin/agent-packages/preview</c> and <c>import</c>, and the parts edited by hand.
/// </summary>
/// <param name="Package">The package as <see cref="NhAssistantAgentPackageFormat.Write"/> writes it, with
/// every part's hash computed from the files.</param>
/// <param name="EditedParts">The parts whose files no longer have the hash the folder's
/// <c>package.json</c> records (<see cref="NhAssistantAgentPackageFromFiles.EditedParts"/>).</param>
public sealed record NhAssistantAgentPackageFilesReadDto(
    JsonElement Package,
    IReadOnlyList<NhAssistantPackageEditedPart> EditedParts);

/// <summary>
/// The body of <c>POST admin/agents/{id}/package/unlink</c>.
/// </summary>
/// <param name="Part">The part key to unlink; <see langword="null"/> unlinks the whole agent.</param>
/// <param name="Reason">At most 500 characters.</param>
public sealed record NhAssistantAgentPackageUnlinkRequest(string? Part = null, string? Reason = null);

/// <summary>
/// The routes of the agent package endpoints, relative to the assistant's base path, all behind the
/// administration policy.
/// </summary>
public static class NhAssistantAgentPackageRoutes
{
    /// <summary>Exports agents as a package and answers with the JSON download.</summary>
    public const string Export = "admin/agent-packages/export";

    /// <summary>Previews an import per part.</summary>
    public const string Preview = "admin/agent-packages/preview";

    /// <summary>Imports a package in one transaction.</summary>
    public const string Import = "admin/agent-packages/import";

    /// <summary>Unlinks an agent, or one part of it, from its package.</summary>
    public const string Unlink = "admin/agents/{id}/package/unlink";

    /// <summary>
    /// Reads agents' parts and hashes as an export builds them, without exporting or auditing (FB34).
    /// </summary>
    public const string Read = "admin/agent-packages/read";

    /// <summary>
    /// A package this host imported, with the current link of every part still linked to it, without
    /// an audit (FB34).
    /// </summary>
    public const string Package = "admin/agent-packages/{packageId}";

    /// <summary>
    /// Exports agents as a package as <see cref="Export"/> does, and answers with the ZIP of its folder of
    /// files (<see cref="NhAssistantAgentPackageFiles"/>, AO-13).
    /// </summary>
    public const string ExportFiles = "admin/agent-packages/export-files";

    /// <summary>
    /// Reads the ZIP of a package folder into the package and the parts edited by hand
    /// (<see cref="NhAssistantAgentPackageFilesReadDto"/>, AO-13), for <see cref="Preview"/> and
    /// <see cref="Import"/>; it changes and audits nothing.
    /// </summary>
    public const string ReadFiles = "admin/agent-packages/read-files";

    /// <summary>
    /// The response header of the export download that lists the references to agents outside the
    /// selection (<see cref="NhAssistantAgentPackageExportDto.Warnings"/>) as a JSON array. A browser on
    /// another origin reads it only when the host's CORS policy exposes it, for example with
    /// <c>UseCors(cors =&gt; cors.WithExposedHeaders(NhAssistantAgentPackageRoutes.WarningsHeader))</c> of
    /// NewHeap.Platform.AspNet.Common, which exposes <c>Content-Disposition</c> and the correlation id.
    /// </summary>
    public const string WarningsHeader = "X-NewHeap-Package-Warnings";
}

/// <summary>
/// The source-generated JSON of the agent package endpoints: web (camelCase) names, nulls written.
/// </summary>
[JsonSourceGenerationOptions(
    JsonSerializerDefaults.Web,
    DefaultIgnoreCondition = JsonIgnoreCondition.Never)]
[JsonSerializable(typeof(NhAssistantAgentPackageExportRequest))]
[JsonSerializable(typeof(NhAssistantAgentPackageImportRequest))]
[JsonSerializable(typeof(NhAssistantAgentPackageUnlinkRequest))]
[JsonSerializable(typeof(NhAssistantAgentPackagePreviewDto))]
[JsonSerializable(typeof(NhAssistantAgentPackageImportDto))]
[JsonSerializable(typeof(NhAssistantAgentPackageUnlinkDto))]
[JsonSerializable(typeof(NhAssistantAgentPackageWarningDto[]))]
[JsonSerializable(typeof(NhAssistantAgentPackageLinkDto))]
[JsonSerializable(typeof(NhAssistantAgentPackageReadRequest))]
[JsonSerializable(typeof(NhAssistantAgentPackageReadDto))]
[JsonSerializable(typeof(NhAssistantInstalledAgentPackageDto))]
[JsonSerializable(typeof(NhAssistantAgentPackageFilesReadDto))]
public sealed partial class NhAssistantAgentPackageJsonSerializerContext : JsonSerializerContext;
