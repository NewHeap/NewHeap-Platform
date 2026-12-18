using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.Common.Models;

namespace NewHeap.Platform.AI.Chat.AspNet.AgentRuns;

/// <summary>
/// What an import of a package does on this host (PK6): every agent with the row it would have and
/// every part with its outcome, the row it would store and the version it expects, checked as a save
/// checks it and once more as a whole against the host as it would be after the import (PK17).
/// </summary>
internal sealed class NhAssistantPackagePlan(NhAssistantAgentPackage package, string hash, AssistantAgentPackage? installed)
{
    public NhAssistantAgentPackage Package { get; } = package;

    /// <summary>
    /// The SHA-256 of the package's canonical JSON.
    /// </summary>
    public string Hash { get; } = hash;

    /// <summary>
    /// The version of the package the host has; <see langword="null"/> for a package it does not have.
    /// </summary>
    public AssistantAgentPackage? Installed { get; } = installed;

    public List<NhAssistantPlannedAgent> Agents { get; } = [];

    /// <summary>
    /// Every part in dependency order per agent, agents left behind last.
    /// </summary>
    public List<NhAssistantPlannedPart> Parts { get; } = [];

    /// <summary>
    /// The agents of the installed package the package no longer contains.
    /// </summary>
    public List<string> LeftBehindAgents { get; } = [];

    /// <summary>
    /// The promotion of a package-linked shadow variant this plan applies to its live agent
    /// (FB11); <see langword="null"/> for an import.
    /// </summary>
    public NhAssistantPackagePromotion? Promotion { get; init; }

    public bool Importable => Parts.All(part => part.Outcome != NhAssistantPackagePartOutcomes.Refused);

    public IEnumerable<NhAssistantPlannedPart> PartsOf(string agentId, string kind)
    {
        return Parts.Where(part => part.AgentId == agentId && part.Kind == kind);
    }
}

/// <summary>
/// A shadow variant whose parts all belong to one package, promoted as that package's version onto
/// its live agent (FB11): the plan applies the variant's parts to the live agent with the import's
/// rules, and the write deletes the variant in the same transaction.
/// </summary>
/// <param name="VariantId">The variant, which the promotion deletes.</param>
/// <param name="VariantVersion">The variant's version the promotion was decided on.</param>
/// <param name="LiveAgentId">The live agent that takes the package version.</param>
/// <param name="Reason">Stored with the versions of the parts it saves; <see langword="null"/> uses the
/// import's.</param>
/// <param name="RelinkUncarried">The live agent's linked parts the variant does not carry stay linked to
/// the package version, as <see cref="NhAssistantPackagePartOutcomes.KeptLinked"/> (FB33); otherwise
/// they lose their link.</param>
internal sealed record NhAssistantPackagePromotion(
    string VariantId,
    int VariantVersion,
    string LiveAgentId,
    string? Reason,
    bool RelinkUncarried = false);

/// <summary>
/// One agent of a package as the import plans it.
/// </summary>
internal sealed class NhAssistantPlannedAgent(NhAssistantPackageAgent source, AssistantAgent? hostRow)
{
    public NhAssistantPackageAgent Source { get; } = source;

    public string Id => Source.Id;

    /// <summary>
    /// The package carries the agent as an overlay of an agent in code.
    /// </summary>
    public bool InCode => Source.Source == NhAssistantAgentSources.Code;

    /// <summary>
    /// The agent as the host has it; <see langword="null"/> for one the import creates.
    /// </summary>
    public AssistantAgent? HostRow { get; } = hostRow;

    /// <summary>
    /// The agent belongs to the installed package, or the import relinks it as a whole: its parts
    /// without a link are local.
    /// </summary>
    public bool Member { get; set; }

    /// <summary>
    /// The host has the agent, it belongs to no package, and the import makes it one of the package's agents
    /// (AO-27): an agent created in the administration the import's <c>Join</c> names or relinks as a whole, or an
    /// agent in code the package overlays for the first time. Its parts take the package's version.
    /// </summary>
    public bool Joining { get; set; }

    /// <summary>
    /// The shadow variant whose package version the agent takes (FB11): its links to another package
    /// end, and the variant's trigger ids become its own; <see langword="null"/> for an import.
    /// </summary>
    public string? PromotedVariantId { get; init; }

    /// <summary>
    /// The input the definition maps to.
    /// </summary>
    public NhAssistantAgentInput? Input { get; set; }

    /// <summary>
    /// The agent's row as it would be after the import.
    /// </summary>
    public AssistantAgent? Row { get; set; }

    /// <summary>
    /// The rows of the metadata of an agent the import creates.
    /// </summary>
    public IReadOnlyList<AssistantAgentMetadata> NewMetadataRows { get; set; } = [];

    /// <summary>
    /// The checked values of the metadata of an agent created in the administration the import changes.
    /// </summary>
    public IReadOnlyDictionary<string, NhAssistantAgentMetadataCheck?> MetadataValues { get; set; } =
        new Dictionary<string, NhAssistantAgentMetadataCheck?>(StringComparer.Ordinal);

    public IReadOnlyList<AssistantAgentMetadata> HostMetadata { get; set; } = [];

    /// <summary>
    /// The links of the agent's parts to the package.
    /// </summary>
    public IReadOnlyList<AssistantAgentPackageLink> Links { get; set; } = [];

    /// <summary>
    /// The agent's row after the import changed it, and what its metadata became.
    /// </summary>
    public AssistantAgent? UpdatedRow { get; set; }

    public List<Persistence.NhAssistantAgentMetadataChange> MetadataChanges { get; } = [];
}

/// <summary>
/// One part of an agent as the import plans it, with its outcome (PK6).
/// </summary>
internal sealed class NhAssistantPlannedPart(string agentId, string kind, string key)
{
    public string AgentId { get; } = agentId;

    public string Kind { get; } = kind;

    public string Key { get; } = key;

    public string Part => NhAssistantPackagePartKinds.PartOf(Kind, Key);

    public string Outcome { get; set; } = NhAssistantPackagePartOutcomes.Created;

    public bool ChangedLocally { get; set; }

    public string? Code { get; private set; }

    public SortedDictionary<string, List<string>> Errors { get; } = new(StringComparer.Ordinal);

    public IReadOnlyList<string> LockedFields { get; set; } = [];

    public AssistantAgentPackageLink? Link { get; set; }

    /// <summary>
    /// The part as the host has it: a row of the part's kind, or a metadata row.
    /// </summary>
    public object? Current { get; set; }

    /// <summary>
    /// The row the import stores: of the part's kind, or the checked value of a metadata entry.
    /// </summary>
    public object? Row { get; set; }

    public int? ExpectedVersion { get; set; }

    /// <summary>
    /// The import saves the part as the candidate next to its live version: a changed skill or trigger under
    /// <c>apply: shadow</c>, a new or changed rule script on a host whose ceiling imports rule scripts as
    /// candidates or requires four eyes (AO-18), or such a rule script that already waits as the candidate and
    /// stays one.
    /// </summary>
    public bool AsCandidate { get; set; }

    /// <summary>
    /// A new skill starts off.
    /// </summary>
    public bool StartsOff { get; set; }

    /// <summary>
    /// A metadata part whose entry stays on this host (<c>HostOwn()</c>, AO-28): kept local, never written or
    /// linked, and a link an earlier import gave it ends with this import.
    /// </summary>
    public bool HostOwn { get; set; }

    /// <summary>
    /// The part <c>agent</c> of an agent that joins the package with this import (AO-27).
    /// </summary>
    public bool JoinsPackage { get; set; }

    /// <summary>
    /// The technical account run settings answer to on this host.
    /// </summary>
    public string? ServiceAccount { get; set; }

    /// <summary>
    /// The version the store gave the part.
    /// </summary>
    public int? SavedVersion { get; set; }

    /// <summary>
    /// The SHA-256 of the part as the host has it after the import, for its link.
    /// </summary>
    public string? Hash { get; set; }

    /// <summary>
    /// The lockable fields of the part as the host has it after the import.
    /// </summary>
    public IReadOnlyDictionary<string, string>? Fields { get; set; }

    /// <summary>
    /// What the part changes of the agent's rights (<see cref="NhAssistantBuilder.UseAgentRightsPolicy"/>).
    /// </summary>
    public IReadOnlyList<string> RightsChanges { get; set; } = [];

    /// <summary>
    /// For the definition of an agent that exists: the technical account it answers to after the import, whose
    /// rights more tools would put to more use; <see langword="null"/> for an agent that answers to none.
    /// </summary>
    public string? TechnicalAccount { get; set; }

    public bool Refused => Outcome == NhAssistantPackagePartOutcomes.Refused;

    /// <summary>
    /// Whether the import writes the part.
    /// </summary>
    public bool Writes => Outcome is NhAssistantPackagePartOutcomes.Created or NhAssistantPackagePartOutcomes.Changed;

    /// <summary>
    /// Whether the part is linked to the package after the import.
    /// </summary>
    public bool Linked => Outcome is NhAssistantPackagePartOutcomes.Created
        or NhAssistantPackagePartOutcomes.Changed
        or NhAssistantPackagePartOutcomes.Unchanged;

    /// <summary>
    /// Refuses the part with the code and field errors of a failed save.
    /// </summary>
    public void Refuse(TaskResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        Outcome = NhAssistantPackagePartOutcomes.Refused;
        var fields = NhAssistantResults.FieldErrorsOf(result);
        foreach (var (field, codes) in fields)
        {
            foreach (var code in codes)
            {
                Add(field, code);
            }
        }

        var failure = NhAssistantResults.CodeOf(result);
        if (failure is not null && (failure != NhAssistantAdminErrorCodes.ValidationFailed || fields.Count == 0))
        {
            Code ??= failure;
        }
    }

    /// <summary>
    /// Refuses the part with one field error.
    /// </summary>
    public void Refuse(string field, string error)
    {
        Outcome = NhAssistantPackagePartOutcomes.Refused;
        Add(field, error);
    }

    /// <summary>
    /// The part as the preview and the import report it; <paramref name="webhookAddress"/> gives a webhook trigger's
    /// full public address on this host when it has one (AO-25).
    /// </summary>
    public NhAssistantAgentPackagePartDto ToDto(Func<string, string?>? webhookAddress = null)
    {
        var webhook = Kind == NhAssistantPackagePartKinds.Trigger
            && ((Row ?? Current) as AssistantAgentTriggerDefinition)?.Source == NhAssistantDataTriggerSources.Webhook;
        return new NhAssistantAgentPackagePartDto(
            AgentId,
            Part,
            Outcome,
            ChangedLocally,
            Code,
            Errors.Count == 0 ? null : Errors.ToDictionary(item => item.Key, item => item.Value.ToArray(), StringComparer.Ordinal),
            LockedFields)
        {
            CandidateVersion = AsCandidate && SavedVersion is { } version ? version : null,
            AsCandidate = AsCandidate && !Refused ? true : null,
            RightsChanges = RightsChanges.Count == 0 ? null : RightsChanges,
            // A new webhook trigger gets a secret of its own on this host, which an administrator fetches
            // (AO-10): the package never carries one.
            WebhookSecretToFetch = Outcome == NhAssistantPackagePartOutcomes.Created
                                   && (Row as AssistantAgentTriggerDefinition)?.Source == NhAssistantDataTriggerSources.Webhook
                ? true
                : null,
            HostOwn = HostOwn && !Refused ? true : null,
            JoinsPackage = JoinsPackage && !Refused ? true : null,
            WebhookAddress = webhook && !Refused ? webhookAddress?.Invoke(Key) : null
        };
    }

    private void Add(string field, string error)
    {
        if (!Errors.TryGetValue(field, out var codes))
        {
            Errors[field] = codes = [];
        }
        if (!codes.Contains(error, StringComparer.Ordinal))
        {
            codes.Add(error);
        }
    }
}
