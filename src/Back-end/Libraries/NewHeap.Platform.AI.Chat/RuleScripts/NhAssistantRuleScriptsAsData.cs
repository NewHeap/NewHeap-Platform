namespace NewHeap.Platform.AI.Chat;

/// <summary>
/// The application's ceiling of rule scripts (<see cref="NhAssistantBuilder.UseRuleScriptsAsData"/>, RB-2,
/// RB-4): which agents may have their rules, and the rules of their skills, written as a script stored as
/// data, which writing tools such a script may call and how many writes one run may make. An administrator
/// chooses per script version which of those writes it may call; every write still gets the decision it
/// gets on its own. Without the ceiling no agent has rule scripts and nothing changes.
/// </summary>
public sealed class NhAssistantRuleScriptCeiling
{
    private readonly Dictionary<string, NhAssistantRuleScriptAgentCeiling> _agents = new(StringComparer.Ordinal);

    internal NhAssistantRuleScriptCeiling()
    {
    }

    /// <summary>The agents in code that may have rule scripts, by id.</summary>
    public IReadOnlyDictionary<string, NhAssistantRuleScriptAgentCeiling> Agents => _agents;

    /// <summary>
    /// The ceiling of every agent created in the administration; <see langword="null"/> when such agents
    /// have no rule scripts.
    /// </summary>
    public NhAssistantRuleScriptAgentCeiling? AgentsCreatedInAdministration { get; internal set; }

    /// <summary>
    /// Whether a version goes live only by another administrator than its author (four eyes, RB-3): the
    /// person who saved a version, also through the agent builder, cannot set it live.
    /// </summary>
    public bool RequireFourEyes { get; internal set; }

    /// <summary>
    /// Whether every path that applies an agent package saves a new or changed rule script as the candidate
    /// instead of live (AO-18, <see cref="NhAssistantRuleScriptCeilingBuilder.ImportAsCandidate"/>): the JSON
    /// import, the import of a folder of files and the promotion of a package-linked shadow variant. The
    /// candidate is saved in the importing administrator's name in the import's own transaction, while the live
    /// version keeps running until an administrator sets the candidate live. Under
    /// <see cref="RequireFourEyes"/> an import already makes a candidate, which another administrator sets live.
    /// </summary>
    public bool ImportAsCandidate { get; internal set; }

    /// <summary>
    /// Whether an agent package's rule scripts arrive as candidates on this host: under
    /// <see cref="ImportAsCandidate"/> or <see cref="RequireFourEyes"/>.
    /// </summary>
    internal bool ImportsAsCandidate => ImportAsCandidate || RequireFourEyes;

    /// <summary>
    /// The ceiling of <paramref name="agentId"/>: its own, otherwise the one of agents created in the
    /// administration when it is such an agent; <see langword="null"/> when it may have no rule scripts.
    /// </summary>
    public NhAssistantRuleScriptAgentCeiling? For(string agentId, bool createdInAdministration)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(agentId);
        if (_agents.TryGetValue(agentId, out var ceiling))
        {
            return ceiling;
        }

        return createdInAdministration ? AgentsCreatedInAdministration : null;
    }

    internal NhAssistantRuleScriptAgentCeiling GetOrAdd(string agentId)
    {
        if (!_agents.TryGetValue(agentId, out var ceiling))
        {
            ceiling = new NhAssistantRuleScriptAgentCeiling();
            _agents.Add(agentId, ceiling);
        }

        return ceiling;
    }
}

/// <summary>
/// What code allows the rule scripts of one agent, and of its skills: the writing tools a version may
/// opt in to, the most writes one run makes and the destructive tools among them that may run in a
/// script at all.
/// </summary>
public sealed class NhAssistantRuleScriptAgentCeiling
{
    private readonly HashSet<string> _writes = new(StringComparer.Ordinal);
    private readonly HashSet<string> _destructive = new(StringComparer.Ordinal);

    internal NhAssistantRuleScriptAgentCeiling()
    {
    }

    /// <summary>
    /// The tools that change something which a version may opt in to, by id or by a prefix ending in <c>.*</c>
    /// (<see cref="NhAssistantRuleScriptAgentCeilingBuilder.AllowWrites"/>); empty for read-only rule scripts, which
    /// only read, raise and resolve alerts, propose and end the run. <see cref="AllowsWrite"/> reads them.
    /// </summary>
    public IReadOnlySet<string> Writes => _writes;

    /// <summary>
    /// Whether a version may opt in to the tool <paramref name="toolId"/>: one of <see cref="Writes"/> is its id or
    /// a prefix ending in <c>.*</c> that selects it, as an agent's tool selectors do. A selector itself is no tool,
    /// so a version never opts in to one.
    /// </summary>
    public bool AllowsWrite(string toolId)
    {
        ArgumentNullException.ThrowIfNull(toolId);
        if (toolId.Length == 0 || toolId.EndsWith(".*", StringComparison.Ordinal))
        {
            return false;
        }

        return _writes.Contains(toolId)
               || _writes.Any(write => write.EndsWith(".*", StringComparison.Ordinal) && toolId.StartsWith(write[..^1], StringComparison.Ordinal));
    }

    /// <summary>
    /// The most calls of writing tools one run of a script makes, whether they run or become proposals;
    /// 0 while <see cref="Writes"/> is empty. At most <see cref="NhAssistantLimitOptions.HardMaxRuleScriptWritesPerRun"/>,
    /// and the host does not start when it is more than the limits of <c>ConfigureLimits</c> allow
    /// (<see cref="NhAssistantLimitOptions.MaxRuleScriptWritesPerRun"/>). A run makes at most the lower of
    /// this and the writes per run of the limits in effect.
    /// </summary>
    public int MaxWritesPerRun { get; internal set; }

    /// <summary>
    /// The destructive tools of <see cref="Writes"/> that may run in a script; another destructive tool is
    /// refused even when a version opts in to it.
    /// </summary>
    public IReadOnlySet<string> Destructive => _destructive;

    /// <summary>
    /// Whether an administrator's switch for the agent and a tool also applies to the writes of the agent's
    /// live rule scripts (AO-2, <see cref="NhAssistantRuleScriptAgentCeilingBuilder.AllowWithoutApproval"/>).
    /// </summary>
    public bool AllowsWithoutApproval { get; internal set; }

    internal void AddWrite(string toolId)
    {
        _writes.Add(toolId);
    }

    internal void AddDestructive(string toolId)
    {
        _destructive.Add(toolId);
    }
}

/// <summary>
/// Configures <see cref="NhAssistantRuleScriptCeiling"/>; see <see cref="NhAssistantBuilder.UseRuleScriptsAsData"/>.
/// </summary>
public sealed class NhAssistantRuleScriptCeilingBuilder
{
    private readonly NhAssistantRuleScriptCeiling _ceiling;

    internal NhAssistantRuleScriptCeilingBuilder(NhAssistantRuleScriptCeiling ceiling)
    {
        _ceiling = ceiling;
    }

    /// <summary>
    /// The agent in code <paramref name="agentId"/> may have rule scripts, for its own rules and those of
    /// its skills; <paramref name="configure"/> names the writes they may opt in to.
    /// </summary>
    public NhAssistantRuleScriptCeilingBuilder ForAgent(
        string agentId,
        Action<NhAssistantRuleScriptAgentCeilingBuilder>? configure = null)
    {
        NhAssistantNames.ValidateSegment(agentId, nameof(agentId));
        var ceiling = _ceiling.GetOrAdd(agentId);
        configure?.Invoke(new NhAssistantRuleScriptAgentCeilingBuilder(ceiling));
        return this;
    }

    /// <summary>
    /// Every agent created in the administration may have rule scripts within one ceiling.
    /// </summary>
    public NhAssistantRuleScriptCeilingBuilder ForAgentsCreatedInAdministration(
        Action<NhAssistantRuleScriptAgentCeilingBuilder>? configure = null)
    {
        var ceiling = _ceiling.AgentsCreatedInAdministration ?? new NhAssistantRuleScriptAgentCeiling();
        configure?.Invoke(new NhAssistantRuleScriptAgentCeilingBuilder(ceiling));
        _ceiling.AgentsCreatedInAdministration = ceiling;
        return this;
    }

    /// <summary>
    /// A version goes live only by another administrator than the person who saved it (four eyes).
    /// </summary>
    public NhAssistantRuleScriptCeilingBuilder RequireFourEyes(bool enabled = true)
    {
        _ceiling.RequireFourEyes = enabled;
        return this;
    }

    /// <summary>
    /// A rule script an agent package brings arrives as the candidate instead of going live (AO-18), on every
    /// path that applies a package: the JSON import, the import of a folder of files and the promotion of a
    /// package-linked shadow variant. A new or changed rule script of an agent, and of each of its skills,
    /// becomes the candidate in the importing administrator's name, in the import's own transaction, and
    /// replaces a candidate that waited, as a save in the administration does; the live version keeps running
    /// until an administrator sets the candidate live, so a switch without approval reads as shadow only then
    /// (<c>scriptChanged</c>). A new agent or skill gets the candidate and no live rule script. The import
    /// preview names such a part (<c>asCandidate</c>). Off by default, so an import sets a changed rule script
    /// live as before; an application without <see cref="RequireFourEyes"/> should turn it on, so code nobody
    /// on the installation reviewed never goes live through an import.
    /// </summary>
    public NhAssistantRuleScriptCeilingBuilder ImportAsCandidate(bool enabled = true)
    {
        _ceiling.ImportAsCandidate = enabled;
        return this;
    }
}

/// <summary>
/// Configures one <see cref="NhAssistantRuleScriptAgentCeiling"/>.
/// </summary>
public sealed class NhAssistantRuleScriptAgentCeilingBuilder
{
    private readonly NhAssistantRuleScriptAgentCeiling _ceiling;

    internal NhAssistantRuleScriptAgentCeilingBuilder(NhAssistantRuleScriptAgentCeiling ceiling)
    {
        _ceiling = ceiling;
    }

    /// <summary>
    /// The writing tools a version may opt in to, by id or by a prefix ending in <c>.*</c> as an agent's tool
    /// selectors take them, such as <c>http.send.*</c> for the send tools of single HTTP connections, whose ids
    /// follow the connections administrators set up. A version's script may call only the tools its administrator
    /// chose, each by its id, and each call still gets its own approval policy, guards and budget: a tool that
    /// needs approval records a proposal, one that does not runs. One write per run unless
    /// <see cref="MaxWritesPerRun"/> says more.
    /// </summary>
    public NhAssistantRuleScriptAgentCeilingBuilder AllowWrites(params string[] toolIds)
    {
        ArgumentNullException.ThrowIfNull(toolIds);
        foreach (var toolId in toolIds)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(toolId);
            _ceiling.AddWrite(toolId);
        }

        if (_ceiling.MaxWritesPerRun == 0 && _ceiling.Writes.Count > 0)
        {
            _ceiling.MaxWritesPerRun = 1;
        }

        return this;
    }

    /// <summary>
    /// The most writes one run of a script makes, from 1 to <see cref="NhAssistantRuleScriptLimits.MaxWritesPerRun"/>
    /// (16), or up to <see cref="NhAssistantLimitOptions.HardMaxRuleScriptWritesPerRun"/> (64) once
    /// <c>ConfigureLimits</c> raised <see cref="NhAssistantLimitOptions.MaxRuleScriptWritesPerRun"/> that far;
    /// more than the limits of <c>ConfigureLimits</c> allow stops the host at startup.
    /// </summary>
    public NhAssistantRuleScriptAgentCeilingBuilder MaxWritesPerRun(int writes)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(writes, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(writes, NhAssistantLimitOptions.HardMaxRuleScriptWritesPerRun);
        _ceiling.MaxWritesPerRun = writes;
        return this;
    }

    /// <summary>
    /// Lets the named destructive tools of <see cref="AllowWrites"/> run in a script. Without it a
    /// destructive tool is refused in every rule script, whatever a version opts in to.
    /// </summary>
    public NhAssistantRuleScriptAgentCeilingBuilder AllowDestructive(params string[] toolIds)
    {
        ArgumentNullException.ThrowIfNull(toolIds);
        foreach (var toolId in toolIds)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(toolId);
            _ceiling.AddDestructive(toolId);
        }

        return this;
    }

    /// <summary>
    /// Lets an administrator's switch for the agent and a tool (<c>INhAssistantWithoutApprovalSwitches</c>)
    /// also apply to the writes of the agent's live rule scripts (AO-2): a write the version opted in to
    /// (<see cref="AllowWrites"/>) that needs approval then runs without a proposal while the switch is live,
    /// after it counted toward the writes per run and passed every check its proposal would meet. The switch
    /// remembers the agent's live rule scripts when it goes live; a new live version makes it read as shadow
    /// (<c>scriptChanged</c>) until an administrator puts it live again. Shadow runs and dry runs stay
    /// without effects; a dry run reports such a write as <c>would-run-without-approval</c>. Without it a
    /// rule script's write that needs approval always becomes a proposal, as before.
    /// </summary>
    public NhAssistantRuleScriptAgentCeilingBuilder AllowWithoutApproval(bool enabled = true)
    {
        _ceiling.AllowsWithoutApproval = enabled;
        return this;
    }
}

/// <summary>
/// The bounds of rule scripts.
/// </summary>
public static class NhAssistantRuleScriptLimits
{
    /// <summary>
    /// The longest script a version stores by default: the default of
    /// <see cref="NhAssistantLimitOptions.MaxScriptLength"/>, which <c>ConfigureLimits</c> may raise up to
    /// <see cref="NhAssistantLimitOptions.HardMaxScriptLength"/>.
    /// </summary>
    public const int MaxScriptLength = NhAssistantLimitOptions.DefaultMaxScriptLength;

    /// <summary>
    /// The most writes one run of a script may make under any ceiling by default: the default of
    /// <see cref="NhAssistantLimitOptions.MaxRuleScriptWritesPerRun"/>, which <c>ConfigureLimits</c> may
    /// raise up to <see cref="NhAssistantLimitOptions.HardMaxRuleScriptWritesPerRun"/>.
    /// </summary>
    public const int MaxWritesPerRun = NhAssistantLimitOptions.DefaultMaxRuleScriptWritesPerRun;

    /// <summary>
    /// The most writing tools one version opts in to. It does not follow the writes per run: a run may call
    /// one tool more than once, and the ids of the tools must fit the stored list of the version.
    /// </summary>
    public const int MaxWritesPerVersion = 32;

    /// <summary>The longest reason of a version or a change.</summary>
    public const int MaxReasonLength = 500;

    /// <summary>
    /// The most subjects one dry run runs on by default: the default of
    /// <see cref="NhAssistantLimitOptions.MaxDryRunSubjects"/>, which <c>ConfigureLimits</c> may raise up to
    /// <see cref="NhAssistantLimitOptions.HardMaxDryRunSubjects"/>.
    /// </summary>
    public const int MaxDryRunSubjects = NhAssistantLimitOptions.DefaultMaxDryRunSubjects;

    /// <summary>
    /// The shadow runs of one candidate the store keeps, the newest, by default: the default of
    /// <see cref="NhAssistantLimitOptions.MaxShadowRunsKept"/>, which <c>ConfigureLimits</c> may raise up to
    /// <see cref="NhAssistantLimitOptions.HardMaxShadowRunsKept"/>.
    /// </summary>
    public const int MaxShadowRunsKept = NhAssistantLimitOptions.DefaultMaxShadowRunsKept;

    /// <summary>The largest record of one dry run or shadow run, in characters of JSON.</summary>
    public const int MaxRecordCharacters = 200_000;
}

/// <summary>
/// The statuses of a rule script version (RB-2), as data skills have them.
/// </summary>
public static class NhAssistantRuleScriptStatuses
{
    /// <summary>The version in effect: the rule turns of its agent or skill run it instead of a code rule.</summary>
    public const string Live = "live";

    /// <summary>
    /// A version that waits to go live; it runs in shadow next to the live rules when an administrator
    /// tries it in shadow, and records what it would do without effects.
    /// </summary>
    public const string Candidate = "candidate";

    /// <summary>An earlier live version, kept as history.</summary>
    public const string Superseded = "superseded";

    /// <summary>A candidate that was discarded or replaced by a newer one, kept as history.</summary>
    public const string Discarded = "discarded";
}

/// <summary>
/// Who wrote a rule script version (RB-8): a person in the administration, or the agent builder acting for
/// that person.
/// </summary>
/// <param name="ActorId">The person: their actor id, at most 256 characters.</param>
public sealed record NhAssistantRuleScriptAuthor(string ActorId)
{
    /// <summary>
    /// The agent that acted for the person, such as the agent builder; <see langword="null"/> when the
    /// person acted in the administration themselves.
    /// </summary>
    public string? AgentId { get; init; }
}
