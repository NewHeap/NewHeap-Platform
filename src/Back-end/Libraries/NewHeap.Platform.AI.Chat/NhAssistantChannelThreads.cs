using System.Text.RegularExpressions;
using NewHeap.Platform.AI.Chat.Collaboration;

namespace NewHeap.Platform.AI.Chat;

/// <summary>
/// Names the agent threads the application's own channels reach through <c>INhAssistantConversationTurns</c>
/// (<see cref="NhAssistantBuilder.UseChannelThreads"/>): the agents, the subject types of their threads and the
/// channels. A conversation in a channel that many people read, such as one reply chain of a team channel, is
/// the agent's thread on a subject the application defines; the subject's access resolver decides who reads
/// it, who types in it and who decides its proposals, as for every agent thread. Without
/// <see cref="NhAssistantBuilder.UseChannelThreads"/> the service serves chats only.
/// </summary>
public sealed partial class NhAssistantChannelThreadsBuilder
{
    private readonly NhAssistantChannelThreadOptions _options;

    internal NhAssistantChannelThreadsBuilder(NhAssistantChannelThreadOptions options)
    {
        _options = options;
    }

    /// <summary>
    /// Lets channels reach the threads of <paramref name="agentId"/>. The agent keeps threads: it is configured
    /// with <c>ConfigureAgent</c>, is not chat-only and does not use <c>DelegateFromInitiator</c>, because a
    /// channel turn never lends the rights of whoever happened to write; the host refuses to start otherwise.
    /// <paramref name="configure"/> lets authors the application does not know write
    /// (<see cref="NhAssistantChannelThreadAgentBuilder.AllowExternalAuthors"/>) and keeps messages that do not
    /// address the agent as context (<see cref="NhAssistantChannelThreadAgentBuilder.AllowContextMessages"/>).
    /// </summary>
    public NhAssistantChannelThreadsBuilder ForAgent(string agentId, Action<NhAssistantChannelThreadAgentBuilder>? configure = null)
    {
        NhAssistantNames.ValidateSegment(agentId, nameof(agentId));
        if (!_options.Agents.TryGetValue(agentId, out var agent))
        {
            agent = new NhAssistantChannelThreadAgentOptions(agentId);
            _options.Agents[agentId] = agent;
        }

        configure?.Invoke(new NhAssistantChannelThreadAgentBuilder(agent));
        return this;
    }

    /// <summary>
    /// The subject types whose threads channels reach, such as one subject type per reply chain of a team
    /// channel. Each type needs a subject access resolver (<c>AddSubjectType</c>), and the agents of
    /// <see cref="ForAgent"/> work on at least one of them; the host refuses to start otherwise.
    /// </summary>
    public NhAssistantChannelThreadsBuilder ForSubjectTypes(params string[] subjectTypes)
    {
        ArgumentNullException.ThrowIfNull(subjectTypes);
        foreach (var subjectType in subjectTypes)
        {
            if (!NhAiSubjectRef.IsValidType(subjectType) || NhAiSubjectRef.IsReservedType(subjectType))
            {
                throw new ArgumentException(
                    $"'{subjectType}' is not a subject type of the application: a dash-case type of at most {NhAiSubjectRef.MaxTypeLength} characters outside the platform's '{NhAiSubjectRef.ReservedTypePrefix}' prefix.",
                    nameof(subjectTypes));
            }

            _options.SubjectTypes.Add(subjectType);
        }

        return this;
    }

    /// <summary>
    /// A channel of the application that reaches the threads, such as <c>team-channel</c>, with the name people
    /// see, such as <c>Team channel</c>: <see cref="NhAssistantChannels.MaxLength"/> characters of dash-case at
    /// most, as <c>NhAssistantConversationTurnOptions.Channel</c> names it, and a name of at most
    /// <see cref="NhAssistantChannels.MaxDisplayNameLength"/> characters. The conversation and thread DTOs carry
    /// the name with every message that came through the channel, also in people's chats, so the client shows
    /// where a message came from. Naming a channel again replaces its name.
    /// </summary>
    public NhAssistantChannelThreadsBuilder Channel(string channel, string displayName)
    {
        if (!NhAssistantChannels.IsValid(channel))
        {
            throw new ArgumentException(
                $"A channel is a dash-case code of at most {NhAssistantChannels.MaxLength} characters, such as team-channel.",
                nameof(channel));
        }
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        var name = displayName.Trim();
        if (name.Length > NhAssistantChannels.MaxDisplayNameLength)
        {
            throw new ArgumentOutOfRangeException(
                nameof(displayName),
                $"A channel's name has at most {NhAssistantChannels.MaxDisplayNameLength} characters.");
        }

        _options.Channels[channel] = name;
        return this;
    }
}

/// <summary>
/// What channels may do in the threads of one agent of <see cref="NhAssistantChannelThreadsBuilder.ForAgent"/>.
/// </summary>
public sealed class NhAssistantChannelThreadAgentBuilder
{
    private readonly NhAssistantChannelThreadAgentOptions _options;

    internal NhAssistantChannelThreadAgentBuilder(NhAssistantChannelThreadAgentOptions options)
    {
        _options = options;
    }

    /// <summary>
    /// Lets people the application does not know write in the agent's channel threads as an
    /// <c>NhAssistantExternalAuthor</c>: the application vouches that its channel delivered the message, which is
    /// never a sign-in. Such a turn has no person: nothing is delegated and no person's budget applies; the
    /// agent's budget and <paramref name="limits"/> do: at most <see cref="NhAssistantChannelLimits.PerThreadPerDay"/>
    /// turns of external authors per thread and UTC day, each message at most
    /// <see cref="NhAssistantChannelLimits.MaxMessageChars"/> characters. An external author neither decides nor
    /// answers anything.
    /// </summary>
    public NhAssistantChannelThreadAgentBuilder AllowExternalAuthors(NhAssistantChannelLimits limits)
    {
        ArgumentNullException.ThrowIfNull(limits);
        limits.Validate();
        _options.ExternalAuthors = limits;
        return this;
    }

    /// <summary>
    /// Keeps messages that reach the agent's channel threads without addressing the agent as context
    /// (<c>INhAssistantConversationTurns.PostContextAsync</c>): they start no turn, the thread's history shows
    /// them, and the model reads them as <c>[name] text</c> within the history limits. At most
    /// <see cref="NhAssistantChannelLimits.PerThreadPerDay"/> context messages per thread and UTC day, each at
    /// most <see cref="NhAssistantChannelLimits.MaxMessageChars"/> characters. Whether the agent joins in is
    /// decided by the application's own event and the agent's trigger rules (<c>AddTrigger</c>).
    /// </summary>
    public NhAssistantChannelThreadAgentBuilder AllowContextMessages(NhAssistantChannelLimits limits)
    {
        ArgumentNullException.ThrowIfNull(limits);
        limits.Validate();
        _options.ContextMessages = limits;
        return this;
    }
}

/// <summary>
/// The limits of what channels write in one agent thread.
/// </summary>
/// <param name="PerThreadPerDay">How many messages of the kind one thread takes per UTC day, from 1 to
/// <see cref="MaxPerThreadPerDay"/>; the next is refused with <c>assistant-channel-limit-reached</c>.</param>
/// <param name="MaxMessageChars">The longest message, from 1 to <see cref="NhAssistantLimits.MaxMessageChars"/>
/// of the assistant's limits; a longer one is refused with <c>assistant-message-too-long</c>.</param>
public sealed record NhAssistantChannelLimits(int PerThreadPerDay, int MaxMessageChars)
{
    /// <summary>
    /// The most messages of one kind a thread takes per day.
    /// </summary>
    public const int MaxPerThreadPerDay = 10_000;

    internal void Validate()
    {
        if (PerThreadPerDay is < 1 or > MaxPerThreadPerDay)
        {
            throw new ArgumentOutOfRangeException(
                nameof(PerThreadPerDay),
                PerThreadPerDay,
                $"A thread takes from 1 to {MaxPerThreadPerDay} messages of one kind per day.");
        }
        if (MaxMessageChars < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxMessageChars), MaxMessageChars, "A message takes at least one character.");
        }
    }
}

/// <summary>
/// Someone the application does not know who writes in a channel thread, such as a guest in a team channel,
/// as the application's channel delivered them. The application vouches that the message came through its
/// channel; it is never a sign-in. The message keeps the author: no actor id, but the channel, the external id
/// and the name, also when the same external id is later linked to a person.
/// </summary>
/// <param name="Channel">The application's channel, as <c>NhAssistantConversationTurnOptions.Channel</c>
/// names it.</param>
/// <param name="ExternalId">The channel's id of the author, at most <see cref="MaxExternalIdLength"/>
/// characters without control characters.</param>
/// <param name="DisplayName">The author's name as the channel shows it, at most
/// <see cref="MaxDisplayNameLength"/> characters after normalization; the model reads the author's messages as
/// <c>[name] text</c>.</param>
public sealed record NhAssistantExternalAuthor(string Channel, string ExternalId, string DisplayName)
{
    /// <summary>
    /// The longest external id.
    /// </summary>
    public const int MaxExternalIdLength = 256;

    /// <summary>
    /// The longest name.
    /// </summary>
    public const int MaxDisplayNameLength = NhAssistantParticipantNames.MaxLength;

    /// <summary>
    /// The tenant of the application's binding of the channel, as the context resolver gives it to the
    /// people of that tenant: the thread must be stored under it. <see langword="null"/> only in a host
    /// without tenants.
    /// </summary>
    public string? TenantId { get; init; }

    /// <summary>
    /// Throws <see cref="ArgumentException"/> for an author the application cannot vouch for: an invalid
    /// channel, an empty or overlong external id, one with control characters, or a name without text.
    /// </summary>
    internal void Validate(string parameterName)
    {
        if (!NhAssistantChannels.IsValid(Channel))
        {
            throw new ArgumentException(
                $"An external author's channel is a dash-case code of at most {NhAssistantChannels.MaxLength} characters.",
                parameterName);
        }
        if (string.IsNullOrWhiteSpace(ExternalId)
            || ExternalId.Length > MaxExternalIdLength
            || ExternalId.Any(char.IsControl))
        {
            throw new ArgumentException(
                $"An external author's id has 1 to {MaxExternalIdLength} characters without control characters.",
                parameterName);
        }
        if (NhAssistantParticipantNames.Normalize(DisplayName).Length == 0)
        {
            throw new ArgumentException("An external author has a name.", parameterName);
        }
    }

    /// <summary>
    /// The name as messages keep it: normalized, so it cannot imitate the <c>[name]</c> marker, and bounded.
    /// </summary>
    internal string StoredName => NhAssistantParticipantNames.Normalize(DisplayName);
}

/// <summary>
/// The application's channel codes, as <c>NhAssistantConversationTurnOptions.Channel</c> and
/// <see cref="NhAssistantChannelThreadsBuilder.Channel"/> name them.
/// </summary>
public static partial class NhAssistantChannels
{
    /// <summary>
    /// The most characters of a channel code, as messages and audit events keep it.
    /// </summary>
    public const int MaxLength = 50;

    /// <summary>
    /// The most characters of a channel's name.
    /// </summary>
    public const int MaxDisplayNameLength = 60;

    /// <summary>
    /// Whether <paramref name="channel"/> is a dash-case code of at most <see cref="MaxLength"/> characters,
    /// such as <c>team-channel</c>.
    /// </summary>
    public static bool IsValid(string? channel)
    {
        return !string.IsNullOrEmpty(channel)
            && channel.Length <= MaxLength
            && ChannelPattern().IsMatch(channel);
    }

    [GeneratedRegex("^[a-z][a-z0-9]*(-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex ChannelPattern();
}

/// <summary>
/// What <see cref="NhAssistantBuilder.UseChannelThreads"/> named.
/// </summary>
internal sealed class NhAssistantChannelThreadOptions
{
    public Dictionary<string, NhAssistantChannelThreadAgentOptions> Agents { get; } = new(StringComparer.Ordinal);

    public HashSet<string> SubjectTypes { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// The channels that reach the threads, with the names people see.
    /// </summary>
    public Dictionary<string, string> Channels { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// The agent's channel settings when channels reach its threads on <paramref name="subjectType"/>
    /// through <paramref name="channel"/>; <see langword="null"/> otherwise.
    /// </summary>
    public NhAssistantChannelThreadAgentOptions? Serving(string agentId, string subjectType, string channel)
    {
        return Agents.TryGetValue(agentId, out var agent)
            && SubjectTypes.Contains(subjectType)
            && Channels.ContainsKey(channel)
                ? agent
                : null;
    }

    /// <summary>
    /// The agent's channel settings when channels reach its threads on <paramref name="subjectType"/>, through
    /// any channel; <see langword="null"/> otherwise.
    /// </summary>
    public NhAssistantChannelThreadAgentOptions? Serving(string agentId, string subjectType)
    {
        return Agents.TryGetValue(agentId, out var agent) && SubjectTypes.Contains(subjectType)
            ? agent
            : null;
    }

    /// <summary>
    /// Fails start-up when the channel threads do not fit together (EC-2): every named agent keeps threads,
    /// so it is configured with <c>ConfigureAgent</c> and is neither chat-only nor a shadow variant, and it
    /// never delegates its initiator's rights, because a channel turn must never lend the rights of whoever
    /// happened to write; every subject type has an access resolver and every agent works on one of them;
    /// and at least one agent, subject type and channel is named.
    /// </summary>
    public void Validate(
        IReadOnlyDictionary<string, NhAssistantAgentRunOptions> codeAgentRuns,
        Func<string, bool> isKnownSubjectType)
    {
        ArgumentNullException.ThrowIfNull(codeAgentRuns);
        ArgumentNullException.ThrowIfNull(isKnownSubjectType);
        if (Agents.Count == 0 || SubjectTypes.Count == 0 || Channels.Count == 0)
        {
            throw new InvalidOperationException(
                "UseChannelThreads names no agent, subject type or channel. Name them with ForAgent, ForSubjectTypes and Channel.");
        }

        foreach (var subjectType in SubjectTypes.Where(type => !isKnownSubjectType(type)))
        {
            throw new InvalidOperationException(
                $"UseChannelThreads names subject type '{subjectType}', which has no subject access resolver. Register one with AddSubjectType.");
        }

        foreach (var agentId in Agents.Keys)
        {
            if (!codeAgentRuns.TryGetValue(agentId, out var runOptions))
            {
                throw new InvalidOperationException(
                    $"UseChannelThreads names agent '{agentId}', which keeps no threads. Configure its runs with ConfigureAgent.");
            }
            if (runOptions.ChatOnly)
            {
                throw new InvalidOperationException(
                    $"UseChannelThreads names agent '{agentId}', which works in people's chats only (ChatOnly) and keeps no threads.");
            }
            if (runOptions.DelegateFromInitiator)
            {
                throw new InvalidOperationException(
                    $"UseChannelThreads names agent '{agentId}', which uses DelegateFromInitiator. A channel turn never lends the rights of whoever happened to write; let the agent work with its own rights.");
            }
            if (runOptions.ShadowOfAgentId is not null)
            {
                throw new InvalidOperationException(
                    $"UseChannelThreads names agent '{agentId}', a shadow variant whose threads only administrators see.");
            }
            if (!SubjectTypes.Any(runOptions.WorksOn.Covers))
            {
                throw new InvalidOperationException(
                    $"UseChannelThreads names agent '{agentId}', which works on none of its subject types ({string.Join(", ", SubjectTypes.Order(StringComparer.Ordinal))}).");
            }
        }
    }

    /// <summary>
    /// The name people see of <paramref name="channel"/>, or <see langword="null"/> for a channel the
    /// application did not name.
    /// </summary>
    public string? NameOf(string? channel)
    {
        return channel is not null && Channels.TryGetValue(channel, out var name) ? name : null;
    }
}

internal sealed class NhAssistantChannelThreadAgentOptions(string agentId)
{
    public string AgentId { get; } = agentId;

    public NhAssistantChannelLimits? ExternalAuthors { get; set; }

    public NhAssistantChannelLimits? ContextMessages { get; set; }
}
