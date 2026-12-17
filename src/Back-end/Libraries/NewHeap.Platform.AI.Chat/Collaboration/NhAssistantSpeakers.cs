using NewHeap.Platform.AI.Chat.Entities;

namespace NewHeap.Platform.AI.Chat.Collaboration;

/// <summary>
/// The names the model sees in a shared conversation. Names are normalized, so they cannot imitate
/// the <c>[name]</c> speaker marker, and are distinct per person.
/// </summary>
internal sealed class NhAssistantSpeakers
{
    private readonly Dictionary<string, string> _names;
    private readonly HashSet<string> _used;
    private readonly Dictionary<string, string> _externals = new(StringComparer.Ordinal);
    private readonly bool _dutch;
    private string? _currentExternal;

    private NhAssistantSpeakers(
        Dictionary<string, string> names,
        HashSet<string> used,
        IReadOnlyList<string> people,
        string ownerActorId,
        string currentActorId,
        bool dutch)
    {
        _names = names;
        _used = used;
        People = people;
        OwnerActorId = ownerActorId;
        CurrentActorId = currentActorId;
        _dutch = dutch;
    }

    public string OwnerActorId { get; }

    public string CurrentActorId { get; }

    /// <summary>
    /// The owner followed by the participants, in joining order.
    /// </summary>
    public IReadOnlyList<string> People { get; }

    /// <summary>
    /// The writer of the latest message: the external author of the turn
    /// (<see cref="UseExternalAuthor"/>), otherwise the person whose turn it is.
    /// </summary>
    public string CurrentName => _currentExternal is { } key ? _externals[key] : NameOf(CurrentActorId);

    public static NhAssistantSpeakers Create(
        AssistantConversation conversation,
        IReadOnlyList<AssistantConversationParticipant> participants,
        string currentActorId,
        string language)
    {
        ArgumentNullException.ThrowIfNull(conversation);
        ArgumentNullException.ThrowIfNull(participants);
        var dutch = language.StartsWith("nl", StringComparison.OrdinalIgnoreCase);
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var people = new List<string>(participants.Count + 1);

        Add(conversation.OwnerActorId, conversation.OwnerDisplayName, dutch ? "Eigenaar" : "Owner");
        var number = 1;
        foreach (var participant in participants)
        {
            Add(participant.ActorId, participant.DisplayName, (dutch ? "Deelnemer " : "Participant ") + number);
            number++;
        }
        return new NhAssistantSpeakers(names, used, people, conversation.OwnerActorId, currentActorId, dutch);

        void Add(string actorId, string? displayName, string fallback)
        {
            if (names.ContainsKey(actorId))
            {
                return;
            }
            var name = NhAssistantParticipantNames.Normalize(displayName);
            if (name.Length == 0)
            {
                name = fallback;
            }
            var distinct = name;
            var suffix = 2;
            while (!used.Add(distinct))
            {
                distinct = $"{name} ({suffix++})";
            }
            names[actorId] = distinct;
            people.Add(distinct);
        }
    }

    /// <summary>
    /// The author id of a message a trigger wrote into an agent thread.
    /// </summary>
    public const string TriggerActorPrefix = "trigger:";

    /// <summary>
    /// The author of an agent message that a rule run wrote without a model.
    /// </summary>
    public const string RuleActorPrefix = "rule:";

    /// <summary>
    /// The author of a message the application posted into the conversation.
    /// </summary>
    public const string ApplicationActorId = "application";

    /// <summary>
    /// Whether the model reads the conversation's markers in Dutch.
    /// </summary>
    public bool Dutch => _dutch;

    /// <summary>
    /// The name of a person; people who left the conversation get a neutral label, and messages of a
    /// trigger are marked as events.
    /// </summary>
    public string NameOf(string actorId)
    {
        if (actorId.StartsWith(TriggerActorPrefix, StringComparison.Ordinal))
        {
            return _dutch ? "Gebeurtenis" : "Event";
        }

        return _names.TryGetValue(actorId, out var name)
            ? name
            : _dutch ? "Voormalige deelnemer" : "Former participant";
    }

    /// <summary>
    /// The person of the conversation whose distinct name is <paramref name="name"/>, ignoring case;
    /// <see langword="null"/> for a name no current person has.
    /// </summary>
    public string? ActorOf(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var trimmed = name.Trim();
        foreach (var (actorId, distinct) in _names)
        {
            if (string.Equals(distinct, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return actorId;
            }
        }

        return null;
    }

    /// <summary>
    /// Prefixes a user message with its writer's name.
    /// </summary>
    public string Mark(string actorId, string text)
    {
        return "[" + NameOf(actorId) + "] " + text;
    }

    /// <summary>
    /// The name of an author the application does not know (EC-6), who wrote through
    /// <paramref name="channel"/> as <paramref name="externalId"/>: the stored name, distinct from the
    /// people's names and from other external authors, so nobody reads as someone else.
    /// </summary>
    public string NameOfExternal(string? channel, string? externalId, string? storedName)
    {
        var key = (channel ?? string.Empty) + "\n" + (externalId ?? string.Empty);
        if (_externals.TryGetValue(key, out var known))
        {
            return known;
        }

        var name = NhAssistantParticipantNames.Normalize(storedName);
        if (name.Length == 0)
        {
            name = _dutch ? "Gast" : "Guest";
        }
        var distinct = name;
        var suffix = 2;
        while (!_used.Add(distinct))
        {
            distinct = $"{name} ({suffix++})";
        }

        _externals[key] = distinct;
        return distinct;
    }

    /// <summary>
    /// Prefixes a message of an external author with the author's name.
    /// </summary>
    public string MarkExternal(string? channel, string? externalId, string? storedName, string text)
    {
        return "[" + NameOfExternal(channel, externalId, storedName) + "] " + text;
    }

    /// <summary>
    /// Makes the external author the writer of the latest message, for a turn such an author started.
    /// </summary>
    public void UseExternalAuthor(string channel, string externalId, string storedName)
    {
        NameOfExternal(channel, externalId, storedName);
        _currentExternal = channel + "\n" + externalId;
    }
}
