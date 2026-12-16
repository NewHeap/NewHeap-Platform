using System.Text.Json;
using System.Text.RegularExpressions;

namespace NewHeap.Platform.AI.Chat;

/// <summary>
/// The application's ceiling of webhook triggers defined as data (<see cref="NhAssistantBuilder.UseWebhookTriggersAsData"/>,
/// AO-10): which agents may get a data trigger with the source <c>webhook</c>, and the limits every call of
/// such a trigger meets. A call is signed as a call of a webhook trigger in code is; the platform generates
/// the secret, gives it out once and keeps the previous secret valid for <see cref="PreviousSecretValidFor"/>
/// after a rotation. Without the ceiling no data trigger has the webhook source and nothing changes.
/// </summary>
public sealed class NhAssistantWebhookTriggerCeiling
{
    /// <summary>The largest body of one call by default, in bytes: that of a webhook trigger in code.</summary>
    public const int DefaultMaxBodyBytes = 65_536;

    /// <summary>The smallest largest body an application may set, in bytes.</summary>
    public const int MinMaxBodyBytes = 1_024;

    /// <summary>The largest body an application may allow, in bytes.</summary>
    public const int HardMaxBodyBytes = 262_144;

    /// <summary>The most verified calls of one trigger per minute by default.</summary>
    public const int DefaultMaxCallsPerMinute = 60;

    /// <summary>The most verified calls of one trigger per minute an application may allow.</summary>
    public const int HardMaxCallsPerMinute = 6_000;

    private readonly HashSet<string> _agents = new(StringComparer.Ordinal);

    internal NhAssistantWebhookTriggerCeiling()
    {
    }

    /// <summary>
    /// How far the timestamp of a call may be off the host's clock by default: five minutes, as for a
    /// webhook trigger in code.
    /// </summary>
    public static TimeSpan DefaultAllowedClockSkew { get; } = TimeSpan.FromMinutes(5);

    /// <summary>The smallest allowed clock skew an application may set.</summary>
    public static TimeSpan MinAllowedClockSkew { get; } = TimeSpan.FromSeconds(30);

    /// <summary>The largest allowed clock skew an application may set.</summary>
    public static TimeSpan MaxAllowedClockSkew { get; } = TimeSpan.FromMinutes(15);

    /// <summary>How long the previous secret still verifies calls after a rotation by default.</summary>
    public static TimeSpan DefaultPreviousSecretValidFor { get; } = TimeSpan.FromHours(24);

    /// <summary>The longest an application may keep the previous secret valid after a rotation.</summary>
    public static TimeSpan MaxPreviousSecretValidFor { get; } = TimeSpan.FromDays(7);

    /// <summary>The agents in code that may get webhook triggers as data, by id.</summary>
    public IReadOnlySet<string> Agents => _agents;

    /// <summary>Whether every agent created in the administration may get webhook triggers as data.</summary>
    public bool AgentsCreatedInAdministration { get; internal set; }

    /// <summary>
    /// The largest body of one call in bytes; a larger call is refused with
    /// <see cref="NhAssistantErrorCodes.WebhookPayloadTooLarge"/>. The body also reaches rules as the
    /// payload of the event, so its JSON must fit the payload of the limits in effect
    /// (<see cref="NhAssistantLimitOptions.MaxInputPayloadCharacters"/>) as well.
    /// </summary>
    public int MaxBodyBytes { get; internal set; } = DefaultMaxBodyBytes;

    /// <summary>
    /// The most verified calls of one trigger per minute, counted over every host that shares the
    /// database; a call beyond it is refused with <see cref="NhAssistantErrorCodes.WebhookRateLimited"/>.
    /// </summary>
    public int MaxCallsPerMinute { get; internal set; } = DefaultMaxCallsPerMinute;

    /// <summary>
    /// How far the timestamp of a call may be off the host's clock; a call further off is refused with
    /// <see cref="NhAssistantErrorCodes.WebhookTimestampInvalid"/>.
    /// </summary>
    public TimeSpan AllowedClockSkew { get; internal set; } = DefaultAllowedClockSkew;

    /// <summary>
    /// How long the previous secret still verifies calls after a rotation, on the application's clock;
    /// zero lets it stop at once.
    /// </summary>
    public TimeSpan PreviousSecretValidFor { get; internal set; } = DefaultPreviousSecretValidFor;

    /// <summary>
    /// How long a verified delivery is kept: as long as a repeat of it could pass the timestamp check,
    /// and at least the minute its calls count against the limit.
    /// </summary>
    internal TimeSpan DeliveryRetention => (AllowedClockSkew + AllowedClockSkew > TimeSpan.FromMinutes(1)
            ? AllowedClockSkew + AllowedClockSkew
            : TimeSpan.FromMinutes(1))
        + TimeSpan.FromMinutes(1);

    /// <summary>
    /// Whether <paramref name="agentId"/> may get webhook triggers as data: an agent in code named with
    /// <see cref="NhAssistantWebhookTriggerCeilingBuilder.ForAgent"/>, or an agent created in the
    /// administration when <see cref="AgentsCreatedInAdministration"/> allows them.
    /// </summary>
    public bool Allows(string agentId, bool createdInAdministration)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(agentId);
        return _agents.Contains(agentId) || (createdInAdministration && AgentsCreatedInAdministration);
    }

    internal void AddAgent(string agentId)
    {
        _agents.Add(agentId);
    }
}

/// <summary>
/// Configures <see cref="NhAssistantWebhookTriggerCeiling"/>; see <see cref="NhAssistantBuilder.UseWebhookTriggersAsData"/>.
/// </summary>
public sealed class NhAssistantWebhookTriggerCeilingBuilder
{
    private readonly NhAssistantWebhookTriggerCeiling _ceiling;

    internal NhAssistantWebhookTriggerCeilingBuilder(NhAssistantWebhookTriggerCeiling ceiling)
    {
        _ceiling = ceiling;
    }

    /// <summary>
    /// The agent in code <paramref name="agentId"/> may get webhook triggers as data. Startup fails when
    /// the agent is not configured with <c>ConfigureAgent</c> or is chat-only.
    /// </summary>
    public NhAssistantWebhookTriggerCeilingBuilder ForAgent(string agentId)
    {
        NhAssistantNames.ValidateSegment(agentId, nameof(agentId));
        _ceiling.AddAgent(agentId);
        return this;
    }

    /// <summary>
    /// Every agent created in the administration may get webhook triggers as data.
    /// </summary>
    public NhAssistantWebhookTriggerCeilingBuilder ForAgentsCreatedInAdministration()
    {
        _ceiling.AgentsCreatedInAdministration = true;
        return this;
    }

    /// <summary>
    /// The largest body of one call, from <see cref="NhAssistantWebhookTriggerCeiling.MinMaxBodyBytes"/> to
    /// <see cref="NhAssistantWebhookTriggerCeiling.HardMaxBodyBytes"/> bytes; 65,536 by default.
    /// </summary>
    public NhAssistantWebhookTriggerCeilingBuilder MaxBodyBytes(int bytes)
    {
        if (bytes is < NhAssistantWebhookTriggerCeiling.MinMaxBodyBytes or > NhAssistantWebhookTriggerCeiling.HardMaxBodyBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(bytes));
        }

        _ceiling.MaxBodyBytes = bytes;
        return this;
    }

    /// <summary>
    /// The most verified calls of one trigger per minute, from 1 to
    /// <see cref="NhAssistantWebhookTriggerCeiling.HardMaxCallsPerMinute"/>; 60 by default.
    /// </summary>
    public NhAssistantWebhookTriggerCeilingBuilder MaxCallsPerMinute(int calls)
    {
        if (calls is < 1 or > NhAssistantWebhookTriggerCeiling.HardMaxCallsPerMinute)
        {
            throw new ArgumentOutOfRangeException(nameof(calls));
        }

        _ceiling.MaxCallsPerMinute = calls;
        return this;
    }

    /// <summary>
    /// How far the timestamp of a call may be off the host's clock, from 30 seconds to 15 minutes; five
    /// minutes by default.
    /// </summary>
    public NhAssistantWebhookTriggerCeilingBuilder AllowedClockSkew(TimeSpan skew)
    {
        if (skew < NhAssistantWebhookTriggerCeiling.MinAllowedClockSkew || skew > NhAssistantWebhookTriggerCeiling.MaxAllowedClockSkew)
        {
            throw new ArgumentOutOfRangeException(nameof(skew));
        }

        _ceiling.AllowedClockSkew = skew;
        return this;
    }

    /// <summary>
    /// How long the previous secret still verifies calls after a rotation, from zero to seven days; 24
    /// hours by default.
    /// </summary>
    public NhAssistantWebhookTriggerCeilingBuilder PreviousSecretValidFor(TimeSpan period)
    {
        if (period < TimeSpan.Zero || period > NhAssistantWebhookTriggerCeiling.MaxPreviousSecretValidFor)
        {
            throw new ArgumentOutOfRangeException(nameof(period));
        }

        _ceiling.PreviousSecretValidFor = period;
        return this;
    }
}

/// <summary>
/// The field of a webhook payload that names the subject of a webhook trigger defined as data: property
/// names joined by dots, such as <c>project.id</c>, each of letters, digits, <c>_</c> and <c>-</c>. The
/// field holds a string or an integer; anything else, or a value that is no subject id, names no subject.
/// </summary>
public static partial class NhAssistantWebhookSubjectFields
{
    /// <summary>The longest path, in characters.</summary>
    public const int MaxLength = 200;

    /// <summary>The most property names of one path.</summary>
    public const int MaxSegments = 8;

    /// <summary>Whether <paramref name="path"/> is a valid path.</summary>
    public static bool IsValid(string? path)
    {
        if (string.IsNullOrEmpty(path) || path.Length > MaxLength)
        {
            return false;
        }

        var segments = path.Split('.');
        return segments.Length <= MaxSegments && segments.All(segment => SegmentPattern().IsMatch(segment));
    }

    /// <summary>
    /// The subject id the field at <paramref name="path"/> of <paramref name="body"/> holds, or
    /// <see langword="null"/> when the field is missing or holds no subject id.
    /// </summary>
    public static string? Read(JsonElement body, string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var current = body;
        foreach (var segment in path.Split('.'))
        {
            if (current.ValueKind != JsonValueKind.Object || !current.TryGetProperty(segment, out current))
            {
                return null;
            }
        }

        var id = current.ValueKind switch
        {
            JsonValueKind.String => current.GetString(),
            JsonValueKind.Number when current.TryGetInt64(out var number) => number.ToString(System.Globalization.CultureInfo.InvariantCulture),
            _ => null
        };
        return string.IsNullOrWhiteSpace(id) || id.Length > NhAiSubjectRef.MaxIdLength || id.Trim() != id
            ? null
            : id;
    }

    [GeneratedRegex("^[A-Za-z0-9_-]{1,64}$", RegexOptions.CultureInvariant)]
    private static partial Regex SegmentPattern();
}
