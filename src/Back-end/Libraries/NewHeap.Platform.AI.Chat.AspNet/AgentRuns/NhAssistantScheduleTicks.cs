using System.Reflection;
using Hangfire;

namespace NewHeap.Platform.AI.Chat.AspNet.AgentRuns;

/// <summary>
/// The next tick of a schedule's cron as Hangfire, which runs the schedules, computes it (AO-12, the view
/// "Schedule"). Hangfire parses a cron with the parser it carries inside: five fields, or six with seconds,
/// names of months and days, <c>L</c>, <c>W</c> and <c>#</c>, and the changes of daylight saving time of the
/// schedule's time zone. It does not expose that parser, so it is bound once by reflection to the same
/// methods its recurring jobs call; a second parser would disagree with the job about some cron. When a
/// Hangfire version no longer has them, <see cref="Available"/> is false and no schedule has a next tick.
/// </summary>
internal static class NhAssistantScheduleTicks
{
    private static readonly Lazy<Binding?> Bound = new(Bind, LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>Whether Hangfire's cron parser was found.</summary>
    public static bool Available => Bound.Value is not null;

    /// <summary>
    /// The first tick of <paramref name="cron"/> in <paramref name="timeZone"/> after <paramref name="after"/>,
    /// in UTC; <see langword="null"/> for a cron that never ticks or that Hangfire refuses, and while the
    /// parser is not <see cref="Available"/>.
    /// </summary>
    public static DateTimeOffset? Next(string cron, TimeZoneInfo timeZone, DateTimeOffset after)
    {
        ArgumentNullException.ThrowIfNull(cron);
        ArgumentNullException.ThrowIfNull(timeZone);
        if (Bound.Value is not { } binding)
        {
            return null;
        }

        try
        {
            var expression = binding.Parse.Invoke(null, [cron]);
            var next = binding.NextOccurrence.Invoke(expression, [after, timeZone, false]);
            return next is DateTimeOffset tick ? tick.ToUniversalTime() : null;
        }
        catch (TargetInvocationException exception) when (exception.InnerException is FormatException or ArgumentException)
        {
            // A cron Hangfire refuses gets no recurring job, so it never ticks.
            return null;
        }
    }

    /// <summary>
    /// Hangfire's own parse of a recurring job's cron, which chooses the format with or without seconds, and
    /// the next occurrence after a moment in a time zone, excluding the moment itself, as its scheduler asks it.
    /// </summary>
    private static Binding? Bind()
    {
        var entity = typeof(RecurringJob).Assembly.GetType("Hangfire.RecurringJobEntity", throwOnError: false);
        var parse = entity?.GetMethod(
            "ParseCronExpression",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
            [typeof(string)]);
        var next = parse?.ReturnType.GetMethod(
            "GetNextOccurrence",
            BindingFlags.Instance | BindingFlags.Public,
            [typeof(DateTimeOffset), typeof(TimeZoneInfo), typeof(bool)]);
        if (parse is null || next is null || next.ReturnType != typeof(DateTimeOffset?))
        {
            return null;
        }

        return new Binding(parse, next);
    }

    private sealed record Binding(MethodInfo Parse, MethodInfo NextOccurrence);
}
