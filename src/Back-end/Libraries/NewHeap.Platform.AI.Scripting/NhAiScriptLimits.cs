using NewHeap.Platform.AI.Chat;

namespace NewHeap.Platform.AI.Scripting;

/// <summary>
/// The hard limits of one script. Every script gets a fresh engine with these limits; a script that
/// reaches one stops with its code (<see cref="NhAiScriptCodes"/>) and the result still lists what its
/// calls did. The defaults suit a short program of a few reads; an agent or an MCP exposure that opts in
/// may set its own.
/// </summary>
public sealed class NhAiScriptLimits
{
    /// <summary>
    /// The longest program the script tool accepts by default: the default of the platform's script length
    /// (<see cref="NhAssistantLimitOptions.MaxScriptLength"/>), which <c>ConfigureLimits</c> may raise up to
    /// <see cref="NhAssistantLimitOptions.HardMaxScriptLength"/>. The assistant stores the call's arguments
    /// up to its stored maximum, and a program of the platform's length still fits when every character is
    /// escaped, so the activity always shows the whole script.
    /// </summary>
    public const int HardMaxScriptLength = NhAssistantLimitOptions.DefaultMaxScriptLength;

    /// <summary>
    /// The most tool calls one script may make by default: the default of the platform's steps of one call
    /// (<see cref="NhAssistantLimitOptions.MaxToolSteps"/>), which <c>ConfigureLimits</c> may raise up to
    /// <see cref="NhAssistantLimitOptions.HardMaxToolSteps"/>.
    /// </summary>
    public const int HardMaxToolCalls = NhAssistantLimitOptions.DefaultMaxToolSteps;

    /// <summary>
    /// The longest program, in characters. Default 8,000; at most
    /// <see cref="NhAssistantLimitOptions.HardMaxScriptLength"/>, and a script runs with at most the script
    /// length of the limits in effect (<see cref="HardMaxScriptLength"/> unless <c>ConfigureLimits</c>
    /// raised it). More than <c>ConfigureLimits</c> allows stops the host at startup.
    /// </summary>
    public int MaxScriptLength { get; set; } = 8_000;

    /// <summary>
    /// How long a script may run, its tool calls included. A call that has started finishes, and the script
    /// stops before the next statement or call. Default 30 seconds; at most 10 minutes.
    /// </summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// The most statements a script runs, counted over the whole script. Default 100,000.
    /// </summary>
    public int MaxStatements { get; set; } = 100_000;

    /// <summary>
    /// The most memory a script allocates, in bytes, counted over the whole script. Default 16 MiB; at
    /// least 1 MiB.
    /// </summary>
    public long MaxMemoryBytes { get; set; } = 16 * 1024 * 1024;

    /// <summary>
    /// How often one function may be on the call stack at once. Default 64.
    /// </summary>
    public int MaxRecursionDepth { get; set; } = 64;

    /// <summary>
    /// The most tool calls a script makes; the call after the last one does not run. Default 20; at most
    /// <see cref="NhAssistantLimitOptions.HardMaxToolSteps"/>, and a script makes at most the steps of the
    /// limits in effect, the most steps the assistant's step runtime runs for one call
    /// (<see cref="HardMaxToolCalls"/> unless <c>ConfigureLimits</c> raised it). More than
    /// <c>ConfigureLimits</c> allows stops the host at startup.
    /// </summary>
    public int MaxToolCalls { get; set; } = 20;

    /// <summary>
    /// The most calls of tools that change something (every effect other than
    /// <see cref="NhAiToolEffect.ReadOnly"/>) a script makes, counted whether the call ran, was proposed or
    /// failed. <c>0</c>, the default, makes scripts read-only: they are not offered such tools at all. Each
    /// such call still gets exactly the decision the same call gets on its own.
    /// </summary>
    public int MaxMutationsPerScript { get; set; }

    /// <summary>
    /// The largest value a script may return, in bytes of UTF-8 JSON. Only this value returns to the
    /// model. Default 16 KiB.
    /// </summary>
    public int MaxResultBytes { get; set; } = 16 * 1024;

    /// <summary>
    /// The longest description of the script tool, in characters, with the signatures of its tools. Beyond
    /// it, tools are listed with their argument names only and then by name; a failing call always returns
    /// the exact signature. Default 16,000.
    /// </summary>
    public int MaxDescriptionLength { get; set; } = 16_000;

    /// <summary>
    /// A copy of these limits.
    /// </summary>
    public NhAiScriptLimits Clone()
    {
        return new NhAiScriptLimits
        {
            MaxScriptLength = MaxScriptLength,
            Timeout = Timeout,
            MaxStatements = MaxStatements,
            MaxMemoryBytes = MaxMemoryBytes,
            MaxRecursionDepth = MaxRecursionDepth,
            MaxToolCalls = MaxToolCalls,
            MaxMutationsPerScript = MaxMutationsPerScript,
            MaxResultBytes = MaxResultBytes,
            MaxDescriptionLength = MaxDescriptionLength
        };
    }

    /// <summary>
    /// These limits within the limits of agent work in effect (AO-6): at most their script length and their
    /// steps; this instance itself when it fits.
    /// </summary>
    internal NhAiScriptLimits Within(NhAssistantLimitValues limits)
    {
        ArgumentNullException.ThrowIfNull(limits);
        if (MaxScriptLength <= limits.MaxScriptLength && MaxToolCalls <= limits.MaxToolSteps)
        {
            return this;
        }

        var bounded = Clone();
        bounded.MaxScriptLength = Math.Min(MaxScriptLength, limits.MaxScriptLength);
        bounded.MaxToolCalls = Math.Min(MaxToolCalls, limits.MaxToolSteps);
        bounded.MaxMutationsPerScript = Math.Min(MaxMutationsPerScript, bounded.MaxToolCalls);
        return bounded;
    }

    /// <summary>
    /// Throws <see cref="InvalidOperationException"/> when these limits do not fit the limits of agent work
    /// that <c>ConfigureLimits</c> set (<paramref name="ceiling"/>); <paramref name="owner"/> names whose
    /// limits they are.
    /// </summary>
    internal void ValidateWithin(NhAssistantLimitOptions ceiling, string owner)
    {
        ArgumentNullException.ThrowIfNull(ceiling);
        if (MaxScriptLength > ceiling.MaxScriptLength)
        {
            throw new InvalidOperationException(
                $"Script limits of {owner}: MaxScriptLength {MaxScriptLength} is more than the platform's script length of {ceiling.MaxScriptLength}. "
                + "Raise it with ConfigureLimits(limits => limits.MaxScriptLength = ...) on the assistant, or lower the script limit.");
        }
        if (MaxToolCalls > ceiling.MaxToolSteps)
        {
            throw new InvalidOperationException(
                $"Script limits of {owner}: MaxToolCalls {MaxToolCalls} is more than the platform's steps of one call, {ceiling.MaxToolSteps}. "
                + "Raise it with ConfigureLimits(limits => limits.MaxToolSteps = ...) on the assistant, or lower the script limit.");
        }
    }

    /// <summary>
    /// Throws <see cref="InvalidOperationException"/> when a limit is outside its range. The script length
    /// and the tool calls may go up to the hard maxima of <see cref="NhAssistantLimitOptions"/>; the host
    /// checks at startup that they fit the limits <c>ConfigureLimits</c> set.
    /// </summary>
    public void Validate()
    {
        Require(
            MaxScriptLength is >= 1 and <= NhAssistantLimitOptions.HardMaxScriptLength,
            $"MaxScriptLength is between 1 and {NhAssistantLimitOptions.HardMaxScriptLength} characters.");
        Require(Timeout > TimeSpan.Zero && Timeout <= TimeSpan.FromMinutes(10), "Timeout is more than zero and at most 10 minutes.");
        Require(MaxStatements >= 1, "MaxStatements is at least 1.");
        Require(MaxMemoryBytes >= 1024 * 1024, "MaxMemoryBytes is at least 1 MiB.");
        Require(MaxRecursionDepth is >= 1 and <= 1_000, "MaxRecursionDepth is between 1 and 1,000.");
        Require(
            MaxToolCalls is >= 1 and <= NhAssistantLimitOptions.HardMaxToolSteps,
            $"MaxToolCalls is between 1 and {NhAssistantLimitOptions.HardMaxToolSteps}.");
        Require(MaxMutationsPerScript >= 0 && MaxMutationsPerScript <= MaxToolCalls, "MaxMutationsPerScript is between 0 and MaxToolCalls.");
        Require(MaxResultBytes is >= 256 and <= 1024 * 1024, "MaxResultBytes is between 256 bytes and 1 MiB.");
        Require(MaxDescriptionLength is >= 2_000 and <= 100_000, "MaxDescriptionLength is between 2,000 and 100,000 characters.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException("Script limits: " + message);
        }
    }
}
