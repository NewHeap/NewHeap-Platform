using NewHeap.Platform.AI.Chat;

namespace SampleProjectManagement.Api.Services;

/// <summary>
/// SPM-437: the sample's own setting that pauses running without approval for the whole application, as an
/// administrator of the application sets it during an audit week or an incident. An application keeps such a
/// setting in its own table and clears its cache when it changes, as SPM-371 keeps its composition setting; the
/// sample keeps it in memory, so it needs no table of its own.
/// </summary>
public sealed class SampleAssistantAutonomy
{
    private readonly object _gate = new();
    private string? _pausedBy;

    /// <summary>Whether running without approval is paused: every live switch then reads as shadow.</summary>
    public bool Paused
    {
        get
        {
            lock (_gate)
            {
                return _pausedBy is not null;
            }
        }
    }

    /// <summary>Who paused it; <see langword="null"/> while it is not paused.</summary>
    public string? PausedBy
    {
        get
        {
            lock (_gate)
            {
                return _pausedBy;
            }
        }
    }

    /// <summary>Pauses running without approval in the name of <paramref name="actorId"/>.</summary>
    public void Pause(string actorId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(actorId);
        lock (_gate)
        {
            _pausedBy = actorId;
        }
    }

    /// <summary>Lets the switches decide again.</summary>
    public void Resume()
    {
        lock (_gate)
        {
            _pausedBy = null;
        }
    }
}

/// <summary>
/// SPM-437 (AO-24): the sample's setting as a lower bound on running without approval, read for every call next to
/// the ceiling in code and the installation's configuration. While it is paused the mode is at most
/// <see cref="NhAssistantWithoutApprovalSetting.ShadowOnly"/>, so every live switch reads as shadow and every call
/// becomes a proposal again; it never raises what code and configuration allow. The administration names it as
/// <see cref="SourceName"/> where the setting is reported. Registered with
/// <c>AddWithoutApprovalModeSource&lt;SampleAutonomySource&gt;()</c> instead of a post-configure of the options fed by
/// a change token or a poller.
/// </summary>
public sealed class SampleAutonomySource(SampleAssistantAutonomy autonomy) : INhAssistantWithoutApprovalModeSource
{
    /// <summary>The name the administration shows as the layer that lowered the setting.</summary>
    public const string SourceName = "sample-autonomy-pause";

    public string Name => SourceName;

    public ValueTask<NhAssistantWithoutApprovalSetting?> ReadAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult<NhAssistantWithoutApprovalSetting?>(autonomy.Paused ? NhAssistantWithoutApprovalSetting.ShadowOnly : null);
    }
}
