namespace NewHeap.Platform.AI.Chat;

/// <summary>
/// What running without approval may do in the whole application (AO-1): the ceiling over every
/// administrator's switch that lets an agent run a tool without a person's approval.
/// </summary>
public enum NhAssistantWithoutApprovalSetting
{
    /// <summary>
    /// Nothing runs without approval and nothing is recorded as such: every switch reads as off, and no
    /// switch goes to shadow or live.
    /// </summary>
    Off = 0,

    /// <summary>
    /// Switches may be in shadow, where every call still becomes a proposal and the platform records that
    /// it would have run without approval; a live switch reads as shadow, and no switch goes live.
    /// </summary>
    ShadowOnly = 1,

    /// <summary>
    /// Switches decide as they are: the default, so an application without the setting changes nothing.
    /// </summary>
    Allowed = 2
}

/// <summary>
/// The application's setting of running without approval (AO-1) and its bounds (AO-5). Code sets the
/// ceiling with <see cref="NhAssistantBuilder.ConfigureWithoutApproval"/>; the configuration
/// <c>NewHeap:AI:Assistant:WithoutApproval</c> may only make it stricter per installation: a lower
/// <see cref="Mode"/>, a lower <see cref="MaxRunsPerDay"/>, fewer <see cref="FallbackAfterFailures"/>
/// and a longer <see cref="FallbackPeriod"/>. Both are read for every call, as the switches are, so a
/// reloaded configuration applies from the next call. Without either, everything is allowed as before,
/// without a daily maximum and without a fallback.
/// </summary>
public sealed class NhAssistantWithoutApprovalOptions
{
    /// <summary>The configuration section, under <see cref="NhAssistantOptions.SectionName"/>.</summary>
    public const string SectionName = "WithoutApproval";

    /// <summary>The largest <see cref="MaxRunsPerDay"/>.</summary>
    public const int MaxRunsPerDayLimit = 10_000;

    /// <summary>The largest <see cref="FallbackAfterFailures"/>.</summary>
    public const int MaxFallbackAfterFailures = 1_000;

    /// <summary>The default of <see cref="FallbackPeriod"/>, when a fallback is set without a period.</summary>
    public static readonly TimeSpan DefaultFallbackPeriod = TimeSpan.FromDays(7);

    /// <summary>The shortest <see cref="FallbackPeriod"/>.</summary>
    public static readonly TimeSpan MinFallbackPeriod = TimeSpan.FromHours(1);

    /// <summary>The longest <see cref="FallbackPeriod"/>.</summary>
    public static readonly TimeSpan MaxFallbackPeriod = TimeSpan.FromDays(90);

    /// <summary>
    /// What running without approval may do: <see cref="NhAssistantWithoutApprovalSetting.Allowed"/> by
    /// default. Under <see cref="NhAssistantWithoutApprovalSetting.ShadowOnly"/> a live switch reads as
    /// shadow, under <see cref="NhAssistantWithoutApprovalSetting.Off"/> every switch reads as off; the
    /// switches stay stored as they are, so raising the setting again restores them.
    /// </summary>
    public NhAssistantWithoutApprovalSetting Mode { get; set; } = NhAssistantWithoutApprovalSetting.Allowed;

    /// <summary>
    /// The most runs without approval of one agent and one tool per day, on the application's clock (UTC
    /// date), from 1 to <see cref="MaxRunsPerDayLimit"/>; <see langword="null"/> for no maximum, the default.
    /// A call beyond it becomes the proposal it would have been, marked with
    /// <see cref="NhAssistantErrorCodes.WithoutApprovalDailyMaximum"/>. An administrator may set a lower
    /// maximum with a switch.
    /// </summary>
    public int? MaxRunsPerDay { get; set; }

    /// <summary>
    /// After how many failed, stale or uncertain outcomes of runs that one version of a live switch let
    /// through within <see cref="FallbackPeriod"/> the platform returns the switch to shadow by itself,
    /// from 1 to <see cref="MaxFallbackAfterFailures"/>; <see langword="null"/> for no fallback, the
    /// default.
    /// </summary>
    public int? FallbackAfterFailures { get; set; }

    /// <summary>
    /// How far back <see cref="FallbackAfterFailures"/> counts, from one hour to 90 days; 7 days when
    /// <see langword="null"/>.
    /// </summary>
    public TimeSpan? FallbackPeriod { get; set; }

    /// <summary>
    /// Throws when a value set in code lies outside its range, so a host with a wrong ceiling does not
    /// start.
    /// </summary>
    internal void Validate()
    {
        if (!Enum.IsDefined(Mode))
        {
            throw new InvalidOperationException("ConfigureWithoutApproval: Mode is Off, ShadowOnly or Allowed.");
        }
        if (MaxRunsPerDay is < 1 or > MaxRunsPerDayLimit)
        {
            throw new InvalidOperationException(
                $"ConfigureWithoutApproval: MaxRunsPerDay is from 1 to {MaxRunsPerDayLimit}, or null for no maximum.");
        }
        if (FallbackAfterFailures is < 1 or > MaxFallbackAfterFailures)
        {
            throw new InvalidOperationException(
                $"ConfigureWithoutApproval: FallbackAfterFailures is from 1 to {MaxFallbackAfterFailures}, or null for no fallback.");
        }
        if (FallbackPeriod is { } period && (period < MinFallbackPeriod || period > MaxFallbackPeriod))
        {
            throw new InvalidOperationException("ConfigureWithoutApproval: FallbackPeriod is from one hour to 90 days.");
        }
    }

    internal NhAssistantWithoutApprovalOptions Copy()
    {
        return new NhAssistantWithoutApprovalOptions
        {
            Mode = Mode,
            MaxRunsPerDay = MaxRunsPerDay,
            FallbackAfterFailures = FallbackAfterFailures,
            FallbackPeriod = FallbackPeriod
        };
    }
}

/// <summary>
/// A data-driven lower bound on the setting of running without approval (AO-24): the application's own
/// data, such as a setting an administrator changes in the application, read for every call next to code
/// (<see cref="NhAssistantBuilder.ConfigureWithoutApproval"/>) and configuration
/// (<c>NewHeap:AI:Assistant:WithoutApproval</c>). A source may only lower the mode, never raise it: the mode
/// in effect is the strictest of code, configuration and every source, and where the setting is reported
/// (<c>setting.loweredBy</c> of the administration, the field error <c>loweredBy</c> of the refusal
/// <c>assistant-without-approval-setting</c> and the host's log) the platform names the layer that lowered
/// it, the source by its <see cref="Name"/>. Register it with
/// <see cref="NhAssistantBuilder.AddWithoutApprovalModeSource{TSource}"/>; it is resolved in the scope of the
/// call, so it may read the application's database. The daily maximum keeps its data layer in the switch of
/// each agent and tool (AO-5), and the fallback stays with code and configuration.
/// </summary>
/// <remarks>
/// It replaces a post-configure of <see cref="NhAssistantOptions.WithoutApproval"/> fed by a change token or
/// a poller. Keep <see cref="ReadAsync"/> cheap: every decision of a switch, every change of one and every
/// view of the administration reads it; cache the application's value and clear the cache when it changes.
/// A source that throws counts as <see cref="NhAssistantWithoutApprovalSetting.Off"/> for that call and is
/// logged as an error, so a setting that cannot be read never lets more run alone.
/// </remarks>
public interface INhAssistantWithoutApprovalModeSource
{
    /// <summary>
    /// The name the platform reports when this source lowered the setting, such as
    /// <c>installation-autonomy</c>: dash-case, at most <see cref="NhAssistantWithoutApprovalLayers.MaxNameLength"/>
    /// characters, unique among the sources and neither <c>code</c> nor <c>configuration</c>. The host does not
    /// start otherwise.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// The highest mode the application's data allows now; <see langword="null"/> when it does not lower the
    /// setting. A higher mode than code and configuration allow changes nothing; an undefined value counts as
    /// <see cref="NhAssistantWithoutApprovalSetting.Off"/>.
    /// </summary>
    ValueTask<NhAssistantWithoutApprovalSetting?> ReadAsync(CancellationToken cancellationToken);
}

/// <summary>
/// The layers that may lower the setting of running without approval (AO-24), as the administration reports
/// the one that did (<c>setting.loweredBy</c>): code, configuration, or an
/// <see cref="INhAssistantWithoutApprovalModeSource"/> by its own name.
/// </summary>
public static class NhAssistantWithoutApprovalLayers
{
    /// <summary>The ceiling in code (<see cref="NhAssistantBuilder.ConfigureWithoutApproval"/>).</summary>
    public const string Code = "code";

    /// <summary>The installation's configuration (<c>NewHeap:AI:Assistant:WithoutApproval</c>).</summary>
    public const string Configuration = "configuration";

    /// <summary>The longest name of an <see cref="INhAssistantWithoutApprovalModeSource"/>.</summary>
    public const int MaxNameLength = 64;

    /// <summary>
    /// Throws <see cref="InvalidOperationException"/> when a source's name is not dash-case, longer than
    /// <see cref="MaxNameLength"/>, <see cref="Code"/> or <see cref="Configuration"/>, or used twice.
    /// </summary>
    internal static void Validate(IEnumerable<INhAssistantWithoutApprovalModeSource> sources)
    {
        ArgumentNullException.ThrowIfNull(sources);
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var source in sources)
        {
            var name = source.Name;
            if (!IsName(name) || name is Code or Configuration)
            {
                throw new InvalidOperationException(
                    $"The without-approval mode source {source.GetType().Name} needs a dash-case Name of at most {MaxNameLength} characters other than 'code' and 'configuration'.");
            }
            if (!names.Add(name))
            {
                throw new InvalidOperationException($"Two without-approval mode sources are named '{name}'.");
            }
        }
    }

    private static bool IsName(string? name)
    {
        if (string.IsNullOrEmpty(name) || name.Length > MaxNameLength || name[0] == '-' || name[^1] == '-' || name.Contains("--", StringComparison.Ordinal))
        {
            return false;
        }

        foreach (var character in name)
        {
            if (character is not ((>= 'a' and <= 'z') or (>= '0' and <= '9') or '-'))
            {
                return false;
            }
        }

        return true;
    }
}

/// <summary>
/// The setting of running without approval in effect for one call: the stricter of code and
/// configuration for each value, and for the mode also of the application's sources (AO-24).
/// </summary>
/// <param name="Mode">What running without approval may do.</param>
/// <param name="MaxRunsPerDay">The most runs per agent, tool and day; <see langword="null"/> for none.</param>
/// <param name="FallbackAfterFailures">The failures within <paramref name="FallbackPeriod"/> after which a live
/// switch returns to shadow; <see langword="null"/> for no fallback.</param>
/// <param name="FallbackPeriod">How far back the failures count.</param>
internal sealed record NhAssistantWithoutApprovalInEffect(
    NhAssistantWithoutApprovalSetting Mode,
    int? MaxRunsPerDay,
    int? FallbackAfterFailures,
    TimeSpan FallbackPeriod)
{
    /// <summary>
    /// The layer that lowered <see cref="Mode"/> below <see cref="NhAssistantWithoutApprovalSetting.Allowed"/>
    /// (<see cref="NhAssistantWithoutApprovalLayers"/>, or a source's name); <see langword="null"/> while
    /// everything is allowed. When layers agree, the one above names it: code before configuration before a source.
    /// </summary>
    public string? LoweredBy { get; init; }

    /// <summary>
    /// The stricter of the ceiling in code and the configuration, value by value. A configured value
    /// outside its range counts as its nearest bound; an unknown configured mode counts as off.
    /// </summary>
    public static NhAssistantWithoutApprovalInEffect Of(
        NhAssistantWithoutApprovalOptions? code,
        NhAssistantWithoutApprovalOptions? configured)
    {
        code ??= new NhAssistantWithoutApprovalOptions();
        configured ??= new NhAssistantWithoutApprovalOptions();
        var configuredMode = Enum.IsDefined(configured.Mode) ? configured.Mode : NhAssistantWithoutApprovalSetting.Off;
        var mode = (NhAssistantWithoutApprovalSetting)Math.Min((int)code.Mode, (int)configuredMode);
        var maximum = Lower(code.MaxRunsPerDay, Bound(configured.MaxRunsPerDay, NhAssistantWithoutApprovalOptions.MaxRunsPerDayLimit));
        var failures = Lower(code.FallbackAfterFailures, Bound(configured.FallbackAfterFailures, NhAssistantWithoutApprovalOptions.MaxFallbackAfterFailures));
        var period = Longer(code.FallbackPeriod, Bound(configured.FallbackPeriod)) ?? NhAssistantWithoutApprovalOptions.DefaultFallbackPeriod;
        string? loweredBy = null;
        if (mode != NhAssistantWithoutApprovalSetting.Allowed)
        {
            loweredBy = code.Mode == mode ? NhAssistantWithoutApprovalLayers.Code : NhAssistantWithoutApprovalLayers.Configuration;
        }

        return new NhAssistantWithoutApprovalInEffect(mode, maximum, failures, period) { LoweredBy = loweredBy };
    }

    /// <summary>
    /// This setting lowered to what the source <paramref name="name"/> allows (AO-24): never higher, and named
    /// after the source only when it is stricter than every layer above it. An undefined mode counts as off.
    /// </summary>
    public NhAssistantWithoutApprovalInEffect LoweredTo(NhAssistantWithoutApprovalSetting allowed, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var bounded = Enum.IsDefined(allowed) ? allowed : NhAssistantWithoutApprovalSetting.Off;
        if (bounded >= Mode)
        {
            return this;
        }

        return this with { Mode = bounded, LoweredBy = name };
    }

    /// <summary>
    /// The mode a switch stored as <paramref name="stored"/> reads as under this setting.
    /// </summary>
    public NhAiWithoutApprovalMode Reads(NhAiWithoutApprovalMode stored)
    {
        return Mode switch
        {
            NhAssistantWithoutApprovalSetting.Off => NhAiWithoutApprovalMode.Off,
            NhAssistantWithoutApprovalSetting.ShadowOnly when stored == NhAiWithoutApprovalMode.Live => NhAiWithoutApprovalMode.Shadow,
            _ => stored
        };
    }

    /// <summary>
    /// Whether a switch may be put in <paramref name="mode"/> under this setting: off always, shadow
    /// unless the setting is off, live only when everything is allowed.
    /// </summary>
    public bool Permits(NhAiWithoutApprovalMode mode)
    {
        return mode switch
        {
            NhAiWithoutApprovalMode.Off => true,
            NhAiWithoutApprovalMode.Shadow => Mode != NhAssistantWithoutApprovalSetting.Off,
            _ => Mode == NhAssistantWithoutApprovalSetting.Allowed
        };
    }

    /// <summary>
    /// The daily maximum of one switch: the lower of the application's and the administrator's.
    /// </summary>
    public int? MaxRunsPerDayWith(int? switchMaximum)
    {
        return Lower(MaxRunsPerDay, switchMaximum);
    }

    private static int? Lower(int? first, int? second)
    {
        if (first is null)
        {
            return second;
        }

        return second is null ? first : Math.Min(first.Value, second.Value);
    }

    private static TimeSpan? Longer(TimeSpan? first, TimeSpan? second)
    {
        if (first is null)
        {
            return second;
        }

        return second is null ? first : first.Value > second.Value ? first : second;
    }

    private static int? Bound(int? value, int maximum)
    {
        return value is null ? null : Math.Clamp(value.Value, 1, maximum);
    }

    private static TimeSpan? Bound(TimeSpan? value)
    {
        if (value is null)
        {
            return null;
        }

        if (value.Value < NhAssistantWithoutApprovalOptions.MinFallbackPeriod)
        {
            return NhAssistantWithoutApprovalOptions.MinFallbackPeriod;
        }

        return value.Value > NhAssistantWithoutApprovalOptions.MaxFallbackPeriod
            ? NhAssistantWithoutApprovalOptions.MaxFallbackPeriod
            : value;
    }
}

/// <summary>
/// The names of the setting of running without approval (<see cref="NhAssistantWithoutApprovalSetting"/>)
/// as the administration API reports it.
/// </summary>
public static class NhAssistantWithoutApprovalSettings
{
    /// <summary><see cref="NhAssistantWithoutApprovalSetting.Off"/>.</summary>
    public const string Off = "off";

    /// <summary><see cref="NhAssistantWithoutApprovalSetting.ShadowOnly"/>.</summary>
    public const string ShadowOnly = "shadow-only";

    /// <summary><see cref="NhAssistantWithoutApprovalSetting.Allowed"/>.</summary>
    public const string Allowed = "allowed";

    /// <summary>The name of <paramref name="setting"/>.</summary>
    public static string Of(NhAssistantWithoutApprovalSetting setting)
    {
        return setting switch
        {
            NhAssistantWithoutApprovalSetting.Off => Off,
            NhAssistantWithoutApprovalSetting.ShadowOnly => ShadowOnly,
            _ => Allowed
        };
    }
}

/// <summary>
/// How a switch for running without approval marked a proposal
/// (<see cref="Entities.AssistantApproval.WithoutApprovalMark"/>), next to the switch's version
/// (<see cref="Entities.AssistantApproval.WithoutApprovalVersion"/>).
/// </summary>
public static class NhAssistantWithoutApprovalMarks
{
    /// <summary>
    /// A switch in shadow found that the call would have run without approval; people decide the
    /// proposal as every other one (FB82). Proposals marked before the mark existed have a version only.
    /// </summary>
    public const string Shadow = "shadow";

    /// <summary>
    /// A live switch approved the proposal of a tool the application executes in place of a person and
    /// handed it to the application (AO-3). It counts in no approval number.
    /// </summary>
    public const string Approved = "approved";

    /// <summary>
    /// A live switch would have run the call, but the agent and the tool reached the daily maximum of
    /// runs without approval, so it became this proposal (AO-5).
    /// </summary>
    public const string DailyMaximum = "daily-maximum";
}

/// <summary>
/// Where a run without approval came from (<see cref="Entities.AssistantWithoutApprovalRun.Source"/>).
/// </summary>
public static class NhAssistantWithoutApprovalSources
{
    /// <summary>The agent's model called the tool, or a step of its composition or script.</summary>
    public const string Model = "model";

    /// <summary>A step of the agent's live rule script (AO-2).</summary>
    public const string RuleScript = "rule-script";

    /// <summary>A code rule's proposal (<see cref="NhAssistantRuleContext.ProposeAsync{TInput}"/>, AO-2).</summary>
    public const string Rule = "rule";
}

/// <summary>
/// How a run without approval ended (<see cref="Entities.AssistantWithoutApprovalRun.Outcome"/>). The
/// fallback of a live switch counts <see cref="Failed"/>, <see cref="Stale"/> and <see cref="Uncertain"/>.
/// </summary>
public static class NhAssistantWithoutApprovalOutcomes
{
    /// <summary>The call runs, or the application has the proposal and has not reported yet.</summary>
    public const string Pending = "pending";

    /// <summary>The call succeeded, or the application reported the work done.</summary>
    public const string Succeeded = "succeeded";

    /// <summary>
    /// The tool ran and failed, the application refused the proposal or reported that the work was not
    /// done.
    /// </summary>
    public const string Failed = "failed";

    /// <summary>
    /// The call was refused before its tool ran, for its rights or a budget; the switch does not answer
    /// for it and it does not count toward a fallback.
    /// </summary>
    public const string Refused = "refused";

    /// <summary>A guard found the proposal no longer fitting right before it was handed to the application.</summary>
    public const string Stale = "stale";

    /// <summary>
    /// Whether the work happened is unknown: the tool threw, or the application's execution became
    /// uncertain; a person resolves it.
    /// </summary>
    public const string Uncertain = "uncertain";

    /// <summary>Whether <paramref name="outcome"/> counts toward a switch's fallback.</summary>
    public static bool CountsForFallback(string? outcome)
    {
        return outcome is Failed or Stale or Uncertain;
    }
}

/// <summary>
/// Why the platform changed a switch for running without approval by itself
/// (<see cref="Entities.AssistantAgentToolSwitch.ReasonCode"/>).
/// </summary>
public static class NhAssistantWithoutApprovalReasons
{
    /// <summary>
    /// The runs the live version let through had as many failed, stale or uncertain outcomes within the
    /// period as <see cref="NhAssistantWithoutApprovalOptions.FallbackAfterFailures"/> allows, so the
    /// switch returned to shadow (AO-5).
    /// </summary>
    public const string RepeatedFailures = "repeated-failures";
}

/// <summary>
/// What a version of a switch for running without approval did (AO-30), as "Ran on its own" reports the history of
/// the switches in a period.
/// </summary>
public static class NhAssistantWithoutApprovalChangeKinds
{
    /// <summary>A person or the application put the switch live, from shadow.</summary>
    public const string WentLive = "went-live";

    /// <summary>A person or the application raised the switch from off to shadow.</summary>
    public const string RaisedToShadow = "raised-to-shadow";

    /// <summary>A person or the application lowered the switch: from live to shadow or off, or from shadow to off.</summary>
    public const string Lowered = "lowered";

    /// <summary>
    /// The platform returned the live switch to shadow by itself, with a reason code such as
    /// <see cref="NhAssistantWithoutApprovalReasons.RepeatedFailures"/> (AO-5).
    /// </summary>
    public const string FellBack = "fell-back";

    /// <summary>
    /// The mode stayed: the version changed the daily maximum, or was set again for a changed contract or new rule
    /// scripts.
    /// </summary>
    public const string Changed = "changed";

    /// <summary>
    /// The kind of a version that set <paramref name="mode"/> after <paramref name="previousMode"/> (off before the
    /// first version); a version the platform set with a reason code fell back.
    /// </summary>
    internal static string Of(string? previousMode, string mode, string? reasonCode)
    {
        if (reasonCode is not null)
        {
            return FellBack;
        }

        var before = Rank(previousMode ?? Entities.NhAssistantWithoutApprovalModes.Off);
        var after = Rank(mode);
        if (after > before)
        {
            return mode == Entities.NhAssistantWithoutApprovalModes.Live ? WentLive : RaisedToShadow;
        }

        return after < before ? Lowered : Changed;
    }

    private static int Rank(string mode)
    {
        return mode switch
        {
            Entities.NhAssistantWithoutApprovalModes.Live => 2,
            Entities.NhAssistantWithoutApprovalModes.Shadow => 1,
            _ => 0
        };
    }
}
